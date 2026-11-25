using System.IO;
using KillerBench.Engine;
using KillerBench.Engine.Infrastructure;
using KillerBench.Engine.Updates;

/// <summary>
/// Microsoft.WinGet.Client loads only from the all-users PowerShell 7 module folder, only when Microsoft signed it,
/// and only by full path. A module planted in the user's module path must never run, even with a higher version.
/// </summary>
internal static class WinGetClientModuleChecks
{
    internal static async Task RunAsync(string scratch)
    {
        // The attack needs PowerShell 7; without it the app's own pwsh path reports a missing tool instead.
        if (!File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "PowerShell", "7", "pwsh.exe")))
        {
            Console.WriteLine("SKIP: Microsoft.WinGet.Client module checks need PowerShell 7, which is not installed.");
            return;
        }
        string planted = Path.Combine(scratch, "planted-modules-" + Guid.NewGuid().ToString("N"));
        string marker = Path.Combine(scratch, "planted-ran-" + Guid.NewGuid().ToString("N") + ".txt");
        Plant(Path.Combine(planted, "Microsoft.WinGet.Client", "99.0.0"), marker);
        string? original = Environment.GetEnvironmentVariable("PSModulePath");
        Environment.SetEnvironmentVariable("PSModulePath", planted + Path.PathSeparator + original);
        try
        {
            var step = ThirdPartyUpdateDiscovery.QueryStep();
            await Pwsh(step.Arguments).ConfigureAwait(false);
            if (File.Exists(marker)) throw new Exception("Update discovery imported a Microsoft.WinGet.Client module from the user's module path.");
            await new WindowsThirdPartyUpdateExecutionHost().ReadInstalledVersionAsync("Fixture.Package", "winget", CancellationToken.None).ConfigureAwait(false);
            if (File.Exists(marker)) throw new Exception("Update verification imported a Microsoft.WinGet.Client module from the user's module path.");
        }
        finally { Environment.SetEnvironmentVariable("PSModulePath", original); }

        // An unsigned copy in the all-users layout is refused, so nothing loads it.
        string allUsers = Path.Combine(scratch, "allusers-" + Guid.NewGuid().ToString("N"), "Microsoft.WinGet.Client");
        Plant(Path.Combine(allUsers, "1.0.0"), marker);
        var (exit, output) = await Pwsh(["-NoLogo", "-NoProfile", "-NonInteractive", "-Command",
            WinGetClientModule.Locate(allUsers) + "if($wingetModule){'FOUND'}else{'NONE'}"]).ConfigureAwait(false);
        if (exit != 0 || output.Trim() != "NONE" || File.Exists(marker))
            throw new Exception("An unsigned all-users Microsoft.WinGet.Client was accepted: " + output);
        Console.WriteLine("PASS: Microsoft.WinGet.Client loads only from a Microsoft-signed all-users folder by full path.");
    }

    private static async Task<(int Exit, string Output)> Pwsh(string[] arguments)
    {
        var start = new System.Diagnostics.ProcessStartInfo("pwsh.exe")
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (string argument in arguments) start.ArgumentList.Add(argument);
        using var process = System.Diagnostics.Process.Start(start) ?? throw new Exception("pwsh.exe did not start.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        await process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
        return (process.ExitCode, await output.ConfigureAwait(false) + await error.ConfigureAwait(false));
    }

    private static void Plant(string folder, string marker)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "Microsoft.WinGet.Client.psd1"),
            "@{ ModuleVersion = '" + Path.GetFileName(folder) + "'; RootModule = 'Microsoft.WinGet.Client.psm1'; FunctionsToExport = '*' }");
        File.WriteAllText(Path.Combine(folder, "Microsoft.WinGet.Client.psm1"),
            "[IO.File]::WriteAllText('" + marker.Replace("'", "''") + "','ran'); function Get-WinGetPackage { }");
    }
}
