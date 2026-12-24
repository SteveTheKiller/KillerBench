using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using KillerBench.Cli.Linux;
using KillerBench.Engine.Linux;

/// <summary>Long lines on a terminal: they break between words, keep their column, and never cut a command that someone wants to copy.</summary>
internal static partial class LinuxTerminalChecks
{
    internal static async Task RunAsync()
    {
        Sentences();
        Commands();
        Languages();
        await PlainAsync();
        EveryCommandIsKnown();
        Console.WriteLine("PASS: long lines of the Linux command line break between words at 80 and 120 columns, commands stay whole, and files and JSON get no breaks.");
    }

    private static void Sentences()
    {
        const string Sound = "              The sound card has no output, so there is nothing to play to. That is usual in a virtual machine.";
        Wrapped(80, Sound, "              The sound card has no output, so there is nothing to play to. That", "              is usual in a virtual machine.");
        Wrapped(120, Sound, Sound);
        // The second line of a list starts below the words of the first, not below its dash.
        Wrapped(40, "    - cups.service: Prints documents for everyone", "    - cups.service: Prints documents for", "      everyone");
        // The text beside a name stays in its column.
        Wrapped(80, "  killerbench-cli scan [--area NAME]... [--json]   every check, or only those of an area", "  killerbench-cli scan [--area NAME]... [--json]   every check, or only those of", "                                                   an area");
        // With too little room beside it, the text goes below.
        Wrapped(40, "packages.finish-installs    Finish installing packages", "packages.finish-installs    Finish", "installing packages");
        // Exactly as long as the terminal is wide, and what comes from a terminal that doesn't know its width.
        Wrapped(80, new string('a', 78) + " b", new string('a', 78) + " b");
        Wrapped(0, Sound, Sound);
        Wrapped(80, "", "");
    }

    private static void Commands()
    {
        const string Restart = "systemctl --user restart pipewire pipewire-pulse wireplumber";
        Wrapped(80, "              Next: Start the sound service again with: " + Restart, "              Next: Start the sound service again with:", "              " + Restart);
        Wrapped(120, "              Next: Start the sound service again with: " + Restart, "              Next: Start the sound service again with: " + Restart);
        const string Offer = "KillerBench can repair this: Restart sound. Look at it with: killerbench-cli repair devices.sound-restart";
        Wrapped(80, Offer, "KillerBench can repair this: Restart sound. Look at it with:", "killerbench-cli repair devices.sound-restart");
        Wrapped(120, Offer, Offer);
        // What follows a command that got its own line doesn't stand behind it. The last one fits to the column.
        Wrapped(80, "              Next: Something writes too much. See what, with: journalctl -b -n 200. Then make the log smaller with: sudo journalctl --vacuum-size=500M",
            "              Next: Something writes too much. See what, with:", "              journalctl -b -n 200.", "              Then make the log smaller with: sudo journalctl --vacuum-size=500M");
        // One that is too long for its column moves to the left, and one that is too long for the terminal is left to the terminal.
        const string Force = "sudo zypper install --force NetworkManager=1.54.3-160100.2.1.x86_64";
        Wrapped(80, "              Next: Install the present version with: " + Force, "              Next: Install the present version with:", "             " + Force);
        string close = "killerbench-cli review " + new string('A', 64);
        Wrapped(80, "    " + close, close);
        Wrapped(120, "    " + close, "    " + close);
        // How to get the package stands on a line of its own.
        const string Install = "sudo zypper addrepo -f https://packages.killertools.net/killertools.repo && sudo zypper refresh && sudo zypper install killerbench";
        Wrapped(80, Install, Install);
    }

    private static void Languages()
    {
        // Chinese and Japanese have no spaces. A line never starts with the end of a sentence.
        Wrapped(40, "在所选范围中未找到有名称的 MSI 产品代码注册。您仍可输入确切的产品代码。", "在所选范围中未找到有名称的 MSI 产品代码", "注册。您仍可输入确切的产品代码。");
        Wrapped(24, "您仍可输入确切的产品代码。", "您仍可输入确切的产品代", "码。");
        Wrapped(40, "再次启动声音服务：systemctl --user restart pipewire", "再次启动声音服务：", "systemctl --user restart pipewire");
        foreach (string sentence in new[]
        {
            "선택한 범위에서 이름이 있는 MSI 제품 코드 등록을 찾지 못했습니다. 정확한 제품 코드를 직접 입력할 수 있습니다.",
            "لم يتم العثور على أي تسجيلات مسماة لرموز منتجات MSI في النطاق المحدد. لا يزال بإمكانك إدخال رمز منتج بالضبط.",
            "चयनित दायरे में कोई नामित MSI उत्पाद-कोड पंजीकरण नहीं मिला। आप फिर भी सटीक उत्पाद कोड दर्ज कर सकते हैं।",
            "Im ausgewählten Bereich wurden keine benannten MSI-Produktcoderegistrierungen gefunden. Sie können weiterhin einen genauen Produktcode eingeben."
        })
        {
            var lines = TerminalText.Wrap(sentence, 40);
            LinuxSample.Require(lines.Count > 1 && string.Join(' ', lines) == sentence && lines.All(line => line.Sum(letter => letter is >= '\uAC00' and <= '\uD7A3' ? 2 : 1) <= 40 || line.Any(letter => letter is >= '\u0900' and <= '\u097F')), "Only spaces are taken out, and the words keep their order: " + string.Join(" / ", lines));
        }
        // An accent of its own stands on the letter before it and takes no room.
        string accents = string.Concat(Enumerable.Repeat("e\u0301", 40));
        Wrapped(40, accents, accents);
    }

    // What a program reads stays as it was written, also when someone looks at it on a terminal.
    private static async Task PlainAsync()
    {
        RecordedLinux Quiet() => new RecordedLinux().File("/proc/asound/cards", " 0 [PCH ]: HDA-Intel\n").File("/dev/snd/controlC0", "").Answer("pactl --format=json list sinks", "", 1, "Connection failure: Connection refused");
        var (_, plain, _) = await LinuxCommandChecks.RunAsync(Quiet(), "check", "devices.sound");
        string narrow = await OnTerminalAsync("check", "devices.sound"), json = await OnTerminalAsync("check", "devices.sound", "--json");
        LinuxSample.Require(plain.Split('\n').Any(line => line.TrimEnd('\r').Length > 80), "Without a terminal the lines stay long: " + plain);
        LinuxSample.Require(narrow.Split('\n').All(line => line.TrimEnd('\r').Length <= 80) && narrow.Contains(Environment.NewLine + "              systemctl --user restart pipewire pipewire-pulse wireplumber.", StringComparison.Ordinal), "On a terminal they fit: " + narrow);
        LinuxSample.Require(json.Split('\n').Any(line => line.TrimEnd('\r').Length > 80) && System.Text.Json.JsonDocument.Parse(json) is not null, "JSON gets no breaks: " + json);

        async Task<string> OnTerminalAsync(params string[] arguments)
        {
            using StringWriter output = new(), error = new();
            var computer = Quiet();
            await LinuxCommands.RunAsync(arguments, computer, new RepairHands(computer, new HelperClient(computer), "/nowhere"), new TerminalWriter(output, () => 80), error, CancellationToken.None);
            return output.ToString();
        }
    }

    // A command is known by its first word, so a new one has to be on the list, or it would be broken in the middle.
    private static void EveryCommandIsKnown([CallerFilePath] string here = "")
    {
        string sources = Path.GetFullPath(Path.Combine(here, "..", "..", ".."));
        string[] files = [.. new[] { "Engine.Linux", "Cli.Linux" }.SelectMany(folder => Directory.EnumerateFiles(Path.Combine(sources, folder), "*.cs", SearchOption.AllDirectories)).Where(file => !file.Replace('\\', '/').Contains("/obj/", StringComparison.Ordinal))];
        string[] first = [.. files.SelectMany(File.ReadLines).Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal)).SelectMany(line => Leads().Matches(line)).Select(lead => lead.Groups[1].Value + lead.Groups[2].Value).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        LinuxSample.Require(first.Length > 12, "The commands in the texts are found: " + string.Join(", ", first));
        string[] cut = [.. first.Where(program => TerminalText.Wrap("See it with: " + program + " one two three", 20) is not ["See it with:", _])];
        LinuxSample.Require(cut.Length == 0, "These are not known as commands: " + string.Join(", ", cut));
    }

    // In a phrase, a command is always an Exact: $"See it with: {Exact("dnf check")}".
    [GeneratedRegex(@"(?:with|See|doing it|restart|run|type|system|off|removing these): ([a-z][a-z0-9-]*) [^""]|: \{Exact\(""([a-z][a-z0-9-]*) ")]
    private static partial Regex Leads();

    private static void Wrapped(int width, string line, params string[] wanted)
    {
        var lines = TerminalText.Wrap(line, width);
        LinuxSample.Require(lines.SequenceEqual(wanted), "At " + width + " columns:\n" + string.Join('\n', lines) + "\nwanted:\n" + string.Join('\n', wanted));
    }
}
