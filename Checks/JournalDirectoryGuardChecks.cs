using System.Diagnostics;
using System.IO;
using KillerBench.Engine.Infrastructure;
using KillerBench.Engine.Windows;
using KillerBench.Engine.Windows.Primitives;

/// <summary>Journal writes pin their folder so a junction under the anchor cannot redirect an elevated write.</summary>
internal static class JournalDirectoryGuardChecks
{
    internal static void Run(string scratch)
    {
        WindowsEngine.Register();
        if (!PlatformProviders.IsAvailable<IJournalDirectoryGuard>())
            throw new Exception("The Windows engine did not register a journal directory guard.");

        string anchor = Path.Combine(scratch, "journal-anchor-" + Guid.NewGuid().ToString("N"));
        string real = Path.Combine(anchor, "Repairs");
        string elsewhere = Path.Combine(scratch, "journal-elsewhere-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(real);
        Directory.CreateDirectory(elsewhere);
        var guard = new WindowsJournalDirectoryGuard(anchor);

        using (var pinned = guard.Pin(real))
        {
            if (pinned is null) throw new Exception("A folder beneath the journal anchor was not pinned.");
            bool renamed = false;
            try { Directory.Move(real, real + "-moved"); renamed = true; }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            if (renamed) throw new Exception("A pinned journal folder could be renamed and replaced while held.");
        }
        if (guard.Pin(elsewhere) is not null) throw new Exception("A folder outside the journal anchor was pinned.");

        string link = Path.Combine(anchor, "Redirected");
        Junction(link, elsewhere);
        try
        {
            bool refused = false;
            try { guard.Pin(link)?.Dispose(); }
            catch (IOException) { refused = true; }
            if (!refused) throw new Exception("A junction beneath the journal anchor was accepted.");

            bool missing = false;
            try { guard.Pin(Path.Combine(anchor, "Absent"))?.Dispose(); }
            catch (DirectoryNotFoundException) { missing = true; }
            if (!missing) throw new Exception("A missing journal folder was reported as pinned.");

            PlatformProviders.Register<IJournalDirectoryGuard>(() => guard);
            JournalPersistence.WriteAsync(Path.Combine(real, "ok.json"), "{}").GetAwaiter().GetResult();
            if (!File.Exists(Path.Combine(real, "ok.json"))) throw new Exception("A pinned journal write did not land.");
            refused = false;
            try { JournalPersistence.WriteAsync(Path.Combine(link, "journal.json"), "{}").GetAwaiter().GetResult(); }
            catch (IOException) { refused = true; }
            if (!refused || Directory.EnumerateFileSystemEntries(elsewhere).Any())
                throw new Exception("A journal write followed a junction beneath its anchor.");
        }
        finally
        {
            WindowsEngine.Register();
            Directory.Delete(link);
        }
        Console.WriteLine("PASS: journal writes pin their folder and refuse junctions beneath the anchor.");
    }

    private static void Junction(string link, string target)
    {
        var start = new ProcessStartInfo("cmd.exe") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (string argument in new[] { "/d", "/c", "mklink", "/J", link, target }) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new Exception("Junction fixture did not start.");
        var error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(15_000)) { process.Kill(true); throw new Exception("Junction fixture timed out."); }
        if (process.ExitCode != 0) throw new Exception("Junction fixture failed: " + error.GetAwaiter().GetResult());
    }
}
