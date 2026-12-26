using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace KillerBench.Engine.Linux;

/// <summary>Packages and updates, for apt, dnf and zypper.</summary>
internal static partial class PackageChecks
{
    private const string Area = "Packages and updates";
    private const int OldListsDays = 14, EndIsNearDays = 60, DoublesInACommand = 5;
    // Ubuntu's desktop sets this stamp when at least one source answered. The others are set even when none did, because apt calls that a success.
    private const string SomeSourceAnswered = "/var/lib/apt/periodic/update-success-stamp";
    private static readonly TimeSpan StuckAfter = TimeSpan.FromHours(2);

    public static IReadOnlyList<LinuxCheck> All { get; } =
    [
        new("packages.unfinished", Area, "Unfinished installs", UnfinishedAsync),
        new("packages.dependencies", Area, "Package dependencies", DependenciesAsync),
        new("packages.busy", Area, "Package manager", BusyAsync),
        new("packages.updates", Area, "Updates", UpdatesAsync),
        new("packages.lists", Area, "Package lists", ListsAsync),
        new("packages.damaged", Area, "Program files", DamagedAsync) { Access = CheckAccess.Password, Slow = true },
        new("packages.restart", Area, "Restart needed", RestartAsync),
        new("packages.release", Area, "Release support", ReleaseAsync),
        new("packages.flatpak", Area, "Flatpak", FlatpakAsync) { Access = CheckAccess.Password },
        new("packages.snap", Area, "Snap", SnapAsync),
        new("packages.browser-extensions", Area, "Browser extensions", BrowserExtensions.LookAsync)
    ];

    private static async Task<PrimitiveResult> UnfinishedAsync(ILinuxSystem system, CancellationToken token)
    {
        if (PackageManager.Of(system) is not PackageKind.Apt) return Evidence.Absent($"Only systems with apt keep half-installed packages in their list.");
        PackageManager.RequireIdle(system);
        var found = new Evidence();
        var audit = new ToolCall("dpkg", "--audit");
        var answer = await system.RunAsync(audit with { Expected = [0, 2] }, token).ConfigureAwait(false);
        // As soon as it has found something, it wants to open a lock file that only root may open. Everyone may read the list itself.
        if (answer.ExitCode == 2 && answer.Error.Contains("unable to check lock file", StringComparison.Ordinal))
        {
            foreach (var (name, about) in await Apt.UnfinishedAsync(system, token).ConfigureAwait(false)) found.Found(name, detail: Exact(about));
            if (found.Count == 0) throw new IncompleteException($"dpkg found something that isn't right, and only root may see what it is. See it with: {Exact("sudo dpkg --audit")}");
        }
        else audit.Accept(answer);
        // The explanations start at the edge. Each package stands behind one space.
        foreach (string line in answer.Output.Split('\n').Where(line => line.StartsWith(' ')))
            if (line.Split(' ', StringSplitOptions.RemoveEmptyEntries) is [var name, .. var about]) found.Found(name, detail: Exact(string.Join(' ', about)));
        if (found.Count == 0 && !string.IsNullOrWhiteSpace(answer.Output)) throw new FormatException(answer.Output.Trim().Split('\n')[0]);
        Phrase finish = $"Finish the work with: {Exact("sudo dpkg --configure -a")}";
        if (found.Count == 0 && Apt.Interrupted(system)) return Evidence.Bad($"The package manager was interrupted while it worked. Until that is finished, nothing can be installed or removed.", finish);
        var (install, remove, withSettings) = found.Count == 0 ? ([], [], false) : await Apt.CutOffAsync(system, token, [.. found.Values]).ConfigureAwait(false);
        var steps = new List<Phrase>();
        if (install.Count > 0) steps.Add($"Install these again, because their files were cut off: {Exact("sudo apt-get install --reinstall " + string.Join(' ', install))}");
        if (remove.Count > 0) steps.Add($"Finish removing these: {Exact("sudo dpkg " + (withSettings ? "--purge " : "--remove ") + string.Join(' ', remove))}");
        if (steps.Count == 0) steps.Add(finish);
        else if (install.Count + remove.Count < found.Count) steps.Add($"Finish the others with: {Exact("sudo dpkg --configure -a")}");
        // No full stop after the last one, so that nobody copies it with the command.
        return found.Result($"Every package is completely installed.", names => $"These packages were left half installed: {names}.", steps.Aggregate((said, more) => (Phrase)$"{said}. {more}"));
    }

    private static Task<PrimitiveResult> DependenciesAsync(ILinuxSystem system, CancellationToken token)
    {
        var kind = PackageManager.Of(system);
        if (kind is not null) PackageManager.RequireIdle(system);
        return kind switch
        {
            PackageKind.Apt => AptDependenciesAsync(system, token),
            PackageKind.Dnf => DnfDependenciesAsync(system, token),
            PackageKind.Zypper => RpmDependenciesAsync(system, token),
            _ => Task.FromResult(PackageManager.Unknown)
        };
    }

    // A practice run of the repair: whatever apt would install or remove is what is wrong now.
    private static async Task<PrimitiveResult> AptDependenciesAsync(ILinuxSystem system, CancellationToken token)
    {
        Phrase next = $"See what the repair would do, without doing it: {Exact("apt-get -s install -f")}";
        var plan = await Apt.PlanAsync(system, token, "install", "-f").ConfigureAwait(false);
        if (plan.Refusal is not null) return Evidence.Bad($"apt finds no way to repair the dependencies: {plan.Refusal}", next);
        var found = new Evidence();
        foreach (var package in plan.Installs) found.Found(package.Label, detail: $"is missing");
        foreach (string unwanted in plan.Removes) found.Found(unwanted, detail: $"can't stay as it is");
        return found.Result($"Every package has what it needs.", names => $"Packages are missing or don't fit together: {names}.", next);
    }

    private static async Task<PrimitiveResult> DnfDependenciesAsync(ILinuxSystem system, CancellationToken token)
    {
        var call = new ToolCall("dnf", "check") { Expected = [0, 1], LeavesNothing = true, Limit = TimeSpan.FromMinutes(2) };
        var answer = await system.RunAsync(call, token).ConfigureAwait(false);
        var found = new Evidence();
        var newer = new List<string>();
        string? package = null, named = null;
        foreach (string line in answer.Output.Split('\n').Where(line => line.Length > 0))
        {
            if (!line.StartsWith(' ')) { package = named = line.Trim(); continue; }
            if (package is null) continue;
            if (named is not null) found.Found(package, detail: Exact(line.Trim()));
            named = null;
            // Each of the two names the other one. It is there twice because a change was cut off, and dnf puts one whole package in place of both.
            if (DuplicateWith().Match(line) is { Success: true } other && Kernels.Compare(package, other.Groups[1].Value) > 0) newer.Add(package);
        }
        if (answer.ExitCode != 0 && found.Count == 0) (call with { Expected = [0] }).Accept(answer);
        Phrase see = $"See everything that is wrong with: {Exact("dnf check")}";
        // The long command stands last, so that nobody copies the end of a sentence with it.
        Phrase next = newer.Count == 0 ? see : newer.Count <= DoublesInACommand ? (Phrase)$"{see}. Put one whole package in place of the double ones with: {Exact("sudo dnf reinstall " + string.Join(' ', newer))}"
            : (Phrase)$"List the double ones with: {Exact("dnf check --duplicates")}. Then put one whole package in place of each with: {Exact("sudo dnf reinstall NAME-VERSION")}, with the newer version of the two";
        return found.Result($"Every package has what it needs.", names => $"These packages miss something or are there twice: {names}.", next);
    }

    private static async Task<PrimitiveResult> RpmDependenciesAsync(ILinuxSystem system, CancellationToken token)
    {
        var call = new ToolCall("rpm", "-Va", "--nofiles", "--nodigest", "--nosignature") { Expected = [], Limit = TimeSpan.FromMinutes(2) };
        var answer = await system.RunAsync(call, token).ConfigureAwait(false);
        const string Start = "Unsatisfied dependencies for ";
        var found = new Evidence();
        string[] lines = answer.Output.Split('\n');
        for (int i = 0; i < lines.Length; i++)
            if (lines[i].StartsWith(Start, StringComparison.Ordinal)) found.Found(lines[i][Start.Length..].TrimEnd(':'), detail: i + 1 < lines.Length ? (Phrase)Exact(lines[i + 1].Trim()) : null);
        if (answer.ExitCode != 0 && found.Count == 0) (call with { Expected = [0] }).Accept(answer);
        await found.ReadAsync(async () =>
        {
            foreach (var (package, times) in await Rpm.DoubledAsync(system, token).ConfigureAwait(false)) found.Found(package, detail: $"is there {times} times");
        }).ConfigureAwait(false);
        return found.Result($"Every package has what it needs.", names => $"These packages miss something or are there twice: {names}.", $"See what the repair would do, without doing it: {Exact("sudo zypper verify --dry-run")}");
    }

    private static Task<PrimitiveResult> BusyAsync(ILinuxSystem system, CancellationToken token)
    {
        if (PackageManager.Of(system) is null) return Task.FromResult(PackageManager.Unknown);
        if (PackageManager.AtWork(system) is not { } work) return Task.FromResult(Evidence.Good($"No package manager is working right now."));
        if (work.For is not { } time) return Task.FromResult(Evidence.Info($"{work.Program} is working on packages right now."));
        return Task.FromResult(time < StuckAfter ? Evidence.Info($"{work.Program} has been working on packages for {Say.Time(time)}. Let it finish.")
            : Evidence.Bad($"{work.Program} has been working on packages for {Say.Time(time)}. It may be stuck or waiting for an answer.", $"Look for a window or a terminal where it asks something. Its process number is {work.Process}."));
    }

    private static Task<PrimitiveResult> UpdatesAsync(ILinuxSystem system, CancellationToken token) => PackageManager.Of(system) switch
    {
        PackageKind.Apt => AptUpdatesAsync(system, token),
        PackageKind.Dnf => DnfUpdatesAsync(system, token),
        PackageKind.Zypper => ZypperUpdatesAsync(system, token),
        _ => Task.FromResult(PackageManager.Unknown)
    };

    private static async Task<PrimitiveResult> AptUpdatesAsync(ILinuxSystem system, CancellationToken token)
    {
        var answer = await system.RunAsync(new("apt-get", "-s", "dist-upgrade"), token).ConfigureAwait(false);
        if (!answer.Output.Contains(" newly installed", StringComparison.Ordinal)) throw new FormatException((Phrase)$"apt-get gave no summary.");
        var waiting = AptInstall().Matches(answer.Output).Select(line => (Name: line.Groups[1].Value, Version: line.Groups[2].Value, Security: line.Groups[3].Value.Contains("ecurity", StringComparison.Ordinal))).ToArray();
        string[] held = [.. (await system.RunAsync(new("apt-mark", "showhold"), token).ConfigureAwait(false)).Lines];
        int security = waiting.Count(update => update.Security);
        Phrase next = $"Install them with your update program, or with: {Exact("sudo apt update && sudo apt full-upgrade")}";
        var items = waiting.OrderByDescending(update => update.Security).Select(update => new ProbeChoice(update.Name, update.Name) { Detail = update.Security ? (Phrase)$"{Exact(update.Version)}, security" : (Phrase)Exact(update.Version) })
            .Concat(held.Select(name => new ProbeChoice(name, name) { Detail = (Phrase)$"held back by a person" })).ToArray();
        Phrase? kept = held.Length == 0 ? null : (Phrase)$"These are held back: {List(held)}.";
        var result = security > 0 ? Evidence.Bad(Sentences($"Security updates are waiting: {security}. All updates: {waiting.Length}.", kept), next)
            : waiting.Length > 0 ? Evidence.Info(Sentences($"Updates are waiting: {waiting.Length}.", kept), next)
            : held.Length > 0 ? Evidence.Info(Sentences($"No update is waiting.", kept), $"Let {Exact(held[0])} update again with: {Exact("sudo apt-mark unhold " + ShellText.Quote(held[0]))}")
            : Evidence.Good($"No update is waiting, according to the package lists on this computer.");
        return result with { Choices = items.Length == 0 ? null : items };
    }

    private static async Task<PrimitiveResult> DnfUpdatesAsync(ILinuxSystem system, CancellationToken token)
    {
        if (!system.HasTool("dnf5")) throw new IncompleteException($"This version of dnf can't list updates in a form that KillerBench reads.");
        // The system's own lists, read where they are. By itself dnf would copy all of them into the person's home folder.
        var answer = await system.RunAsync(new("dnf", "-C", "--setopt=cachedir=/var/cache/libdnf5", "check-upgrade", "--json") { Expected = [0, 100], LeavesNothing = true, Limit = TimeSpan.FromMinutes(2) }, token).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(answer.Output)) return Waiting([], "");
        using var list = JsonDocument.Parse(answer.Output);
        return Waiting(list.RootElement.TryGetProperty("upgrades", out var upgrades)
            ? [.. upgrades.EnumerateArray().Select(update => (update.GetProperty("name").GetString() ?? "", update.GetProperty("evr").GetString() ?? ""))] : [], "sudo dnf upgrade");
    }

    private static async Task<PrimitiveResult> ZypperUpdatesAsync(ILinuxSystem system, CancellationToken token)
    {
        var answer = await system.RunAsync(new("zypper", "--non-interactive", "--no-refresh", "--xmlout", "list-updates") { Limit = TimeSpan.FromMinutes(2) }, token).ConfigureAwait(false);
        try
        {
            var list = XDocument.Parse(answer.Output).Descendants("update-list").FirstOrDefault() ?? throw new FormatException((Phrase)$"zypper gave no list.");
            return Waiting([.. list.Elements("update").Select(update => ((string?)update.Attribute("name") ?? "", (string?)update.Attribute("edition") ?? ""))], "sudo zypper update");
        }
        catch (XmlException error) { throw new FormatException("zypper: " + error.Message); }
    }

    private static PrimitiveResult Waiting((string Name, string Version)[] updates, string command) =>
        updates.Length == 0 ? Evidence.Good($"No update is waiting, according to the package lists on this computer.")
        : Evidence.Info($"Updates are waiting: {updates.Length}.", $"Install them with your update program, or with: {Exact(command)}") with { Choices = [.. updates.Select(update => new ProbeChoice(update.Name, update.Name) { Detail = update.Version })] };

    private static Task<PrimitiveResult> ListsAsync(ILinuxSystem system, CancellationToken token) => Task.FromResult(Lists(system));

    /// <summary>When the last refresh was. These are the times of the download. The server's own date is inside the files. Nothing here tells whether every source answered.</summary>
    internal static DateTimeOffset? Refreshed(ILinuxSystem system)
    {
        return PackageManager.Of(system) switch
        {
            PackageKind.Apt => system.Facts(SomeSourceAnswered)?.Modified ?? Newest("/var/lib/apt/periodic/update-stamp", "/var/lib/apt/lists/partial"),
            // When a source has nothing new, dnf leaves its index alone and marks the list of packages with the time it asked.
            PackageKind.Dnf => Newest([.. system.List("/var/cache/libdnf5").Select(folder => "/var/cache/libdnf5/" + folder + "/repodata").SelectMany(folder =>
                system.List(folder).Where(file => file == "repomd.xml" || file.Contains("-primary.xml", StringComparison.Ordinal)).Select(file => folder + "/" + file))]),
            _ => Newest([.. system.List("/var/cache/zypp/raw").Select(folder => "/var/cache/zypp/raw/" + folder + "/repodata/repomd.xml")])
        };

        DateTimeOffset? Newest(params string[] files) => files.Select(system.Facts).OfType<FileFacts>().Max(file => (DateTimeOffset?)file.Modified);
    }

    internal static PrimitiveResult Lists(ILinuxSystem system)
    {
        if (PackageManager.Of(system) is not { } kind) return PackageManager.Unknown;
        Phrase next = kind switch
        {
            PackageKind.Apt => (Phrase)$"Refresh them and see every error with: {Exact("sudo apt update")}",
            PackageKind.Dnf => (Phrase)$"Refresh them and see every error with: {Exact("sudo dnf makecache")}",
            _ => (Phrase)$"Refresh them and see every error with: {Exact("sudo zypper refresh")}"
        };
        if (Refreshed(system) is not { } refreshed) return Evidence.Bad($"The package lists were never downloaded, so this computer doesn't know about updates.", next);
        var age = system.Now - refreshed;
        if (age.TotalDays < OldListsDays) return Evidence.Good(age.TotalDays < 1 ? (Phrase)$"The package lists were refreshed today." : (Phrase)$"The package lists were refreshed {Say.Time(age)} ago.");
        return Evidence.Bad($"The package lists are {Say.Time(age)} old, so this computer doesn't know about newer updates.", next);
    }

    private static async Task<PrimitiveResult> DamagedAsync(ILinuxSystem system, CancellationToken token)
    {
        if (PackageManager.Of(system) is null) return PackageManager.Unknown;
        var found = new Evidence();
        var (files, complete) = await DamagedFilesAsync(system, null, token).ConfigureAwait(false);
        foreach (var (path, what) in files) found.Found(path, detail: what);
        if (!complete) found.Missed($"Some files can only be read as root.");
        return found.Result($"Every program file is as its package brought it.", names => $"These program files are damaged or missing: {names}.",
            first => $"Find the package of the first file with: {Exact((PackageManager.Of(system) == PackageKind.Apt ? "dpkg -S " : "rpm -qf ") + ShellText.Quote(first.Value))}. Then install that package again, with its name in place of {Exact("NAME")}: {Exact(ReinstallRepair.Command(system) + "NAME")}");
    }

    /// <summary>The files of one package, or of all, that aren't as the package brought them, and whether every file could be read.</summary>
    internal static async Task<(IReadOnlyList<(string Path, Phrase What)> Files, bool Complete)> DamagedFilesAsync(ILinuxSystem system, string? package, CancellationToken token)
    {
        var call = PackageManager.Of(system) == PackageKind.Apt ? new ToolCall("dpkg", package is null ? ["--verify"] : ["--verify", package]) : new ToolCall("rpm", package is null ? ["-Va", "--nodeps"] : ["-V", "--nodeps", package]);
        var answer = await system.RunAsync(call with { Expected = [], Limit = TimeSpan.FromMinutes(20) }, token).ConfigureAwait(false);
        var damaged = new List<(string, Phrase)>();
        bool complete = system.IsRoot;
        // Both tools write the same columns: what differs, a letter for settings and other files that may change, the path.
        foreach (Match line in Verified().Matches(answer.Output))
        {
            string path = line.Groups[3].Value, differs = line.Groups[1].Value;
            // Settings are meant to be changed, and everything in /etc is one. Manuals and translations are left out on purpose on small systems.
            if (line.Groups[2].Value.Length > 0 || new[] { "/etc/", "/usr/share/doc/", "/usr/share/man/", "/usr/share/info/", "/usr/share/locale/" }.Any(folder => path.StartsWith(folder, StringComparison.Ordinal))) continue;
            if (path.EndsWith(" (Permission denied)", StringComparison.Ordinal) || differs.Trim('?').Length == 0) complete = false;
            else if (differs == "missing") damaged.Add((path, (Phrase)$"is missing"));
            else if (differs.Length > 2 && differs[2] == '5') damaged.Add((path, (Phrase)$"was changed"));
        }
        if (answer.ExitCode != 0 && string.IsNullOrWhiteSpace(answer.Output)) (call with { Expected = [0] }).Accept(answer);
        return (damaged, complete);
    }

    private static async Task<PrimitiveResult> RestartAsync(ILinuxSystem system, CancellationToken token)
    {
        var kind = PackageManager.Of(system);
        var found = new Evidence();
        found.Read(() =>
        {
            string running = Kernels.Running(system);
            if (Kernels.Installed(system) is [.., var newest] && newest != running) found.Found("kernel", $"kernel {Exact(newest)} (now running: {Exact(running)})");
        });
        if (system.Exists("/run/reboot-required"))
            found.Read(() =>
            {
                string[] packages = system.Exists("/run/reboot-required.pkgs") ? [.. system.ReadText("/run/reboot-required.pkgs").Split('\n', StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.Ordinal)] : [];
                foreach (var (package, label) in packages.Select(name => (name, (Phrase)Exact(name))).DefaultIfEmpty(("an update", (Phrase)$"an update"))) found.Found(package, label, $"was updated while it was in use");
            });
        if (kind == PackageKind.Dnf) await found.ReadAsync(() => CoreUpdatedAsync(system, found, token)).ConfigureAwait(false);
        if (kind == PackageKind.Zypper)
            await found.ReadAsync(async () =>
            {
                // 102 is zypper's own number for "restart the computer".
                if ((await system.RunAsync(new("zypper", "needs-rebooting") { Expected = [0, 102] }, token).ConfigureAwait(false)).ExitCode == 102) found.Found("core", $"core libraries or services", $"were updated after the computer started");
            }).ConfigureAwait(false);
        return found.Result($"No update waits for a restart.", names => $"A restart is needed before these are in use: {names}.", $"Save your work and restart the computer.");
    }

    // The programs that nothing can replace while they run. dnf has a question for this too, but it wants to download lists first.
    private static async Task CoreUpdatedAsync(ILinuxSystem system, Evidence found, CancellationToken token)
    {
        string started = system.ReadText("/proc/stat").Split('\n').First(line => line.StartsWith("btime ", StringComparison.Ordinal));
        long start = long.Parse(started["btime ".Length..], CultureInfo.InvariantCulture);
        var call = new ToolCall("rpm", "-q", "--qf", "%{NAME} %{INSTALLTIME}\\n", "glibc", "systemd", "dbus-broker", "dbus-daemon", "linux-firmware", "microcode_ctl") { Expected = [] };
        var answer = await system.RunAsync(call, token).ConfigureAwait(false);
        var installed = answer.Lines.Select(line => line.Split(' ')).Where(words => words.Length == 2).Select(words => (Name: words[0], Time: long.Parse(words[1], CultureInfo.InvariantCulture))).ToArray();
        if (installed.Length == 0) (call with { Expected = [0] }).Accept(answer);
        foreach (string name in installed.Where(package => package.Time > start).Select(package => package.Name).Distinct(StringComparer.Ordinal)) found.Found(name, detail: $"was updated after the computer started");
    }

    private static Task<PrimitiveResult> ReleaseAsync(ILinuxSystem system, CancellationToken token)
    {
        var release = OsRelease.Read(system);
        Phrase name = (release.GetValueOrDefault("PRETTY_NAME") ?? release.GetValueOrDefault("NAME")) is { } called ? (Phrase)Exact(called) : (Phrase)$"This system";
        if (EndDate() is not { } end) throw new IncompleteException($"{name} doesn't say how long it gets updates.");
        int days = end.DayNumber - DateOnly.FromDateTime(system.Now.UtcDateTime).DayNumber;
        string date = end.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return Task.FromResult(days < 0 ? Evidence.Bad($"{name} hasn't been getting its regular updates since {Exact(date)}.", $"Back up your files, then move to a newer version.")
            : days <= EndIsNearDays ? Evidence.Info(days == 0 ? (Phrase)$"{name} gets updates until {Exact(date)}. That is today." : Plural(days, $"{name} gets updates until {Exact(date)}. That is tomorrow.", $"{name} gets updates until {Exact(date)}. That is in {days} days."), $"Plan the move to a newer version.")
            : Evidence.Good($"{name} gets updates until {Exact(date)}."));

        DateOnly? EndDate()
        {
            if (release.TryGetValue("SUPPORT_END", out string? stated)) return DateOnly.Parse(stated, CultureInfo.InvariantCulture);
            // Mint and others name the Ubuntu or Debian version they are built on.
            var (table, series) = release.TryGetValue("UBUNTU_CODENAME", out string? ubuntu) ? ("ubuntu", ubuntu) : release.TryGetValue("DEBIAN_CODENAME", out string? debian) ? ("debian", debian)
                : release.GetValueOrDefault("ID") is "ubuntu" or "debian" ? (release["ID"], release.GetValueOrDefault("VERSION_CODENAME", "")) : ("", "");
            if (table.Length == 0) return null;
            string file = "/usr/share/distro-info/" + table + ".csv";
            if (!system.Exists(file)) throw new IncompleteException($"The list with the end dates isn't installed. It comes with the package {Exact("distro-info-data")}.");
            string[][] rows = [.. system.ReadText(file).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.Split(','))];
            int seriesColumn = Array.IndexOf(rows[0], "series"), endColumn = Array.IndexOf(rows[0], "eol");
            return rows.FirstOrDefault(row => row.Length > endColumn && row[seriesColumn] == series) is { } found && found[endColumn].Length > 0 ? DateOnly.Parse(found[endColumn], CultureInfo.InvariantCulture) : null;
        }
    }

    private static async Task<PrimitiveResult> FlatpakAsync(ILinuxSystem system, CancellationToken token)
    {
        if (!system.HasTool("flatpak")) return Evidence.Absent($"Flatpak isn't installed.");
        var found = new Evidence();
        if (!system.IsRoot) await found.ReadAsync(() => LookAsync(own: true)).ConfigureAwait(false);
        await found.ReadAsync(() => LookAsync(own: false)).ConfigureAwait(false);
        return found.Result($"Every Flatpak app is complete.", names => $"These Flatpak apps are damaged: {names}.", $"Repair them with: {Exact("flatpak repair --user")}, or for the whole system: {Exact("sudo flatpak repair")}");

        async Task LookAsync(bool own)
        {
            foreach (var app in await DamagedFlatpaksAsync(system, own, token).ConfigureAwait(false)) found.Found(app.Value, Exact(app.Label), app.Detail is { } detail ? Phrase.From(detail) : null);
        }
    }

    /// <summary>The damaged Flatpak apps of the person or of the system. Reads only, but it reads every file of every app.</summary>
    internal static async Task<IReadOnlyList<ProbeChoice>> DamagedFlatpaksAsync(ILinuxSystem system, bool own, CancellationToken token)
    {
        // Without a store there is no app. Flatpak would make one now, and for the one of the system it would ask for a password.
        if (!system.Exists((own ? system.Home + "/.local/share" : "/var/lib") + "/flatpak/repo/config")) return [];
        string scope = own ? "--user" : "--system";
        var run = await system.RunAsync(new("flatpak", "repair", scope, "--dry-run") { Limit = TimeSpan.FromMinutes(10) }, token).ConfigureAwait(false);
        if (!run.Lines.Any(line => line.StartsWith("Checking remotes", StringComparison.Ordinal))) throw new FormatException("flatpak repair.");
        // It names the damage on the error channel and ends with 0.
        var damaged = FlatpakToDelete().Matches(run.Error).Select(app => new ProbeChoice(app.Groups[1].Value, app.Groups[1].Value) { Detail = app.Groups[2].Value == "missing" ? (Phrase)$"Files of it are missing." : (Phrase)$"Files of it are damaged." }).ToList();
        // After a repair that couldn't download, the app is no longer in the store. Then nothing looks at it any more.
        var seen = FlatpakVerified().Matches(run.Output).Select(app => app.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
        foreach (string line in (await system.RunAsync(new("flatpak", "list", scope, "--columns=ref"), token).ConfigureAwait(false)).Lines)
        {
            string name = line[(line.StartsWith("app/", StringComparison.Ordinal) ? 4 : line.StartsWith("runtime/", StringComparison.Ordinal) ? 8 : 0)..];
            if (name.Count(letter => letter == '/') != 2) throw new FormatException("flatpak list.");
            if (!seen.Contains(name)) damaged.Add(new(name.Split('/')[0], name.Split('/')[0]) { Detail = (Phrase)$"It has to be downloaded again." });
        }
        return damaged;
    }

    [GeneratedRegex(@"^Dry run: Deleting ref (?:[^:\s]+:)?(?:app|runtime)/([^/\s]+)/\S+ due to (missing|invalid|\d+)", RegexOptions.Multiline)]
    private static partial Regex FlatpakToDelete();

    [GeneratedRegex(@"^\[\d+/\d+\] Verifying (?:[^:\s]+:)?(?:app|runtime)/([^\s\u2026]+?)(?:\u2026|\.{3})?\s*$", RegexOptions.Multiline)]
    private static partial Regex FlatpakVerified();

    private static async Task<PrimitiveResult> SnapAsync(ILinuxSystem system, CancellationToken token)
    {
        if (!system.HasTool("snap")) return Evidence.Absent($"Snap isn't installed.");
        var found = new Evidence();
        var call = new ToolCall("snap", "changes") { Expected = [0, 1] };
        var changes = await system.RunAsync(call, token).ConfigureAwait(false);
        if (changes.ExitCode == 1 && !changes.Error.Contains("no changes found", StringComparison.Ordinal)) (call with { Expected = [0] }).Accept(changes);
        foreach (Match failed in FailedChange().Matches(changes.Output)) found.Found(failed.Groups[1].Value, Exact(failed.Groups[2].Value.Trim()));
        var old = await OldSnapsAsync(system, token).ConfigureAwait(false);
        if (found.Count > 0 || old.Count == 0)
            return found.Result($"No snap is left over, and no change failed.", names => $"These changes to snaps failed: {names}.", first => $"To see why the first one failed, run: {Exact("snap change " + first.Value)}");
        return Evidence.Info($"Old versions of snaps that are kept to go back to: {old.Count}. They take {Say.Size((ulong)old.Sum(snap => SnapSize(system, snap.Value)))}.");
    }

    /// <summary>The switched-off versions, as NAME_REVISION.</summary>
    internal static async Task<IReadOnlyList<ProbeChoice>> OldSnapsAsync(ILinuxSystem system, CancellationToken token) =>
        [.. (await system.RunAsync(new("snap", "list", "--all"), token).ConfigureAwait(false)).Lines.Skip(1).Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Where(words => words.Length >= 6 && words[^1].Split(',').Contains("disabled", StringComparer.Ordinal))
            .Select(words => new ProbeChoice(words[0] + "_" + words[2], (Phrase)$"{Exact(words[0])}, version {Exact(words[1])}") { Detail = SnapSize(system, words[0] + "_" + words[2]) is > 0 and var size ? Say.Size((ulong)size) : null })];

    private static long SnapSize(ILinuxSystem system, string snap) => system.Facts("/var/lib/snapd/snaps/" + snap + ".snap")?.Size ?? 0;

    [GeneratedRegex(@"^Inst (\S+) (?:\[[^\]]*\] )?\((\S+) ([^)]*)\)", RegexOptions.Multiline)]
    private static partial Regex AptInstall();

    [GeneratedRegex(@"^(missing|[A-Za-z0-9?.]{8,9}) +([a-z]?) *(/.*?)\r?$", RegexOptions.Multiline)]
    private static partial Regex Verified();

    [GeneratedRegex(@"^ +duplicate with ""([^""]+)""")]
    private static partial Regex DuplicateWith();

    [GeneratedRegex(@"^(\d+) +Error +\S+ +\S+ +(.+)$", RegexOptions.Multiline)]
    private static partial Regex FailedChange();
}
