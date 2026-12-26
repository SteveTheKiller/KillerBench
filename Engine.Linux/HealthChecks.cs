using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace KillerBench.Engine.Linux;

/// <summary>System health and signing in.</summary>
internal static partial class HealthChecks
{
    private const string Area = "System health and signing in";
    private const double LowMemoryShare = 0.05, LowSwapShare = 0.1;
    /// <summary>Percent of the last minute in which every program waited for memory.</summary>
    private const double LongWaitPercent = 10;
    private const int CrashDays = 7, ManyCrashes = 3;
    private const long LargeLogs = 5_000_000_000, LargeLogFile = 1_000_000_000;

    public static IReadOnlyList<LinuxCheck> All { get; } =
    [
        new("system.memory", Area, "Memory", MemoryAsync) { Access = CheckAccess.LogGroup },
        new("system.crashes", Area, "Program crashes", CrashesAsync) { Access = CheckAccess.LogGroup },
        new("system.hardware-errors", Area, "Hardware errors", HardwareErrorsAsync) { Access = CheckAccess.LogGroup },
        new("system.log-size", Area, "Size of the logs", LogSizeAsync),
        new("system.sign-in-files", Area, "Sign-in files", SignInFilesAsync),
        new("system.blocked", Area, "Security rules", BlockedAsync) { Access = CheckAccess.LogGroup },
        new("system.encryption", Area, "Disk encryption", EncryptionAsync),
        new("system.old-homes", Area, "Old home folders", OldHomesAsync)
    ];

    private static async Task<PrimitiveResult> MemoryAsync(ILinuxSystem system, CancellationToken token)
    {
        var values = system.ReadText("/proc/meminfo").Split('\n').Select(line => line.Split([':', ' '], StringSplitOptions.RemoveEmptyEntries)).Where(words => words.Length >= 2).ToDictionary(words => words[0], words => ulong.Parse(words[1], CultureInfo.InvariantCulture) * 1024, StringComparer.Ordinal);
        ulong total = values["MemTotal"], free = values["MemAvailable"], swap = values["SwapTotal"], freeSwap = values["SwapFree"];
        var found = new Evidence();
        if (free < total * LowMemoryShare && freeSwap <= swap * LowSwapShare) found.Found("used-up", $"memory is almost used up ({Say.Size(free)} free)");
        // Older kernels and some systems don't count this.
        if (system.Exists("/proc/pressure/memory"))
            found.Read(() =>
            {
                double wait = double.Parse(LongWait().Match(system.ReadText("/proc/pressure/memory")).Groups[1].Value, CultureInfo.InvariantCulture);
                if (wait >= LongWaitPercent) found.Found("waiting", $"programs wait for memory {wait:0} percent of the time");
            });
        await found.ReadAsync(async () =>
        {
            var ended = EndedProgram().Matches((await SystemLog.ReadAsync(system, token, "--dmesg", "--boot", "--grep=Killed process", "--output=cat").ConfigureAwait(false)).Output).Select(line => line.Groups[1].Value).ToList();
            // Desktops have a second watcher, which acts before the kernel has to.
            if (system.Exists("/usr/lib/systemd/systemd-oomd"))
                ended.AddRange(EndedEarly().Matches((await SystemLog.ReadAsync(system, token, "--boot", "--unit=systemd-oomd.service", "--grep=Killed .* due to memory", "--output=cat").ConfigureAwait(false)).Output).Select(line => line.Groups[1].Value));
            foreach (var name in Counted(ended)) found.Found(name, $"the system ended {name} to get memory back");
        }).ConfigureAwait(false);
        return found.Result($"{Say.Size(free)} of {Say.Size(total)} memory can be used, and no program was ended since the start.", names => $"The computer is short of memory: {names}.",
            $"Close programs and browser tabs you don't need. See what takes the most in the System Monitor.");
    }

    private static async Task<PrimitiveResult> CrashesAsync(ILinuxSystem system, CancellationToken token)
    {
        // The number is that of the process. Its path would name it too, but the path can hold a person's name.
        (Phrase Name, string? Number)[] crashed;
        if (system.HasTool("coredumpctl"))
        {
            var call = new ToolCall("coredumpctl", "list", "--json=short", "--since=-" + CrashDays.ToString(CultureInfo.InvariantCulture) + "d", "--no-pager") { Expected = [0, 1] };
            var answer = await system.RunAsync(call, token).ConfigureAwait(false);
            // Without access to the log it finds nothing even when others had crashes.
            if (answer.ExitCode == 1 && !SystemLog.CanRead(system)) throw new IncompleteException(SystemLog.NoAccess);
            bool none = answer.ExitCode == 1 && answer.Error.Contains("No coredumps found", StringComparison.Ordinal);
            if (answer.ExitCode == 1 && !none) (call with { Expected = [0] }).Accept(answer);
            using var list = JsonDocument.Parse(none ? "[]" : answer.Output);
            crashed = [.. list.RootElement.EnumerateArray().Select(crash => (crash.TryGetProperty("exe", out var program) && program.GetString() is { Length: > 0 } path ? Exact(path.Split('/')[^1]) : (Phrase)$"a program without a name", crash.TryGetProperty("pid", out var process) ? process.ToString() : null))];
        }
        else if (system.Exists("/usr/share/apport"))
        {
            // One file for each program, named after its path: _usr_bin_gimp-3.0.1000.crash
            var since = system.Now.AddDays(-CrashDays);
            crashed = [.. system.List("/var/crash").Where(file => file.EndsWith(".crash", StringComparison.Ordinal) && system.Facts("/var/crash/" + file)?.Modified >= since).Select(file => ((Phrase)Exact(CrashReport().Match(file) is { Success: true } name ? name.Groups[1].Value : file), (string?)null))];
        }
        else return Evidence.Absent($"Nothing on this system records crashes.");

        if (crashed.Length == 0) return Evidence.Good($"No program crashed in the last {CrashDays} days.");
        var most = crashed.GroupBy(crash => crash.Name.English, StringComparer.Ordinal).OrderByDescending(group => group.Count()).First();
        var names = List(Counted(crashed.Select(crash => crash.Name)));
        bool many = most.Count() >= ManyCrashes, recorded = system.HasTool("coredumpctl");
        Phrase found = many ? (Phrase)$"Programs crash again and again. In the last {CrashDays} days: {names}." : (Phrase)$"Crashed in the last {CrashDays} days: {names}.";
        if (recorded && !SystemLog.CanRead(system)) found = Evidence.NotAll(found, SystemLog.NoAccess);
        Phrase next = !recorded ? (Phrase)$"The reports are in {Exact("/var/crash")}."
            : most.Last() is { Number: { } number, Name: var last } ? (Phrase)$"To see the details of the last crash of {last}, run: {Exact("coredumpctl info " + number)}" : (Phrase)$"To see every crash, run: {Exact("coredumpctl list")}";
        return many ? Evidence.Bad(found, next) : Evidence.Info(found, next);
    }

    private static async Task<PrimitiveResult> HardwareErrorsAsync(ILinuxSystem system, CancellationToken token)
    {
        var found = new Evidence();
        found.Read(() =>
        {
            // Only boards with error-correcting memory have these counters.
            foreach (string memory in system.List("/sys/devices/system/edac/mc").Where(name => name.StartsWith("mc", StringComparison.Ordinal)))
                foreach (var (file, corrected) in new[] { ("ue_count", false), ("ce_count", true) })
                {
                    string path = "/sys/devices/system/edac/mc/" + memory + "/" + file;
                    if (system.Exists(path) && long.Parse(system.ReadText(path), CultureInfo.InvariantCulture) is > 0 and var errors)
                        found.Found(memory + "/" + file, corrected ? Plural(errors, $"memory ({1} error that was corrected)", $"memory ({errors} errors that were corrected)") : Plural(errors, $"memory ({1} error that couldn't be corrected)", $"memory ({errors} errors that couldn't be corrected)"));
                }
        });
        await found.ReadAsync(async () =>
        {
            string log = (await SystemLog.ReadAsync(system, token, "--dmesg", "--boot", @"--grep=\[Hardware Error\]|(I/O|medium) error, dev", "--output=cat").ConfigureAwait(false)).Output;
            foreach (var disk in Counted(BadDisk().Matches(log).Select(line => line.Groups[1].Value))) found.Found(disk, $"disk {disk}");
            if (log.Contains("[Hardware Error]", StringComparison.Ordinal)) found.Found("processor", $"processor, memory or board");
        }).ConfigureAwait(false);
        return found.Result($"The kernel has reported no hardware error since the start.", names => $"The hardware reported errors since the start: {names}.",
            $"Back up what matters. See the messages with: {Exact("journalctl -k -b -p err")}. Then check cables, memory and the drive's health.");
    }

    /// <summary>The files of the system log that one installation of the system has written.</summary>
    internal static IEnumerable<(string Name, long Size)> Journal(ILinuxSystem system, string machine) =>
        system.List("/var/log/journal/" + machine).Select(file => (file, system.Facts("/var/log/journal/" + machine + "/" + file)?.Size ?? 0));

    // By the size of the files, which everyone may see. Asking journalctl would need an account that can read the log.
    private static Task<PrimitiveResult> LogSizeAsync(ILinuxSystem system, CancellationToken token)
    {
        var found = new Evidence();
        long all = 0, journal = 0;
        foreach (string name in system.List("/var/log"))
        {
            // The journal is counted below, and lastlog looks huge but takes almost no room.
            if (name is "journal" or "lastlog") continue;
            long size = system.Facts("/var/log/" + name)?.Size ?? 0;
            all += size;
            if (size >= LargeLogFile) found.Found("/var/log/" + name, $"{Exact("/var/log/" + name)} ({Say.Size((ulong)size)})");
        }
        found.Read(() =>
        {
            foreach (string machine in system.List("/var/log/journal")) journal += Journal(system, machine).Sum(file => file.Size);
        });
        if (journal >= LargeLogs) found.Found("journal", $"the system log ({Say.Size((ulong)journal)})");
        return Task.FromResult(found.Result($"The logs take {Say.Size((ulong)(all + journal))}.", names => $"These logs are very large: {names}.", $"Something writes too much. See what, with: {Exact("journalctl -b -n 200")}. Then make the log smaller with: {Exact("sudo journalctl --vacuum-size=500M")}"));
    }

    // A program that was started with sudo can leave files of root here. Then the desktop can't start, and the sign-in screen comes back.
    private static Task<PrimitiveResult> SignInFilesAsync(ILinuxSystem system, CancellationToken token)
    {
        if (system.IsRoot) throw new IncompleteException($"This looks at the home folder of the person who can't sign in. Run this check from their account, without sudo.");
        if (system.Facts(system.Home) is not { } home) return Task.FromResult(Evidence.Bad($"The home folder of this account doesn't exist, so it can't be used to sign in to the desktop."));
        var found = new Evidence();
        if (home.Owner != system.UserId) found.Found("~", $"the home folder itself");
        foreach (string name in new[] { ".Xauthority", ".ICEauthority", ".config", ".cache", ".local", ".local/share", ".local/state", ".config/dconf", ".dbus" })
            found.Read(() =>
            {
                if (system.Facts(system.Home + "/" + name) is { } file && file.Owner != system.UserId) found.Found("~/" + name);
            });
        return Task.FromResult(found.Result($"The files that the desktop needs to start belong to this account.", names => $"These belong to someone else, so the desktop may not start: {names}.", _ => $"Make them yours again with: {Exact(GiveBack([.. found.Values]))}"));
    }

    // Deleting an account leaves its folder in /home unless somebody asks for more.
    private static async Task<PrimitiveResult> OldHomesAsync(ILinuxSystem system, CancellationToken token)
    {
        const uint Kind = 0xF000, Folder = 0x4000;
        var homes = system.List("/home").Select(name => (Path: "/home/" + name, About: system.Facts("/home/" + name))).Where(home => home.About is { Owner: > 0 } about && (about.Mode == 0 || (about.Mode & Kind) == Folder)).ToArray();
        if (homes.Length == 0) return Evidence.Absent($"There are no home folders in {Exact("/home")}.");
        var found = new Evidence();
        foreach (var account in homes.GroupBy(home => home.About?.Owner))
            await found.ReadAsync(async () =>
            {
                var answer = await system.RunAsync(new("getent", "passwd", account.Key?.ToString(CultureInfo.InvariantCulture) ?? "") { Expected = [0, 2] }, token).ConfigureAwait(false);
                if (answer.ExitCode == 2) foreach (var (path, _) in account) found.Found(path);
            }).ConfigureAwait(false);
        var names = Evidence.Some(List(found.Values));
        // An account that comes from a server is missing here whenever that server doesn't answer.
        if (found.Count > 0 && !OwnAccountsOnly(system)) throw new IncompleteException($"No account that answers right now owns these home folders: {names}. This computer can also get accounts over the network, so they may belong to one of those.");
        return found.Listing($"Every home folder belongs to an account.", () => $"These home folders belong to no account of this computer: {names}. They can be left from an account that was deleted.",
            found.Count == 0 ? null : (Phrase)$"Look at what is in them before you delete anything, with: {Exact("sudo ls -la " + string.Join(' ', found.Values.Select(ShellText.Quote)))}");
    }

    private static bool OwnAccountsOnly(ILinuxSystem system)
    {
        string? list = new[] { "/etc/nsswitch.conf", "/usr/etc/nsswitch.conf" }.FirstOrDefault(system.Exists);
        string[]? sources = list is null ? null : system.ReadText(list).Split('\n').Select(line => line.Split('#')[0].Trim()).FirstOrDefault(line => line.StartsWith("passwd:", StringComparison.Ordinal))?["passwd:".Length..].Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
        return sources is { Length: > 0 } && sources.All(source => source.StartsWith('[') || source.EndsWith(']') || source is "files" or "compat" or "systemd" or "altfiles" or "db" or "mymachines");
    }

    // Of the home folder only the folder itself, because things in it can belong to someone else on purpose. What lies in another folder of the list goes along with it.
    private static string GiveBack(string[] files)
    {
        string[] within = [.. files.Where(file => file != "~" && !files.Any(other => other != "~" && file.StartsWith(other + "/", StringComparison.Ordinal)))];
        string home = files.Contains("~", StringComparer.Ordinal) ? "sudo chown $USER: ~" : "", rest = within.Length > 0 ? "sudo chown -R $USER: " + string.Join(' ', within) : "";
        return home + (home.Length > 0 && rest.Length > 0 ? " && " : "") + rest;
    }

    private static async Task<PrimitiveResult> BlockedAsync(ILinuxSystem system, CancellationToken token)
    {
        const string AppArmor = "/sys/module/apparmor/parameters/enabled";
        bool guarded = system.Exists("/sys/fs/selinux/enforce") || system.Exists(AppArmor) && system.ReadText(AppArmor).Trim() == "Y";
        if (!guarded) return Evidence.Absent($"Neither AppArmor nor SELinux is in use.");
        var log = await SystemLog.ReadAsync(system, token, "--boot", "--grep=apparmor=\"DENIED\"|avc: +denied", "--lines=500", "--output=cat").ConfigureAwait(false);
        // The program and nothing else. The messages also name the files of the person.
        var programs = List(Counted(Denied().Matches(log.Output).Select(line => line.Groups[1].Value.Trim('(', ')'))));
        return programs.Count == 0 ? Evidence.Good($"The security rules have blocked nothing since the start.")
            : Evidence.Info($"The security rules (AppArmor or SELinux) blocked something these programs tried: {programs}.", $"That is what they are for. Only when one of these programs doesn't work, look at its messages with: {Exact("journalctl -b --grep=denied")}");
    }

    private static Task<PrimitiveResult> EncryptionAsync(ILinuxSystem system, CancellationToken token)
    {
        if (Mounts.Disks(system).FirstOrDefault(disk => disk.Point == "/") is not { } root) return Task.FromResult(Evidence.Absent($"This system doesn't run from a disk of its own."));
        if (root.Type == "zfs") throw new IncompleteException($"ZFS encrypts by itself, and KillerBench doesn't read that.");
        string device = (system.LinkTarget(root.Source) ?? root.Source).Split('/')[^1];
        return Task.FromResult(Encrypted(device) ? Evidence.Info($"The system disk is encrypted. Keep the password or the recovery key in a safe place, because nobody can replace it.") : Evidence.Info($"The system disk isn't encrypted."));

        // Down through LVM and RAID, to the disk below.
        bool Encrypted(string name)
        {
            string folder = "/sys/block/" + name;
            return system.Exists(folder + "/dm/uuid") && system.ReadText(folder + "/dm/uuid").StartsWith("CRYPT-", StringComparison.Ordinal) || system.List(folder + "/slaves").Any(Encrypted);
        }
    }

    /// <summary>Each name once, with how often it was there.</summary>
    private static IEnumerable<Phrase> Counted(IEnumerable<Phrase> names) => names.GroupBy(name => name.English, StringComparer.Ordinal).OrderByDescending(group => group.Count()).Select(group => group.Count() == 1 ? group.First() : (Phrase)$"{group.First()} ({group.Count()} times)");
    private static IEnumerable<Phrase> Counted(IEnumerable<string> names) => Counted(List(names));

    [GeneratedRegex(@"^full .*\bavg60=([0-9.]+)", RegexOptions.Multiline)]
    private static partial Regex LongWait();

    [GeneratedRegex(@"Killed process \d+ \((.*?)\)")]
    private static partial Regex EndedProgram();

    // The last part of the group's name: app-gnome-org.gimp.GIMP-4711.scope
    [GeneratedRegex(@"^Killed (?:\S*/)?(?:app-(?:gnome-|flatpak-|KDE-)?)?(\S+?)(?:-\d+)?(?:@\S*)?\.(?:scope|service|slice) due to memory", RegexOptions.Multiline)]
    private static partial Regex EndedEarly();

    // Not sr and fd: an empty disc drive says this too.
    [GeneratedRegex(@"error, dev ((?:sd|nvme|mmcblk|vd|xvd)[a-z0-9]*)")]
    private static partial Regex BadDisk();

    [GeneratedRegex(@"^_.*_([^_]+)\.\d+\.crash$")]
    private static partial Regex CrashReport();

    [GeneratedRegex(@"(?:apparmor=""DENIED""|avc: +denied).*?\bcomm=""([^""]*)""")]
    private static partial Regex Denied();
}
