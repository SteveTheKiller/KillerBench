using System.IO;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Knowledge;
using KillerBench.Engine.Linux;

namespace KillerBench.Cli.Linux;

/// <summary>The commands. Exit codes are those of the Windows command line: 0 healthy, 2 not understood, 3 a problem or an incomplete answer, 130 canceled.</summary>
internal static class LinuxCommands
{
    private const string Usage = """
        KillerBench checks this computer. It changes nothing without --execute.

          killerbench-cli scan [--area NAME]... [--json]   every check, or only those of an area
          killerbench-cli check ID... [--json]             single checks by name
          killerbench-cli checks                           the names of all checks and areas
          killerbench-cli symptom search WORDS             find your problem, for example: no sound
          killerbench-cli symptom run ID [--json]          look for its cause
          killerbench-cli symptom list                     all problems it knows
          killerbench-cli report FILE [--area NAME]...     a scan, saved as FILE.html or FILE.txt
          killerbench-cli repair list                      the repairs for this system
          killerbench-cli repair ID [--execute]            what a repair would do, or do it
          killerbench-cli repair ID --option NAME=VALUE    the same for the one you pick
          killerbench-cli review [RECORD]                  repairs that nothing has confirmed

        With --deeper, scan, check and report also ask for your password and look as root.
        JSON answers are always complete here. --full, which Windows needs for that, is accepted.
        To see who made a device by its number: killerbench-cli mac-vendor
        """;

    private const string MakerUsage = """
        These look up who made a device, on this computer and without the network. Add --json for a program.

          killerbench-cli mac-vendor [FILE] 00:11:22:33:44:55   a network adapter
          killerbench-cli pci-vendor [FILE] 8086:1533           a card, as lspci -nn shows it
          killerbench-cli usb-vendor [FILE] 046d:c52b           a USB device, as lsusb shows it
          killerbench-cli uefi-vendor [FILE] PNP|ACPI ID        a screen or a board
          killerbench-cli bluetooth-company [FILE] NUMBER       a Bluetooth device
          killerbench-cli knowledge-info                        the lists that come with it, and their licenses

        FILE is a data file of your own. It is asked instead of the list that comes with KillerBench.
        """;

    private static string Version => typeof(LinuxCommands).Assembly.GetName().Version?.ToString(3) ?? "unknown";

    public static async Task<int> RunAsync(string[] arguments, ILinuxSystem system, RepairHands hands, TextWriter output, TextWriter error, CancellationToken token)
    {
        // Scripts and agents ask both command lines for a whole answer with --full. Here every answer is whole already.
        int full = Array.IndexOf(arguments, "--full");
        if (full > 0) arguments = [.. arguments[..full], .. arguments[(full + 1)..]];
        var repairs = new RepairCommands(system, hands, output, error, token);
        try
        {
            return arguments switch
            {
                ["help" or "--help" or "-h"] => Print(output, Usage),
                ["version" or "--version"] => Print(output, Version),
                ["checks"] => List(output),
                ["scan", .. var rest] => await ScanAsync(rest).ConfigureAwait(false),
                ["check", .. var rest] => await CheckAsync(rest).ConfigureAwait(false),
                ["symptom", "list"] => Symptoms(output),
                ["symptom", "search", _, ..] => Search(output, string.Join(' ', arguments[2..])),
                ["symptom", "run", var id] => await SymptomAsync(id, json: false).ConfigureAwait(false),
                ["symptom", "run", var id, "--json"] => await SymptomAsync(id, json: true).ConfigureAwait(false),
                ["report", var file, .. var rest] => await ReportAsync(file, rest).ConfigureAwait(false),
                ["repair", "list"] => repairs.List(),
                ["repair", var id, .. var rest] => await repairs.RepairAsync(id, rest).ConfigureAwait(false),
                ["review", .. var rest] => await repairs.ReviewAsync(rest).ConfigureAwait(false),
                ["mac-vendor" or "pci-vendor" or "usb-vendor" or "uefi-vendor" or "bluetooth-company", ..] => await MakerAsync().ConfigureAwait(false),
                ["knowledge-info"] => Print(output, HardwareLists.Describe(token)),
                _ =>throw new UsageException(Usage)
            };
        }
        catch (UsageException wrong) { error.WriteLine(wrong.Message); return 2; }
        catch (OperationCanceledException) { error.WriteLine("Canceled. Nothing was changed."); return 130; }

        async Task<int> MakerAsync()
        {
            try
            {
                var (code, text) = await MakerCommands.RunAsync(arguments, token).ConfigureAwait(false) ?? throw new UsageException(MakerUsage);
                if (arguments[^1] == "--json") Json(text); else output.WriteLine(text);
                return code;
            }
            catch (Exception failed) when (MakerCommands.Explain(failed) is { } why) { error.WriteLine("This couldn't be looked up: " + why); return 1; }
        }

        Task<int> ScanAsync(string[] rest)
        {
            var (checks, json, deeper) = Chosen(rest);
            return ShowAsync(checks, json, deeper);
        }

        Task<int> CheckAsync(string[] rest)
        {
            var names = rest.Where(name => name is not ("--json" or "--deeper")).ToArray();
            if (names.Length == 0) throw new UsageException(Usage);
            return ShowAsync([.. names.Distinct(StringComparer.Ordinal).Select(name => LinuxChecks.Find(name) ?? throw new UsageException("There is no check named '" + name + "'. See: killerbench-cli checks"))], rest.Contains("--json"), rest.Contains("--deeper"));
        }

        async Task<ScanResult> LookAsync(IReadOnlyList<LinuxCheck> checks, bool deeper)
        {
            var result = await LinuxScan.RunAsync(checks, system, token: token).ConfigureAwait(false);
            return deeper ? await repairs.DeeperAsync(result).ConfigureAwait(false) : result;
        }

        async Task<int> ShowAsync(IReadOnlyList<LinuxCheck> checks, bool json, bool deeper)
        {
            var result = await LookAsync(checks, deeper).ConfigureAwait(false);
            if (json) Json(LinuxJson.Write(result));
            else { output.WriteLine(ScanText.Write(result)); repairs.Offer(result); }
            return Code(result);
        }

        // A program reads it, also when someone looks at it on a terminal.
        void Json(string text) => (output is TerminalWriter terminal ? terminal.Plain : output).WriteLine(text);

        async Task<int> SymptomAsync(string id, bool json)
        {
            if (LinuxSymptoms.Catalog.FindSymptom(id) is null) throw new UsageException("There is no problem named '" + id + "'. See: killerbench-cli symptom list");
            var result = await LinuxSymptoms.RunAsync(id, system, token: token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (json) Json(LinuxJson.Write(result.Report));
            else { output.WriteLine(LinuxSymptoms.Text(result)); repairs.Offer(result.Scan); }
            return result.Report.GetExitCode();
        }

        async Task<int> ReportAsync(string file, string[] rest)
        {
            var (checks, json, deeper) = Chosen(rest);
            bool page = Path.GetExtension(file).Equals(".html", StringComparison.OrdinalIgnoreCase);
            if (json || !page && !Path.GetExtension(file).Equals(".txt", StringComparison.OrdinalIgnoreCase)) throw new UsageException("The name of the file has to end with .html or .txt.");
            // The scan takes a while, so the common mistake is said before it.
            if (File.Exists(file)) throw new UsageException(file + " is already there. Choose another name.");
            var result = await LookAsync(checks, deeper).ConfigureAwait(false);
            try
            {
                // This refuses a file that has appeared in the meantime, and a link that someone put there.
                await using var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write);
                await using var text = new StreamWriter(stream);
                await text.WriteAsync(page ? ScanHtml.Write(result, Version) : ScanText.Write(result) + Environment.NewLine).ConfigureAwait(false);
            }
            catch (Exception failed) when (failed is IOException or UnauthorizedAccessException) { throw new UsageException("The report couldn't be saved: " + failed.Message); }
            output.WriteLine("Saved: " + file);
            output.WriteLine(ScanText.Summary(result));
            return Code(result);
        }
    }

    private static int Code(ScanResult result) => result.Count(CheckStatus.Problem) + result.Count(CheckStatus.Incomplete) > 0 ? 3 : 0;

    private static (IReadOnlyList<LinuxCheck> Checks, bool Json, bool Deeper) Chosen(string[] rest)
    {
        bool json = false, deeper = false;
        var areas = new List<string>();
        for (int i = 0; i < rest.Length; i++)
        {
            if (rest[i] == "--json") json = true;
            else if (rest[i] == "--deeper") deeper = true;
            else if (rest[i] == "--area" && i + 1 < rest.Length) areas.Add(FindArea(rest[++i]));
            else throw new UsageException(Usage);
        }
        return ([.. LinuxChecks.All.Where(check => !check.Slow && (areas.Count == 0 || areas.Contains(check.Area)))], json, deeper);
    }

    private static string FindArea(string name) => LinuxChecks.Areas.FirstOrDefault(area => area.StartsWith(name, StringComparison.OrdinalIgnoreCase)) ??
        throw new UsageException("There is no area named '" + name + "'. The areas are: " + string.Join(", ", LinuxChecks.Areas));

    private static int List(TextWriter output)
    {
        foreach (var area in LinuxChecks.All.GroupBy(check => check.Area))
        {
            output.WriteLine(area.Key);
            foreach (var check in area)
                output.WriteLine("  " + check.Id.PadRight(28) + check.Title + check.Access switch
                {
                    CheckAccess.LogGroup => " (needs an account in the log group)",
                    CheckAccess.Password => " (the full answer needs root)",
                    _ => ""
                } + (check.Slow ? " (takes minutes, not part of a scan)" : ""));
        }
        return 0;
    }

    private static int Symptoms(TextWriter output)
    {
        foreach (var area in LinuxSymptoms.Catalog.Symptoms.GroupBy(symptom => symptom.Area))
        {
            output.WriteLine(area.Key);
            foreach (var symptom in area) output.WriteLine("  " + symptom.Id.PadRight(28) + symptom.Title);
        }
        return 0;
    }

    private static int Search(TextWriter output, string words)
    {
        var found = LinuxSymptoms.Catalog.Search(words);
        if (found.Count == 0) { output.WriteLine("Nothing fits these words. See: killerbench-cli symptom list"); return 3; }
        foreach (var symptom in found) output.WriteLine(symptom.Id.PadRight(28) + symptom.Title);
        return 0;
    }

    private static int Print(TextWriter output, string text) { output.WriteLine(text); return 0; }
}

/// <summary>A command that isn't understood. Nothing has been done then.</summary>
internal sealed class UsageException(string message) : Exception(message);
