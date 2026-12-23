using System.IO;
using System.Text.Json;
using KillerBench.Cli.Linux;

/// <summary>The Linux command line on a recorded computer: what it prints, what it saves and how it ends.</summary>
internal static class LinuxCommandChecks
{
    private const string Failed = "systemctl list-units --failed --output=json --no-pager", OwnFailed = "systemctl --user list-units --failed --output=json --no-pager";

    internal static async Task RunAsync()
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

        (code, text, _) = await RunAsync(new RecordedLinux(), "checks");
        LinuxSample.Require(code == 0 && text.Contains("services.failed", StringComparison.Ordinal), "The checks are listed.");
        foreach (string[] wrong in new string[][] { [], ["check"], ["check", "no.such"], ["scan", "--area"], ["scan", "--area", "nowhere"], ["repair"] })
        {
            (code, text, error) = await RunAsync(new RecordedLinux(), wrong);
            LinuxSample.Require(code == 2 && text.Length == 0 && error.Length > 0, "'" + string.Join(' ', wrong) + "' is refused with 2: " + code);
        }
        Console.WriteLine("PASS: the Linux command line shows, saves and ends as it should; recorded computer only.");
    }

    internal static async Task<(int Code, string Text, string Error)> RunAsync(RecordedLinux computer, params string[] arguments)
    {
        using StringWriter output = new(), error = new();
        int code = await LinuxCommands.RunAsync(arguments, computer, output, error, CancellationToken.None);
        return (code, output.ToString(), error.ToString());
    }
}
