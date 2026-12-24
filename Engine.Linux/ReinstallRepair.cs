using System.Text.RegularExpressions;

namespace KillerBench.Engine.Linux;

/// <summary>Installs the same version of one package again when its files are damaged. A newer version is an update and not a repair, so it never puts one in its place.</summary>
internal static partial class ReinstallRepair
{
    private const TestedSystems Startup = TestedSystems.Debian13 | TestedSystems.Ubuntu2604;
    private const int FilesInAQuestion = 100;

    internal static readonly LinuxRepair Again = new("packages.reinstall", "packages.damaged", "Install a damaged package again", "Downloads the same version again and puts its files back. Settings files stay as they are. Services of the package can restart.",
        "every file of the package is as it was brought", PackageRepairs.Everywhere, new(DamagedAsync, ChangeAsync, WholeAsync) { LookAt = PackageAsync })
    {
        // libc6:amd64 on Debian and Ubuntu, and glibc.x86_64 on the others.
        Choice = new("package", "The name of the damaged package", @"[A-Za-z0-9][A-Za-z0-9+._-]+(:[a-z0-9]+)?"),
        Risk = RecipeRisk.Persistent,
        InContainers = true,
        RootLooks = PackageRepairs.Everywhere,
        ByHand = (system, package) => Command(system) + package,
        NeedsPower = true,
        // Looking alone reads every file of every package.
        Patience = TimeSpan.FromMinutes(25)
    };

    /// <summary>What a person types to do the same, up to the name of the package.</summary>
    internal static string Command(ILinuxSystem system) => PackageManager.Of(system) switch
    {
        PackageKind.Dnf => "sudo dnf reinstall ",
        PackageKind.Zypper => "sudo zypper install --force ",
        _ => "sudo apt-get install --reinstall "
    };

    private static async Task<PrimitiveResult> DamagedAsync(ILinuxSystem system, CancellationToken token)
    {
        if (PackageManager.Of(system) is not { } kind) return PackageManager.Unknown;
        PackageManager.RequireIdle(system);
        var (files, _) = await PackageChecks.DamagedFilesAsync(system, null, token).ConfigureAwait(false);
        var owners = new List<string>();
        foreach (string[] some in files.Select(file => file.Path).Chunk(FilesInAQuestion))
            owners.AddRange(kind == PackageKind.Apt ? await OwnersAsync(system, some, token).ConfigureAwait(false) : await Rpm.OwnersAsync(system, some, token).ConfigureAwait(false));
        bool everything = (LinuxHost.Tested(system) & Startup) != 0;
        // When the power went while dpkg wrote a package, the files that it still knows can all be right.
        var cut = kind == PackageKind.Apt ? (await Apt.CutOffAsync(system, token).ConfigureAwait(false)).Install : [];
        var damaged = cut.Concat(owners).GroupBy(name => name, StringComparer.Ordinal).ToLookup(package => everything || !ForStarting().IsMatch(package.Key));
        ProbeChoice[] packages = [.. damaged[true].Select(package => new ProbeChoice(package.Key, package.Key) { Detail = cut.Contains(package.Key) ? (Phrase)$"its files were cut off" : Plural(package.Count(), $"{1} file", $"{package.Count()} files") })];
        string[] left = [.. damaged[false].Select(package => package.Key)];
        Phrase? also = left.Length == 0 ? null : (Phrase)$"KillerBench leaves these to you, because the computer starts with them: {List(left)}.";
        return packages.Length > 0 ? Evidence.Fixable(Sentences($"Packages with damaged or missing files: {packages.Length}.", also), packages)
            : files.Count == 0 ? Evidence.Good($"Every program file is as its package brought it.")
            : left.Length > 0 ? Evidence.Bad(Sentences($"Files are damaged or missing: {files.Count}.", also), $"Install them again with: {Exact(Command(system) + string.Join(' ', left))}")
            : Evidence.Bad($"Files are damaged or missing: {files.Count}. No package says that they are its own.");
    }

    private static async Task<IReadOnlyList<string>> OwnersAsync(ILinuxSystem system, string[] files, CancellationToken token)
    {
        // It takes patterns, so what would be one in a file's name is marked. It ends with 1 when one of the files belongs to nobody.
        var answer = await system.RunAsync(new("dpkg-query", ["--search", "--", .. files.Select(path => Pattern().Replace(path, @"\$0"))]) { Expected = [0, 1] }, token).ConfigureAwait(false);
        // libc6:amd64, other: /usr/lib/file. A diversion is no package.
        return [.. answer.Lines.Where(line => line.Contains(": /", StringComparison.Ordinal) && !line.StartsWith("diversion by ", StringComparison.Ordinal) && !line.StartsWith("local diversion ", StringComparison.Ordinal))
            .SelectMany(line => line[..line.IndexOf(": /", StringComparison.Ordinal)].Split(", "))];
    }

    private static Task<PrimitiveResult> PackageAsync(ILinuxSystem system, string package, CancellationToken token)
    {
        PackageManager.RequireIdle(system);
        return ForStarting().IsMatch(package) && (LinuxHost.Tested(system) & Startup) == 0 ? Task.FromResult(LeftToYou(system, package))
            : PackageManager.Of(system) == PackageKind.Apt ? AptAsync(system, package, token) : RpmAsync(system, package, token);
    }

    private static PrimitiveResult LeftToYou(ILinuxSystem system, string package) => Evidence.Bad($"The computer starts with {Exact(package)}, or with files that it writes. That repair wasn't tried on this system.", $"Install it again with: {Exact(Command(system) + package)}");

    private static async Task<PrimitiveResult> AptAsync(ILinuxSystem system, string package, CancellationToken token)
    {
        if (Apt.Interrupted(system)) return Evidence.Bad($"The package manager was interrupted while it worked. That has to be finished first.", $"Finish it with: {Exact("sudo dpkg --configure -a")}");
        var (files, _) = await PackageChecks.DamagedFilesAsync(system, package, token).ConfigureAwait(false);
        var (version, whole) = await InstalledAsync(system, package, token).ConfigureAwait(false);
        if (files.Count == 0 && whole) return Evidence.Good($"Every file of {Exact(package)} is as it was brought.");
        var plan = await Apt.PlanAsync(system, token, "install", "--reinstall", package + "=" + version).ConfigureAwait(false);
        // apt leaves out the system's own architecture, as in libc6 for libc6:amd64.
        string plain = package.Split(':')[0];
        if (plan.Refusal is not null || plan.Installs.Count == 0) return NotOffered(package, version, "sudo apt-get install --only-upgrade " + package);
        if (plan.Removes.Count > 0 || plan.Installs is not [var only] || only.Value != package + "=" + version && only.Value != plain + "=" + version)
            return More("apt", package, plan, "apt-get -s install --reinstall " + package + "=" + version);
        if (Apt.FillsBoot(system, plan.Installs)) return PackageRepairs.FullBoot(system);
        return whole ? Fixable(package, version, files) : Evidence.Fixable($"{Exact(package)} {Exact(version)} was cut off while its files were written.", [new(package + "=" + version, package) { Detail = version }]);
    }

    private static async Task<PrimitiveResult> RpmAsync(ILinuxSystem system, string package, CancellationToken token)
    {
        var versions = await Rpm.VersionsAsync(system, package, token).ConfigureAwait(false);
        if (versions.Count > 1) return Twice(system, package, versions);
        var (files, _) = await PackageChecks.DamagedFilesAsync(system, package, token).ConfigureAwait(false);
        if (files.Count == 0) return Evidence.Good($"Every file of {Exact(package)} is as it was brought.");
        if (await Rpm.WritesStartupFilesAsync(system, package, token).ConfigureAwait(false)) return LeftToYou(system, package);
        string version = versions[0];
        bool dnf = PackageManager.Of(system) == PackageKind.Dnf;
        var plan = await Rpm.AgainPlanAsync(system, package, version, token).ConfigureAwait(false);
        // zypper calls it a success and does nothing when no source has the package.
        if (plan.Refusal is not null || plan is { Installs.Count: 0, Removes.Count: 0, Switched.Count: 0 }) return NotOffered(package, version, (dnf ? "sudo dnf distro-sync " : "sudo zypper install --force ") + package);
        return plan.Removes.Count == 0 && plan.Switched.Count == 0 && plan.Installs is [var only] && only.Value == package + "=" + version ? Fixable(package, version, files)
            : More(dnf ? "dnf" : "zypper", package, plan, dnf ? "sudo dnf reinstall --assumeno " + Rpm.Exact(package, version) : "sudo zypper install --dry-run --force " + package + "=" + version);
    }

    // The rest of a change that was cut off. Both ways out were tried on a copy of a package list.
    private static PrimitiveResult Twice(ILinuxSystem system, string package, IReadOnlyList<string> versions) => Evidence.Bad($"{Exact(package)} is installed {versions.Count} times, because a change was cut off: {List(versions)}.",
        PackageManager.Of(system) == PackageKind.Dnf ? (Phrase)$"Put one whole package in their place with: {Exact("sudo dnf reinstall " + Rpm.Exact(package, versions[0]))}" : (Phrase)$"See how it is put in order, without doing it: {Exact("sudo zypper verify --dry-run")}");

    private static PrimitiveResult NotOffered(string package, string version, string command) => Evidence.Bad($"The sources don't have {Exact(package)} {Exact(version)} anymore, so its files can't be put back.", $"Install the present version instead with: {Exact(command)}");

    private static PrimitiveResult More(string tool, string package, PackagePlan plan, string command) =>
        Evidence.Bad($"{Exact(tool)} would change more than {Exact(package)}, so KillerBench leaves it to you: {List(plan.Installs.Select(item => item.Label).Concat(plan.Removes))}.", $"See everything it would do, without doing it: {Exact(command)}");

    private static PrimitiveResult Fixable(string package, string version, IReadOnlyList<(string Path, Phrase What)> files) =>
        Evidence.Fixable($"{Exact(package)} {Exact(version)} has damaged or missing files: {Evidence.Some(List(files.Select(file => file.Path)))}.", [new(package + "=" + version, package) { Detail = version }]);

    private static async Task<ToolCall> ChangeAsync(ILinuxSystem system, string package, CancellationToken token) => PackageManager.Of(system) == PackageKind.Apt
        ? Apt.Change("apt-get", "install", "--reinstall", "--yes", "--no-remove", "--option", "Dpkg::Options::=--force-confold", package + "=" + (await InstalledAsync(system, package, token).ConfigureAwait(false)).Version)
        : Rpm.Again(system, package, (await Rpm.VersionsAsync(system, package, token).ConfigureAwait(false))[0]);

    private static async Task<PrimitiveResult> WholeAsync(ILinuxSystem system, string package, CancellationToken token)
    {
        var (files, complete) = await PackageChecks.DamagedFilesAsync(system, package, token).ConfigureAwait(false);
        if (files.Count > 0) return Evidence.Bad($"Still damaged or missing: {List(files.Take(5).Select(file => file.Path))}.");
        if (PackageManager.Of(system) == PackageKind.Apt)
        {
            if (!(await InstalledAsync(system, package, token).ConfigureAwait(false)).Whole) return Evidence.Bad($"The files of {Exact(package)} were cut off again.");
        }
        else if (await Rpm.VersionsAsync(system, package, token).ConfigureAwait(false) is { Count: > 1 } versions) return Twice(system, package, versions);
        return complete ? Evidence.Good($"Every file of {Exact(package)} is as it was brought.") : PrimitiveResult.Unavailable((Phrase)$"Some files can only be read as root.");
    }

    private static async Task<(string Version, bool Whole)> InstalledAsync(ILinuxSystem system, string package, CancellationToken token)
    {
        string about = (await system.RunAsync(new("dpkg-query", "--show", "--showformat=${db:Status-Abbrev}|${Version}", package), token).ConfigureAwait(false)).Output.Trim();
        // The second letter is the state: i is completely installed, and H is cut off in the middle.
        return about.Split('|') is [['i' or 'h', 'i' or 'H', ..] state, { Length: > 0 } version] ? (version, state is [_, 'i', not 'R', ..]) : throw new FormatException((Phrase)$"dpkg-query says '{Exact(about)}' about {Exact(package)}.");
    }

    [GeneratedRegex(@"[*?\[\]\\]")]
    private static partial Regex Pattern();

    // What the computer needs before it can start anything else.
    [GeneratedRegex(@"^(?:linux-(?:image|modules|base)|kernel[.-]|kmod-|grub|shim|initramfs-tools|dracut|systemd-boot)")]
    private static partial Regex ForStarting();
}
