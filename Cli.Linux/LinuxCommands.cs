using System.IO;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Linux;

namespace KillerBench.Cli.Linux;

/// <summary>The commands. Exit codes are those of the Windows command line: 0 healthy, 2 not understood, 3 a problem or an incomplete answer, 130 canceled.</summary>
internal static class LinuxCommands
{
    private const string Usage = """
        KillerBench checks this computer and changes nothing.

          killerbench-cli scan [--area NAME]... [--json]   every check, or only those of an area
          killerbench-cli check ID... [--json]             single checks by name
          killerbench-cli checks                           the names of all checks and areas
        """;

    public static async Task<int> RunAsync(string[] arguments, ILinuxSystem system, TextWriter output, TextWriter error, CancellationToken token)
    {
        try
        {
            return arguments switch
            {
                ["help" or "--help" or "-h"] => Print(output, Usage),
                ["version" or "--version"] => Print(output, typeof(LinuxCommands).Assembly.GetName().Version?.ToString(3) ?? "unknown"),
                ["checks"] => List(output),
                ["scan", .. var rest] => await ScanAsync(rest).ConfigureAwait(false),
                ["check", .. var rest] => await CheckAsync(rest).ConfigureAwait(false),
                _ => throw new UsageException(Usage)
            };
        }
        catch (UsageException wrong) { error.WriteLine(wrong.Message); return 2; }
        catch (OperationCanceledException) { error.WriteLine("Canceled. Nothing was changed."); return 130; }

        Task<int> ScanAsync(string[] rest)
        {
            bool json = false;
            var areas = new List<string>();
            for (int i = 0; i < rest.Length; i++)
            {
                if (rest[i] == "--json") json = true;
                else if (rest[i] == "--area" && i + 1 < rest.Length) areas.Add(FindArea(rest[++i]));
                else throw new UsageException(Usage);
            }
            return ShowAsync([.. LinuxChecks.All.Where(check => !check.Slow && (areas.Count == 0 || areas.Contains(check.Area)))], json);
        }

        Task<int> CheckAsync(string[] rest)
        {
            var names = rest.Where(name => name != "--json").ToArray();
            if (names.Length == 0) throw new UsageException(Usage);
            return ShowAsync([.. names.Distinct(StringComparer.Ordinal).Select(name => LinuxChecks.Find(name) ?? throw new UsageException("There is no check named '" + name + "'. See: killerbench-cli checks"))], names.Length < rest.Length);
        }

        async Task<int> ShowAsync(IReadOnlyList<LinuxCheck> checks, bool json)
        {
            var result = await LinuxScan.RunAsync(checks, system, token: token).ConfigureAwait(false);
            output.WriteLine(json ? LinuxJson.Write(result) : ScanText.Write(result));
            return result.Checks.Any(check => check.Status is CheckStatus.Problem or CheckStatus.Incomplete) ? 3 : 0;
        }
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

    private static int Print(TextWriter output, string text) { output.WriteLine(text); return 0; }

    private sealed class UsageException(string message) : Exception(message);
}
