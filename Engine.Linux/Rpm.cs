using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace KillerBench.Engine.Linux;

/// <summary>
/// dnf and zypper for the repairs: started so that they never wait for an answer that nobody can give, asked beforehand what they
/// would do, and with what they say when they stopped before a change. Both work from the lists that are there. A list that is
/// refreshed in between would make another plan than the one that was confirmed.
/// </summary>
internal static partial class Rpm
{
    // dnf looks at the whole plan, downloads everything and checks it before it starts rpm.
    private static readonly string[] Stops =
    [
        "Cache-only enabled but no cache", "Failed to download ", "Failed to resolve the transaction", "Failed to obtain ", "Rpm transaction check failed", "Signature verification failed", "is configured to be read-only"
    ];
    // Its own numbers: an error before it touched a package, no root, no source, another program has the lock, no such package.
    private static readonly int[] StoppedBefore = [4, 5, 6, 7, 104];
    // What dnf says when it understood the question and has no such package. Anything else that fails is no answer.
    private static readonly string[] Refusals = ["installed, but not available", "cannot reinstall", "No match for argument"];
    // The lists as they are, but a package may be downloaded. What a package only recommends stays away.
    private static readonly string[] AsConfirmed = ["--setopt=cacheonly=metadata", "--setopt=install_weak_deps=0"];

    public static ToolCall Dnf(params string[] arguments) =>
        new("dnf", arguments) { Untouched = answer => Stops.Any(sign => answer.Error.Contains(sign, StringComparison.Ordinal)) };

    /// <summary>It ends with 102 or 103 when everything worked and something should be started again.</summary>
    public static ToolCall Zypper(params string[] arguments) => new("zypper", ["--non-interactive", .. arguments])
    {
        Works = [0, 102, 103],
        // 8 is any failure of the change. With this sentence it was the download, and KillerBench has everything downloaded before the first package.
        Untouched = answer => StoppedBefore.Contains(answer.ExitCode) || answer.ExitCode == 8 && (answer.Error + answer.Output).Contains("Problem retrieving the package file from the repository", StringComparison.Ordinal)
    };

    /// <summary>The packages that brought these files, as NAME.ARCH. A package is named once for each of its files. The files needn't be there any more.</summary>
    public static async Task<IReadOnlyList<string>> OwnersAsync(ILinuxSystem system, IEnumerable<string> files, CancellationToken token)
    {
        // It counts the files that belong to nobody, and says so in a sentence.
        var answer = await system.RunAsync(new("rpm", ["-qf", "--queryformat", "%{NAME}.%{ARCH}\\n", .. files]) { Expected = [] }, token).ConfigureAwait(false);
        return [.. answer.Lines.Where(line => Package().IsMatch(line))];
    }

    /// <summary>The versions in which this package is there, the newest first. More than one means that a change was cut off, or that it is a kernel.</summary>
    public static async Task<IReadOnlyList<string>> VersionsAsync(ILinuxSystem system, string package, CancellationToken token)
    {
        var answer = await system.RunAsync(new("rpm", "-q", "--queryformat", "%{EPOCHNUM}|%{VERSION}-%{RELEASE}\\n", package), token).ConfigureAwait(false);
        string[][] versions = [.. answer.Lines.Select(line => line.Split('|'))];
        if (versions.Length == 0 || !versions.All(version => version is [{ Length: > 0 }, { Length: > 0 }])) throw new FormatException("rpm says '" + answer.Output.Trim() + "' about " + package + ".");
        return [.. versions.OrderByDescending(version => int.Parse(version[0], CultureInfo.InvariantCulture)).ThenByDescending(version => version[1], Comparer<string>.Create(Kernels.Compare)).Select(version => version[0] == "0" ? version[1] : version[0] + ":" + version[1])];
    }

    /// <summary>True when a script of the package writes what the computer starts with.</summary>
    public static async Task<bool> WritesStartupFilesAsync(ILinuxSystem system, string package, CancellationToken token) =>
        StartupTools().IsMatch((await system.RunAsync(new("rpm", "-q", "--scripts", package), token).ConfigureAwait(false)).Output);

    /// <summary>dnf's own form of one version of a package: NAME-VERSION.ARCH.</summary>
    public static string Exact(string package, string version)
    {
        int arch = package.LastIndexOf('.');
        return package[..arch] + "-" + version + package[arch..];
    }

    /// <summary>What it would do to install the same version again. It only practices.</summary>
    public static async Task<PackagePlan> AgainPlanAsync(ILinuxSystem system, string package, string version, CancellationToken token) => PackageManager.Of(system) == PackageKind.Dnf
        ? await DnfPlanAsync(system, token, "reinstall", Exact(package, version)).ConfigureAwait(false) : await ZypperPlanAsync(system, token, "install", ["--force"], package + "=" + version).ConfigureAwait(false);

    public static ToolCall Again(ILinuxSystem system, string package, string version) => PackageManager.Of(system) == PackageKind.Dnf
        ? Dnf([.. AsConfirmed, "reinstall", "--assumeyes", Exact(package, version)]) : Zypper(["--no-refresh", "install", "--force", .. InAdvance, package + "=" + version]);

    private static async Task<PackagePlan> DnfPlanAsync(ILinuxSystem system, CancellationToken token, string command, params string[] packages)
    {
        // It shows the whole plan, asks whether to go on, answers with no by itself, and ends with 1.
        var call = new ToolCall("dnf", [.. AsConfirmed, command, "--assumeno", .. packages]) { Expected = [0, 1], Limit = TimeSpan.FromMinutes(2) };
        var answer = await system.RunAsync(call, token).ConfigureAwait(false);
        int summary = answer.Output.IndexOf("Transaction Summary:", StringComparison.Ordinal);
        if (summary < 0)
        {
            string? refusal = answer.Error.Split('\n').FirstOrDefault(line => Refusals.Any(sign => line.Contains(sign, StringComparison.Ordinal)));
            if (refusal is not null) return new([], [], answer.Output) { Refusal = refusal };
            (call with { Expected = [0] }).Accept(answer);
            throw new FormatException("dnf gave no summary.");
        }
        var installs = new List<ProbeChoice>();
        var removes = new List<string>();
        string group = "", last = "";
        int steps = 0;
        foreach (string line in answer.Output[..summary].Split('\n'))
        {
            if (line.EndsWith(':') && !line.StartsWith(' ')) group = line;
            if (DnfStep().Match(line) is not { Success: true } step) continue;
            steps++;
            string name = step.Groups[2].Value + "." + step.Groups[3].Value, version = step.Groups[4].Value.StartsWith("0:", StringComparison.Ordinal) ? step.Groups[4].Value[2..] : step.Groups[4].Value;
            // The line below a package names what it takes the place of. That is itself, or another one that goes.
            if (step.Groups[1].Success) { if (name != last) removes.Add(name); }
            else if (group.StartsWith("Removing", StringComparison.Ordinal)) removes.Add(name);
            else installs.Add(new(name + "=" + version, last = name) { Detail = version });
        }
        if (steps == 0 || steps != DnfCount().Matches(answer.Output[summary..]).Sum(count => int.Parse(count.Groups[1].Value, CultureInfo.InvariantCulture))) throw new FormatException("dnf's list and its summary don't fit together.");
        return new(installs, removes, answer.Output);
    }

    // What a package only recommends stays away, and everything is downloaded before the first package is touched.
    private static readonly string[] InAdvance = ["--no-recommends", "--download", "in-advance"];

    private static async Task<PackagePlan> ZypperPlanAsync(ILinuxSystem system, CancellationToken token, string command, string[] options, params string[] packages)
    {
        // 4 is an error and also "there is no way", and 104 is "there is no such package".
        var call = new ToolCall("zypper", ["--non-interactive", "--no-refresh", "--xmlout", command, "--dry-run", .. options, .. InAdvance, .. packages]) { Expected = [0, 4, 104], Limit = TimeSpan.FromMinutes(2) };
        var answer = await system.RunAsync(call, token).ConfigureAwait(false);
        XDocument plan;
        try { plan = XDocument.Parse(answer.Output); }
        catch (XmlException error) { throw new FormatException("zypper: " + error.Message); }
        if (answer.ExitCode != 0)
        {
            string? refusal = plan.Descendants("message").Select(message => message.Value.Trim()).FirstOrDefault(text => text.StartsWith("Problem: ", StringComparison.Ordinal) || text.StartsWith("No provider of ", StringComparison.Ordinal));
            if (refusal is not null) return new([], [], answer.Output) { Refusal = ProblemNumber().Replace(refusal.Split('\n')[0], "") };
            (call with { Expected = [0] }).Accept(answer);
        }
        var summary = plan.Descendants("install-summary").SingleOrDefault() ?? throw new FormatException("zypper gave no summary.");
        var steps = summary.Elements().Where(group => group.Name.LocalName.StartsWith("to-", StringComparison.Ordinal)).SelectMany(group => group.Elements("solvable"), (group, step) =>
            (Goes: group.Name.LocalName == "to-remove", Kind: Word(step, "type"), Name: Word(step, "name") + "." + Word(step, "arch"), Version: Word(step, "edition"), Before: (string?)step.Attribute("edition-old"))).ToArray();
        // It counts only packages. Patterns, which are names for a group of packages, stand beside them.
        if (steps.Count(step => step.Kind == "package") != int.Parse(Word(summary, "packages-to-change"), CultureInfo.InvariantCulture)) throw new FormatException("zypper's list and its summary don't fit together.");
        return new([.. steps.Where(step => !step.Goes).Select(step => new ProbeChoice(step.Name + "=" + step.Version, step.Name) { Detail = step.Before is null ? "new, " + step.Version : step.Before == step.Version ? step.Version : step.Before + " to " + step.Version })],
            [.. steps.Where(step => step.Goes).Select(step => step.Name)], answer.Output);
    }

    private static string Word(XElement element, string name) => (string?)element.Attribute(name) ?? throw new FormatException("zypper names no " + name + ".");

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9+._-]*\.[a-z0-9_]+$")]
    private static partial Regex Package();

    [GeneratedRegex("dracut|initrd|kernel-install|grub2-")]
    private static partial Regex StartupTools();

    // " cups  x86_64 1:2.4.16-3.fc44 fedora  7.8 MiB", and below it "   replacing cups x86_64 1:2.4.16-2.fc44 updates 7.8 MiB".
    [GeneratedRegex(@"^ +(replacing )?(\S+) +(\S+) +(\d+:\S+) ")]
    private static partial Regex DnfStep();

    [GeneratedRegex(@"^ [A-Z][A-Za-z ]*: +(\d+) packages?\r?$", RegexOptions.Multiline)]
    private static partial Regex DnfCount();

    [GeneratedRegex(@"^Problem: (?:\d+: )?")]
    private static partial Regex ProblemNumber();
}
