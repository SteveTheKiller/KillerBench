using System.IO;
using KillerBench.Engine.Infrastructure;

/// <summary>
/// An elevated KillerBench starts PowerShell in a built environment: modules only from PowerShell's own folder,
/// System32 as the working directory, and none of the user's variables. A normal run keeps its environment.
/// </summary>
internal static class ElevatedPowerShellChecks
{
    internal static async Task RunAsync(string scratch)
    {
        string planted = Path.Combine(scratch, "planted-psmodules-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(planted);
        string system = Environment.GetFolderPath(Environment.SpecialFolder.System);
        string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        string? originalPath = Environment.GetEnvironmentVariable("PSModulePath");
        Environment.SetEnvironmentVariable("PSModulePath", planted + Path.PathSeparator + originalPath);
        Environment.SetEnvironmentVariable("KILLERBENCH_USER_SENTINEL", "planted");
        Environment.SetEnvironmentVariable("DOTNET_STARTUP_HOOKS", null);
        const string Script = "'PSMP=' + $env:PSModulePath; 'SENTINEL=' + $env:KILLERBENCH_USER_SENTINEL; 'CWD=' + [IO.Directory]::GetCurrentDirectory()";
        string windowsPowerShell = Path.Combine(system, "WindowsPowerShell", "v1.0", "powershell.exe");
        try
        {
            using (NativeTool.AssumeElevatedForChecks())
            {
                var result = await NativeTool.RunExecutableAsync(windowsPowerShell, ["-NoLogo", "-NoProfile", "-NonInteractive", "-Command", Script]).ConfigureAwait(false);
                string output = result.Output;
                if (result.ExitCode != 0) throw new Exception("Elevated PowerShell fixture failed: " + result.Error);
                if (output.Contains(planted, StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Elevated Windows PowerShell inherited a planted module folder: " + output);
                if (output.Contains(Path.Combine(documents, "WindowsPowerShell"), StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Elevated Windows PowerShell searches the user's Documents module folder: " + output);
                if (!output.Contains("SENTINEL=\r\n", StringComparison.Ordinal) && !output.Contains("SENTINEL=\n", StringComparison.Ordinal))
                    throw new Exception("Elevated PowerShell inherited a user environment variable: " + output);
                if (!output.Contains("CWD=" + system, StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Elevated PowerShell did not start in System32: " + output);
            }
            // On an elevated run every PowerShell child is built clean, so only an unelevated run can show the normal path.
            if (!KillerBench.Engine.SystemHealth.WindowsState.IsAdministrator())
            {
                var normal = await NativeTool.RunExecutableAsync(windowsPowerShell, ["-NoLogo", "-NoProfile", "-NonInteractive", "-Command", Script]).ConfigureAwait(false);
                if (!normal.Output.Contains("SENTINEL=planted", StringComparison.Ordinal))
                    throw new Exception("A normal, unelevated PowerShell child lost the user's environment: " + normal.Output);
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable("PSModulePath", originalPath);
            Environment.SetEnvironmentVariable("KILLERBENCH_USER_SENTINEL", null);
        }
        Console.WriteLine("PASS: elevated PowerShell children start in a built environment with PowerShell's own modules.");
    }
}
