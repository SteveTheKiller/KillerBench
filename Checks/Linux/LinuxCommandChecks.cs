using System.IO;
using System.Text.Json;
using KillerBench.Cli.Linux;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Linux;

/// <summary>The Linux command line on a recorded computer: what it prints, what it saves and how it ends.</summary>
internal static class LinuxCommandChecks
{
    private const string Failed = "systemctl list-units --failed --output=json --no-pager", OwnFailed = "systemctl --user list-units --failed --output=json --no-pager";

    internal static async Task RunAsync(string scratch)
    {
        static RecordedLinux Sick() => new RecordedLinux().File("/etc/os-release", "NAME=\"Debian GNU/Linux\"\nPRETTY_NAME=\"Debian GNU/Linux 13 (trixie)\"\n")
            .Answer(Failed, """[{"unit":"cups.service","load":"loaded","active":"failed","sub":"failed","description":"CUPS Scheduler"}]""").Answer(OwnFailed, "[]");

        var (code, text, error) = await RunAsync(Sick(), "check", "services.failed");
        LinuxSample.Require(code == 3 && text.Contains("Problem", StringComparison.Ordinal) && text.Contains("cups.service", StringComparison.Ordinal) && text.Contains("Next: ", StringComparison.Ordinal) && error.Length == 0, "A problem is shown with its next step and ends with 3: " + code + "\n" + text + error);
        (code, text, _) = await RunAsync(new RecordedLinux().Answer(Failed, "[]").Answer(OwnFailed, "[]"), "check", "services.failed");
        LinuxSample.Require(code == 0 && text.Contains("Healthy", StringComparison.Ordinal), "A healthy check ends with 0: " + code + "\n" + text);
        (code, text, _) = await RunAsync(new RecordedLinux(), "check", "services.failed");
        LinuxSample.Require(code == 3 && text.Contains("Incomplete", StringComparison.Ordinal) && !text.Contains("Healthy", StringComparison.Ordinal), "An unanswered check is never healthy: " + code + "\n" + text);

        (code, text, error) = await RunAsync(Sick(), "check", "services.failed", "--json");
        using var json = JsonDocument.Parse(text);
        var check = json.RootElement.GetProperty("Checks")[0];
        LinuxSample.Require(code == 3 && json.RootElement.GetProperty("System").GetString() == "Debian GNU/Linux 13 (trixie)" && check.GetProperty("Id").GetString() == "services.failed" && check.GetProperty("Status").GetString() == "Problem" &&
            check.GetProperty("Items")[0].GetProperty("Value").GetString() == "cups.service", "The same as JSON: " + text);
        // The Windows command line leaves raw evidence out unless it is asked for everything. This one has none to leave out, and takes the same switch.
        foreach (string[] same in new string[][] { ["check", "services.failed", "--json"], ["scan", "--json"], ["symptom", "run", "clock.wrong", "--json"] })
        {
            var (brief, whole) = (await RunAsync(new RecordedLinux(), same), await RunAsync(new RecordedLinux(), [.. same, "--full"]));
            LinuxSample.Require(brief.Code == whole.Code && whole.Error.Length == 0 && brief.Text.Length is > 100 and < 64_000 && Math.Abs(brief.Text.Length - whole.Text.Length) < 100, "'" + string.Join(' ', same) + "' is short and the same with --full: " + brief.Text.Length + ", " + whole.Text.Length + " " + whole.Error);
        }

        (code, text, _) = await RunAsync(new RecordedLinux(), "checks");
        LinuxSample.Require(code == 0 && text.Contains("services.failed", StringComparison.Ordinal), "The checks are listed.");

        (code, text, _) = await RunAsync(new RecordedLinux(), "symptom", "list");
        LinuxSample.Require(code == 0 && text.Contains("sound.none", StringComparison.Ordinal), "The problems are listed.");
        (code, text, _) = await RunAsync(new RecordedLinux(), "symptom", "search", "no", "sound");
        LinuxSample.Require(code == 0 && text.StartsWith("sound.none", StringComparison.Ordinal), "A problem is found by its words: " + text);
        (code, text, _) = await RunAsync(new RecordedLinux(), "symptom", "search", "quantum");
        LinuxSample.Require(code == 3 && text.Contains("symptom list", StringComparison.Ordinal), "No match says where the list is: " + text);
        (code, text, _) = await RunAsync(new RecordedLinux(), "symptom", "run", "clock.wrong");
        LinuxSample.Require(code == 3 && text.StartsWith("The time is wrong", StringComparison.Ordinal) && text.Contains("Incomplete", StringComparison.Ordinal), "A problem runs its checks: " + code + "\n" + text);
        (code, text, _) = await RunAsync(new RecordedLinux(), "symptom", "run", "clock.wrong", "--json");
        using var goal = JsonDocument.Parse(text);
        LinuxSample.Require(code == 3 && goal.RootElement.GetProperty("Outcome").GetString() == "Unresolved" && goal.RootElement.GetProperty("Steps").GetArrayLength() == 3, "The same as JSON: " + text);
        await ReportAsync(scratch);

        foreach (string[] wrong in new string[][] { [], ["check"], ["check", "no.such"], ["scan", "--area"], ["scan", "--area", "nowhere"], ["repair"], ["symptom"], ["symptom", "search"], ["symptom", "run", "no.such"], ["report"], ["report", "result.doc"] })
        {
            (code, text, error) = await RunAsync(new RecordedLinux(), wrong);
            LinuxSample.Require(code == 2 && text.Length == 0 && error.Length > 0, "'" + string.Join(' ', wrong) + "' is refused with 2: " + code);
        }
        Console.WriteLine("PASS: the Linux command line shows, saves and ends as it should; recorded computer only.");
    }

    private static async Task ReportAsync(string scratch)
    {
        // Names and log lines come from outside, so they can hold anything.
        var hostile = new RecordedLinux().Answer(Failed, """[{"unit":"a.service","description":"<script>alert('x')</script> & more"}]""").Answer(OwnFailed, "[]");
        string page = Path.Combine(scratch, "linux-report.html"), plain = Path.Combine(scratch, "linux-report.txt");
        File.Delete(page);
        File.Delete(plain);
        var (code, text, error) = await RunAsync(new RecordedLinux(), "report", page);
        string html = await File.ReadAllTextAsync(page);
        LinuxSample.Require(code == 3 && text.Contains(page, StringComparison.Ordinal) && html.StartsWith("<!DOCTYPE html>", StringComparison.Ordinal) && html.Contains("Disk space", StringComparison.Ordinal), "The report is saved, and the code is that of the scan: " + code + " " + text + error);
        string[] outside = ["<script", "http://", "https://", "<link", "@import"];
        LinuxSample.Require(!outside.Any(word => html.Contains(word, StringComparison.OrdinalIgnoreCase)), "The page needs nothing from outside.");
        (code, _, error) = await RunAsync(new RecordedLinux(), "report", page);
        LinuxSample.Require(code == 2 && error.Contains("already", StringComparison.Ordinal) && await File.ReadAllTextAsync(page) == html, "A file that is there is never replaced: " + error);
        (code, _, _) = await RunAsync(new RecordedLinux(), "report", plain);
        LinuxSample.Require(code == 3 && (await File.ReadAllTextAsync(plain)).Contains("Incomplete", StringComparison.Ordinal), "The same as text.");
        (code, _, error) = await RunAsync(new RecordedLinux(), "report", Path.Combine(scratch, "no such folder", "a.html"));
        LinuxSample.Require(code == 2 && error.Length > 0, "A folder that isn't there is said, not thrown: " + code);
        string written = ScanHtml.Write(await LinuxScan.RunAsync([LinuxChecks.Find("services.failed")!], hostile), "2.0.0");
        LinuxSample.Require(written.Contains("&lt;script&gt;", StringComparison.Ordinal) && !written.Contains("<script", StringComparison.Ordinal), "What a service calls itself stays text.");
        File.Delete(page);
        File.Delete(plain);
    }

    internal static async Task<(int Code, string Text, string Error)> RunAsync(RecordedLinux computer, params string[] arguments)
    {
        using StringWriter output = new(), error = new();
        int code = await LinuxCommands.RunAsync(arguments, computer, new RepairHands(computer, new NoHelper(), "/nowhere"), output, error, CancellationToken.None);
        return (code, output.ToString(), error.ToString());
    }

    private sealed class NoHelper : IHelper
    {
        public Task<HelperAnswer> AskAsync(HelperRequest request, IProgress<HelperReply>? progress, CancellationToken token) => throw new Exception("None of these commands may ask for root.");
    }
}
