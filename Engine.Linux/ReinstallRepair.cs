using System.Text.RegularExpressions;

namespace KillerBench.Engine.Linux;

/// <summary>Installs the same version of one package again when its files are damaged. A newer version is an update and not a repair, so it never puts one in its place.</summary>
internal static partial class ReinstallRepair
{
    private const TestedSystems Startup = TestedSystems.Debian13 | TestedSystems.Ubuntu2604;
    private const int FilesInAQuestion = 100;

    internal static readonly LinuxRepair Again = new("packages.reinstall", "packages.damaged", "Install a damaged package again", "Downloads the same version again and puts its files back. Settings files stay as they are. Services of the package can restart.",
        "every file of the package is as it was brought", Startup | TestedSystems.Ubuntu2404, new(DamagedAsync, ChangeAsync, WholeAsync) { LookAt = PackageAsync })
    {
        Choice = new("package", "The name of the damaged package", @"[a-z0-9][a-z0-9+.-]+(:[a-z0-9]+)?"),
        Risk = RecipeRisk.Persistent,
        InContainers = true,
        RootLooks = true,
        NeedsPower = true,
        // Looking alone reads every file of every package.
        Patience = TimeSpan.FromMinutes(25)
    };

    private static async Task<PrimitiveResult> DamagedAsync(ILinuxSystem system, CancellationToken token)
    {
        if (PackageManager.Of(system) is not PackageKind.Apt) return Evidence.Absent($"This repair is for systems with apt.");
        PackageManager.RequireIdle(system);
        var (files, _) = await PackageChecks.DamagedFilesAsync(system, null, token).ConfigureAwait(false);
        var owners = new List<string>();
        foreach (string[] some in files.Select(file => file.Path).Chunk(FilesInAQuestion))
        {
            // It takes patterns, so what would be one in a file's name is marked. It ends with 1 when one of the files belongs to nobody.
            var answer = await system.RunAsync(new("dpkg-query", ["--search", "--", .. some.Select(path => Pattern().Replace(path, @"\$0"))]) { Expected = [0, 1] }, token).ConfigureAwait(false);
            // libc6:amd64, other: /usr/lib/file. A diversion is no package.
            foreach (string line in answer.Lines.Where(line => line.Contains(": /", StringComparison.Ordinal) && !line.StartsWith("diversion by ", StringComparison.Ordinal) && !line.StartsWith("local diversion ", StringComparison.Ordinal)))
                owners.AddRange(line[..line.IndexOf(": /", StringComparison.Ordinal)].Split(", "));
        }
        bool everything = (LinuxHost.Tested(system) & Startup) != 0;
        // When the power went while dpkg wrote a package, the files that it still knows can all be right.
        var cut = (await Apt.CutOffAsync(system, token).ConfigureAwait(false)).Install;
        ProbeChoice[] packages = [.. cut.Concat(owners).Where(name => everything || !ForStarting().IsMatch(name)).GroupBy(name => name, StringComparer.Ordinal).Select(package => new ProbeChoice(package.Key, package.Key) { Detail = cut.Contains(package.Key) ? "its files were cut off" : package.Count() == 1 ? "1 file" : package.Count() + " files" })];
        return packages.Length > 0 ? Evidence.Fixable($"Packages with damaged or missing files: {packages.Length}.", packages)
            : files.Count > 0 ? Evidence.Bad($"Files are damaged or missing: {files.Count}. KillerBench doesn't put back what they belong to on this system.") : Evidence.Good($"Every program file is as its package brought it.");
    }

    private static async Task<PrimitiveResult> PackageAsync(ILinuxSystem system, string package, CancellationToken token)
    {
        PackageManager.RequireIdle(system);
        if (ForStarting().IsMatch(package) && (LinuxHost.Tested(system) & Startup) == 0) return Evidence.Bad($"The computer starts with {package}. That repair wasn't tried on this system.");
        if (Apt.Interrupted(system)) return Evidence.Bad($"The package manager was interrupted while it worked. That has to be finished first.", $"Finish it with: sudo dpkg --configure -a");
        var (files, _) = await PackageChecks.DamagedFilesAsync(system, package, token).ConfigureAwait(false);
        var (version, whole) = await InstalledAsync(system, package, token).ConfigureAwait(false);
        if (files.Count == 0 && whole) return Evidence.Good($"Every file of {package} is as it was brought.");
        var plan = await Apt.PlanAsync(system, token, "install", "--reinstall", package + "=" + version).ConfigureAwait(false);
        // apt leaves out the system's own architecture, as in libc6 for libc6:amd64.
        string plain = package.Split(':')[0];
        if (plan.Refusal is not null || plan.Installs.Count == 0) return Evidence.Bad($"The sources don't have {package} {version} any more, so its files can't be put back.", $"Install the present version instead with: sudo apt-get install --only-upgrade {package}");
        if (plan.Removes.Count > 0 || plan.Installs is not [var only] || only.Value != package + "=" + version && only.Value != plain + "=" + version)
            return Evidence.Bad($"apt would change more than {package}, so KillerBench leaves it to you: {string.Join(", ", plan.Installs.Select(item => item.Label).Concat(plan.Removes))}.", $"See everything it would do, without doing it: apt-get -s install --reinstall {package}={version}");
        if (Apt.FillsBoot(system, plan.Installs)) return PackageRepairs.FullBoot(system);
        return Evidence.Fixable(whole ? $"{package} {version} has damaged or missing files: {string.Join(", ", files.Take(5).Select(file => file.Path))}{(files.Count > 5 ? " and " + (files.Count - 5) + " more" : "")}."
            : (FormattableString)$"{package} {version} was cut off while its files were written.", [new(package + "=" + version, package) { Detail = version }]);
    }

    private static async Task<ToolCall> ChangeAsync(ILinuxSystem system, string package, CancellationToken token) =>
        Apt.Change("apt-get", "install", "--reinstall", "--yes", "--no-remove", "--option", "Dpkg::Options::=--force-confold", package + "=" + (await InstalledAsync(system, package, token).ConfigureAwait(false)).Version);

    private static async Task<PrimitiveResult> WholeAsync(ILinuxSystem system, string package, CancellationToken token)
    {
        var (files, complete) = await PackageChecks.DamagedFilesAsync(system, package, token).ConfigureAwait(false);
        if (files.Count > 0) return Evidence.Bad($"Still damaged or missing: {string.Join(", ", files.Take(5).Select(file => file.Path))}.");
        if (!(await InstalledAsync(system, package, token).ConfigureAwait(false)).Whole) return Evidence.Bad($"The files of {package} were cut off again.");
        return complete ? Evidence.Good($"Every file of {package} is as it was brought.") : PrimitiveResult.Unavailable("Some files can only be read as root.");
    }

    private static async Task<(string Version, bool Whole)> InstalledAsync(ILinuxSystem system, string package, CancellationToken token)
    {
        string about = (await system.RunAsync(new("dpkg-query", "--show", "--showformat=${db:Status-Abbrev}|${Version}", package), token).ConfigureAwait(false)).Output.Trim();
        // The second letter is the state: i is completely installed, and H is cut off in the middle.
        return about.Split('|') is [['i' or 'h', 'i' or 'H', ..] state, { Length: > 0 } version] ? (version, state is [_, 'i', not 'R', ..]) : throw new FormatException("dpkg-query says '" + about + "' about " + package + ".");
    }

    [GeneratedRegex(@"[*?\[\]\\]")]
    private static partial Regex Pattern();

    // What the computer needs before it can start anything else.
    [GeneratedRegex(@"^(?:linux-(?:image|modules|base)|grub|shim|initramfs-tools|dracut|systemd-boot)")]
    private static partial Regex ForStarting();
}
