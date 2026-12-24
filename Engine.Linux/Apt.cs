using System.Text.RegularExpressions;

namespace KillerBench.Engine.Linux;

/// <summary>apt and dpkg for the repairs: started so that they never wait for an answer that nobody can give, and asked beforehand what they would do.</summary>
internal static partial class Apt
{
    // Settings files that a person changed stay as they are. The programs that look for services to restart after an install stay out of it.
    private static readonly Dictionary<string, string> Unattended = new(StringComparer.Ordinal)
    {
        ["DEBIAN_FRONTEND"] = "noninteractive", ["UCF_FORCE_CONFFOLD"] = "1", ["APT_LISTCHANGES_FRONTEND"] = "none", ["NEEDRESTART_SUSPEND"] = "1"
    };
    // Both take their lock before they do anything, and apt downloads everything and looks at the whole plan before it starts dpkg.
    private static readonly string[] Stops =
    [
        " lock was locked by another process", "Could not get lock ", "Unable to lock the administration directory", "Unable to acquire the dpkg frontend lock",
        "E: Failed to fetch ", "E: Unable to fetch some archives", "E: You don't have enough free space in ", "E: Packages need to be removed but remove is disabled"
    ];
    // What apt says when it understood the question and has no way to do it. Anything else that fails is no answer.
    private static readonly string[] Refusals = ["nmet dependencies", "held broken packages", "was not found", "can't find an archive"];

    public static ToolCall Change(string tool, params string[] arguments) =>
        new(tool, arguments) { Settings = Unattended, Untouched = answer => Stops.Any(sign => answer.Error.Contains(sign, StringComparison.Ordinal)) };

    /// <summary>What apt-get would do. It only practices, and anyone may ask.</summary>
    public static async Task<PackagePlan> PlanAsync(ILinuxSystem system, CancellationToken token, params string[] arguments)
    {
        var call = new ToolCall("apt-get", ["-s", .. arguments]) { Expected = [0, 100] };
        var answer = await system.RunAsync(call, token).ConfigureAwait(false);
        if (answer.ExitCode != 0)
        {
            string? refusal = answer.Error.Split('\n').FirstOrDefault(line => Refusals.Any(sign => line.Contains(sign, StringComparison.Ordinal)));
            if (refusal is null) (call with { Expected = [0] }).Accept(answer);
            return new([], [], answer.Output) { Refusal = refusal is null ? null : (Phrase)Exact(refusal) };
        }
        if (!answer.Output.Contains(" newly installed", StringComparison.Ordinal)) throw new FormatException((Phrase)$"apt-get gave no summary.");
        return new([.. Install().Matches(answer.Output).Select(step => new ProbeChoice(step.Groups[1].Value + "=" + step.Groups[3].Value, step.Groups[1].Value) { Detail = step.Groups[2].Success ? (Phrase)$"{Exact(step.Groups[2].Value)} to {Exact(step.Groups[3].Value)}" : (Phrase)$"new, {Exact(step.Groups[3].Value)}" })],
            [.. Remove().Matches(answer.Output).Select(step => step.Groups[1].Value)], answer.Output) { SetsUp = answer.Output.Contains("\nConf ", StringComparison.Ordinal) };
    }

    /// <summary>The packages that dpkg would set up now, and those that it can't set up because something they need is missing.</summary>
    public static async Task<(IReadOnlyList<ProbeChoice> Ready, IReadOnlyList<string> Stuck)> WaitingAsync(ILinuxSystem system, CancellationToken token)
    {
        // Without root it also says that it can't write its log. In a dry run it doesn't have to.
        var answer = await system.RunAsync(new("dpkg", "--dry-run", "--configure", "-a") { Expected = [0, 1] }, token).ConfigureAwait(false);
        return ([.. SetUp().Matches(answer.Output).Select(line => new ProbeChoice(line.Groups[1].Value + "=" + line.Groups[2].Value, line.Groups[1].Value) { Detail = line.Groups[2].Value })],
            [.. Missing().Matches(answer.Error).Select(line => line.Groups[1].Value)]);
    }

    /// <summary>Every package that is neither completely installed nor completely gone, with what it is.</summary>
    public static async Task<IReadOnlyList<(string Name, string About)>> UnfinishedAsync(ILinuxSystem system, CancellationToken token)
    {
        var answer = await system.RunAsync(new("dpkg-query", "--show", @"--showformat=${db:Status-Abbrev}|${binary:Package}|${binary:Summary}\n"), token).ConfigureAwait(false);
        // iU |nano|small editor: what is wanted, the state, and whether it has to come again. Installed, only its settings left, and not there are fine.
        return [.. answer.Output.Split('\n').Select(line => line.Split('|', 3)).Where(words => words is [{ Length: 3 } state, _, _] && (state[1] is not ('i' or 'c' or 'n') || state[2] == 'R')).Select(words => (words[1], words[2]))];
    }

    /// <summary>
    /// The packages whose files were cut off while dpkg wrote or removed them, of all or of those that are named. Setting everything
    /// up does nothing for them. The first ones have to be installed again, and the others were on their way out, with or without their settings.
    /// </summary>
    public static async Task<(IReadOnlyList<string> Install, IReadOnlyList<string> Remove, bool WithSettings)> CutOffAsync(ILinuxSystem system, CancellationToken token, params string[] names)
    {
        var answer = await system.RunAsync(new("dpkg-query", ["--show", @"--showformat=${db:Status-Abbrev}|${binary:Package}\n", .. names]) { Expected = [0, 1] }, token).ConfigureAwait(false);
        // iHR|nano: what is wanted, the state, and whether it has to come again. H is half installed.
        var cut = answer.Output.Split('\n').Select(line => line.Split('|')).Where(words => words is [[_, 'H', ..] or [_, _, 'R', ..], { Length: > 0 }]).ToLookup(words => words[0][0], words => words[1]);
        return ([.. cut.Where(group => group.Key is not ('r' or 'p')).SelectMany(group => group)], [.. cut['r'], .. cut['p']], !cut['r'].Any());
    }

    /// <summary>True when dpkg was stopped while it wrote its own list. apt does nothing until dpkg has finished that. It counts the files that apt counts.</summary>
    public static bool Interrupted(ILinuxSystem system) => system.List("/var/lib/dpkg/updates").Any(name => name.All(char.IsAsciiDigit));

    /// <summary>True when one of these packages writes a startup file while it is set up, and /boot has no room for that.</summary>
    public static bool FillsBoot(ILinuxSystem system, IReadOnlyList<ProbeChoice> packages) =>
        packages.Any(package => package.Label.StartsWith("linux-image-", StringComparison.Ordinal) || package.Label.StartsWith("initramfs-tools", StringComparison.Ordinal) || package.Label == "dracut") && !Kernels.HasRoomForStartupFile(system);

    // Inst cups [2.4.10-2] (2.4.10-3 Debian:13.2/stable [amd64]). A new package has no version in brackets.
    [GeneratedRegex(@"^Inst (\S+)(?: \[([^\]]+)\])? \((\S+)", RegexOptions.Multiline)]
    private static partial Regex Install();

    [GeneratedRegex(@"^(?:Remv|Purg) (\S+)", RegexOptions.Multiline)]
    private static partial Regex Remove();

    [GeneratedRegex(@"^(?:Setting up|Processing triggers for) (\S+) \((\S+)\) \.\.\.", RegexOptions.Multiline)]
    private static partial Regex SetUp();

    [GeneratedRegex(@"dependency problems prevent configuration of (\S+):", RegexOptions.Multiline)]
    private static partial Regex Missing();
}
