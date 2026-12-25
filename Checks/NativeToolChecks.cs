using System.Diagnostics;
using System.IO;
using System.Text;
using KillerBench.Engine;
using KillerBench.Engine.Infrastructure;

internal static class NativeToolChecks
{
    internal static async Task RunAsync()
    {
        Task<ToolResult> Run(string script, CancellationToken token, IProgress<string>? progress = null) =>
            NativeTool.RunAsync(PrintRecovery.Tool, ["-NoLogo", "-NoProfile", "-NonInteractive", "-Command", script], progress: progress, token: token);

        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        bool started = false;
        var progress = new InlineProgress(text => { if (text.Contains("READY")) { started = true; stop.Cancel(); } });
        try
        {
            await Run("[Console]::Out.WriteLine('READY'); Start-Sleep -Seconds 30", stop.Token, progress).WaitAsync(TimeSpan.FromSeconds(15));
            throw new Exception("Native output wait ignored cancellation");
        }
        catch (OperationCanceledException) when (started) { }
        var output = await Run("[Console]::Out.Write(('x' * 300000)); [Console]::Error.Write('fixture error'); exit 7", CancellationToken.None)
            .WaitAsync(TimeSpan.FromSeconds(15));
        if (output.ExitCode != 7 || !output.Truncated || output.Output.Length != 250000 || output.Error != "fixture error")
            throw new Exception("Native output bounds or stderr/exit capture failed");
        var step = new RepairStep(PrintRecovery.Tool, ["-NoLogo", "-NoProfile", "-NonInteractive", "-Command", "Start-Sleep -Seconds 30"], true);
        var timed = await BoundedTool.RunAsync(step, TimeSpan.FromSeconds(1)).WaitAsync(TimeSpan.FromSeconds(10));
        if (!timed.TimedOut || timed.ExitCode == 0) throw new Exception("Native timeout must be explicit and unsuccessful");
        Console.WriteLine("PASS: native cancellation, timeout, output bounds, stderr and exit capture (harmless child processes only).");
        await NamesAsync();
    }

    /// <summary>A name comes back as Windows has it, in every alphabet. A hidden console has the code page of its country, 850 in Germany. A computer
    /// can be set to UTF-8 for everything, which hides it when a name gets lost, so the console here is given that code page first.</summary>
    internal static async Task NamesAsync()
    {
        const string names = "Müller, Беспроводная сеть, 以太网, إيثرنت";
        string say = "([Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('" + Convert.ToBase64String(Encoding.UTF8.GetBytes(names)) + "')))";
        string[] script = ["-NoLogo", "-NoProfile", "-NonInteractive", "-Command", "[Console]::Out.Write" + say + ";[Console]::Error.Write" + say];
        var (arguments, text) = NativeTool.Speech(@"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe", script, 850);
        var (output, error) = await InGermanConsoleAsync("powershell.exe " + string.Join(" ", arguments.Select(argument => argument.Contains(' ') ? "\"" + argument + "\"" : argument)), text);
        if (output != names || error != names) throw new Exception("PowerShell's names came back as " + output + " and in errors as " + error);

        // Windows' own tools write in the console's code page.
        (arguments, text) = NativeTool.Speech(@"C:\Windows\System32\sc.exe", ["query"], 850);
        (output, _) = await InGermanConsoleAsync("cmd.exe /d /c echo Müller", text);
        if (output.Trim() != "Müller" || arguments is not ["query"]) throw new Exception("A tool's name came back as " + output);

        // WinGet writes UTF-8 whatever the console has, and a computer that is set to UTF-8 has it everywhere.
        if (NativeTool.Speech(@"C:\Program Files\WindowsApps\winget.exe", ["list"], 850).Text.CodePage != 65001 || NativeTool.Speech(@"C:\Windows\System32\sc.exe", ["query"], 65001).Text.CodePage != 65001)
            throw new Exception("UTF-8 output is read in another code page");
        Console.WriteLine("PASS: names in every alphabet come back whole from PowerShell and from Windows' own tools, also where the console has an old code page.");
    }

    private static async Task<(string Output, string Error)> InGermanConsoleAsync(string command, Encoding text)
    {
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/d /s /c \"chcp 850>nul & " + command + "\"")
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = text, StandardErrorEncoding = text };
        using var process = Process.Start(start) ?? throw new Exception("cmd.exe did not start.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(30));
        return (await output, await error);
    }

    private sealed class InlineProgress(Action<string> report) : IProgress<string>
    {
        public void Report(string value) => report(value);
    }
}
