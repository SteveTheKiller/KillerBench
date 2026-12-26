using System.IO;
using System.IO.Compression;
using System.Text;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Linux;

/// <summary>Log files that somebody opens: what can be read, what is found in them, and what is never claimed.</summary>
internal static class LinuxSavedLogChecks
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);

    // Lines as the systems write them, each with trouble that KillerBench knows, and a few that only look like it.
    private const string Troubled = """
        Dec 20 09:00:01 host kernel: Out of memory: Killed process 4711 (firefox) total-vm:9000kB, anon-rss:1kB
        Dec 20 09:00:02 host systemd-oomd[700]: Killed /user.slice/user-1000.slice/user@1000.service/app.slice/app-gnome-org.gimp.GIMP-4711.scope due to memory pressure for /user.slice
        Dec 20 09:00:03 host kernel: I/O error, dev sdb, sector 1234 op 0x0:(READ) flags 0x80700
        Dec 20 09:00:04 host kernel: EXT4-fs error (device sda2): ext4_find_entry:1682: inode #2: comm ls: reading directory lblock 0
        Dec 20 09:00:05 host rsyslogd[1]: write error: No space left on device
        Dec 20 09:00:06 host systemd[1]: cups.service: Failed with result 'exit-code'.
        Dec 20 09:00:07 host systemd-coredump[99]: Process 88 (vlc) of user 1000 dumped core.
        Dec 20 09:00:08 host kernel: audit: type=1400 apparmor="DENIED" operation="open" profile="snap.x" name="/home/person/secret.txt" pid=1 comm="snap-x"
        Dec 20 09:00:09 host kernel: CPU0: Core temperature above threshold, cpu clock throttled
        Dec 20 09:00:10 host dpkg: error processing package mysql-server (--configure):
        Dec 20 09:00:11 host systemd[1]: Started cups.service - CUPS Scheduler.
        Dec 20 09:00:12 host backup: 0 errors, nothing failed
        """;

    internal static async Task RunAsync(string scratch)
    {
        string folder = Path.Combine(scratch, "kb-logs-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string path = Path.Combine(folder, "syslog");
            await File.WriteAllTextAsync(path, Troubled);
            var log = await SavedLog.ReadAsync(path, null);
            Same("12|False", log.Lines.Count + "|" + log.Cut, "lines and whether it was cut");
            var found = log.Look(Noon);
            Finds(found, "log.memory", CheckStatus.Problem, "firefox (line 1)", "org.gimp.GIMP (line 2)");
            Finds(found, "log.hardware", CheckStatus.Problem, "sdb (line 3)");
            Finds(found, "log.file-systems", CheckStatus.Problem, "sda2 (line 4)");
            Finds(found, "log.full", CheckStatus.Problem, "line 5");
            Finds(found, "log.services", CheckStatus.Problem, "cups.service (line 6)");
            Finds(found, "log.crashes", CheckStatus.Problem, "vlc (line 7)");
            Finds(found, "log.blocked", CheckStatus.Information, "snap-x (line 8)");
            Finds(found, "log.heat", CheckStatus.Problem, "line 9");
            Finds(found, "log.packages", CheckStatus.Problem, "mysql-server (line 10)");
            Same(9, found.Checks.Count, "kinds of trouble");
            Same("syslog", found.System, "whose log it is");
            // An old log proves nothing about today.
            True(found.Checks.All(check => check.Repairs.Count == 0), "a log never leads to a repair");

            // The same trouble many times is one entry, with the line where it began.
            await File.WriteAllTextAsync(path, "quiet\r\n" + string.Concat(Enumerable.Repeat("systemd[1]: cups.service: Failed with result 'exit-code'.\r\n", 50)));
            var often = (await SavedLog.ReadAsync(path, null)).Look(Noon).Checks.Single();
            Same("1|2", often.Items.Count + "|" + often.Items[0].Value, "how often it is listed and where it began");

            // Nothing known is not healthy.
            await File.WriteAllTextAsync(path, "all is quiet\n");
            var quiet = (await SavedLog.ReadAsync(path, null)).Look(Noon).Checks.Single();
            Same(CheckStatus.Information, quiet.Status, "a log without known trouble");
            True(quiet.Detail.Contains("doesn't prove", StringComparison.Ordinal), "it doesn't say that all is well: " + quiet.Detail);

            // What logrotate has packed.
            string packed = Path.Combine(folder, "syslog.2.gz");
            await using (var zip = new GZipStream(File.Create(packed), CompressionLevel.Fastest)) await zip.WriteAsync(Encoding.UTF8.GetBytes(Troubled));
            Same(9, (await SavedLog.ReadAsync(packed, null)).Look(Noon).Checks.Count, "kinds of trouble in a packed log");

            // Of a very long one the end counts, and the report says that something is missing. The first line of the rest is whole.
            await using (var writer = new StreamWriter(path))
            {
                await writer.WriteLineAsync("kernel: I/O error, dev sdz, sector 1");
                for (int line = 0; line < 100_000; line++) await writer.WriteLineAsync("filler line number " + line.ToString("D8") + " that says nothing at all");
                await writer.WriteLineAsync("systemd[1]: late.service: Failed with result 'timeout'.");
            }
            var end = await SavedLog.ReadAsync(path, null);
            Same(true, end.Cut, "a very long log is cut");
            True(end.Lines[0].StartsWith("filler line number ", StringComparison.Ordinal), "the first line that is left is whole: " + end.Lines[0]);
            Same("log.services Problem,log.cut Incomplete", string.Join(",", end.Look(Noon).Checks.Select(check => check.Id + " " + check.Status)), "what a cut log says");

            // A file of the system log is read by journalctl. A name with the signs of a pattern means only this file.
            string journal = Path.Combine(folder, "system[1].journal");
            await File.WriteAllBytesAsync(journal, [.. "LPKSHHRH"u8, 0, 0, 0, 0]);
            string asked = "journalctl --file=" + journal.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("[", "\\[", StringComparison.Ordinal).Replace("]", "\\]", StringComparison.Ordinal) + " --output=short-iso --lines=20000 --no-pager --quiet";
            Same(9, (await SavedLog.ReadAsync(journal, new RecordedLinux().Answer(asked, Troubled))).Look(Noon).Checks.Count, "kinds of trouble in a system log");
            await Refuses(journal, new RecordedLinux(), "journalctl isn't installed");
            await Refuses(journal, new RecordedLinux().Answer(asked, ""), "There is nothing in this file.");

            // What isn't a log says so, and nothing hangs on a pipe.
            await File.WriteAllBytesAsync(path, []);
            await Refuses(path, null, "There is nothing in this file.");
            await File.WriteAllBytesAsync(path, [0x89, (byte)'P', (byte)'N', (byte)'G', .. new byte[400]]);
            await Refuses(path, null, "This is something else.");
            await File.WriteAllBytesAsync(path, [0xFD, (byte)'7', (byte)'z', (byte)'X', (byte)'Z', 0, 0, 4, 1]);
            await Refuses(path, null, "Unpack it first.");
            await File.WriteAllTextAsync(path, "text");
            await Refuses(path, new RecordedLinux().Fact(Path.GetFullPath(path), new(0, 0, Noon) { Mode = 0x1000 | 0x1B6 }), "This is something else.");
            // Zeros that a power cut left in a log don't make it something else.
            await File.WriteAllBytesAsync(path, [.. Encoding.UTF8.GetBytes(Troubled), .. new byte[64], (byte)'\n']);
            Same(9, (await SavedLog.ReadAsync(path, null)).Look(Noon).Checks.Count, "kinds of trouble in a log with zeros");
        }
        finally { Directory.Delete(folder, true); }
        Console.WriteLine("PASS: Linux saved logs: text, packed and system logs are read, known trouble is named with its line, and nothing is called healthy or repairable.");
    }

    private static async Task Refuses(string path, ILinuxSystem? system, string why)
    {
        try { await SavedLog.ReadAsync(path, system); }
        catch (IncompleteException error) { True(error.Message.Contains(why, StringComparison.Ordinal), "wanted '" + why + "' and got: " + error.Message); return; }
        throw new Exception("It was read, and it should have said: " + why);
    }

    private static void Finds(ScanResult result, string id, CheckStatus status, params string[] says) =>
        LinuxSample.Is(result.Checks.SingleOrDefault(check => check.Id == id) ?? throw new Exception(id + " wasn't found. Found: " + string.Join(", ", result.Checks.Select(check => check.Id))), status, says);

    private static void True(bool condition, string what) => LinuxSample.Require(condition, what);
    private static void Same<T>(T wanted, T found, string what) => True(Equals(wanted, found), $"{what}: wanted {wanted}, found {found}");
}
