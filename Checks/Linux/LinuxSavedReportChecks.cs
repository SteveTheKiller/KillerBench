using System.IO;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Primitives;
using KillerBench.Engine.Core.Texts;
using KillerBench.Engine.Linux;

/// <summary>Finished runs on the disk: what comes back after a restart, what doesn't, and how many stay.</summary>
internal static class LinuxSavedReportChecks
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);

    internal static void Run(string scratch)
    {
        string folder = Path.Combine(scratch, "kb-kept-" + Guid.NewGuid().ToString("N"));
        try
        {
            var kept = new SavedReports(folder);
            Same(0, kept.Read().Count, "reports before the first one");

            string full = (Phrase)$"{4711} files are too many.";
            var disk = new CheckResult("storage.space", "Storage", "Disk space", CheckStatus.Problem, full)
            {
                Items = [new("/", "/") { Detail = "almost full" }], Disks = [new("/", 485, 500) { IsFull = true }], Next = "Delete something.", Repairs = ["storage.leftovers"]
            };
            var unread = new CheckResult("storage.health", "Storage", "Drive health", CheckStatus.Incomplete, "Nobody could read it.");
            kept.Save(new("area Storage", "Storage", new("Debian GNU/Linux 13 (trixie)", Noon, TimeSpan.FromSeconds(3), [disk, unread])) { Plan = ["storage.space", "storage.health"], Stopped = true });
            var back = kept.Read().Single();
            Same("area Storage|Storage|Debian GNU/Linux 13 (trixie)|True", $"{back.Key}|{back.Title}|{back.Scan.System}|{back.Stopped}", "what the report is about");
            Same(Noon, back.Scan.StartedUtc, "when it ran");
            Same("Problem,Incomplete", string.Join(",", back.Scan.Checks.Select(check => check.Status)), "how its checks stood");
            Same("4711 files are too many.|Delete something.|storage.leftovers|almost full|True", $"{back.Scan.Checks[0].Detail}|{back.Scan.Checks[0].Next}|{back.Scan.Checks[0].Repairs[0]}|{back.Scan.Checks[0].Items[0].Detail}|{back.Scan.Checks[0].Disks?[0].IsFull}", "what a check found");
            Same("storage.space,storage.health", string.Join(",", back.Plan), "the checks it was to run");

            // After a restart nothing is remembered. A number that this program never said stands in for that.
            string file = Directory.GetFiles(folder).Single();
            File.WriteAllText(file, File.ReadAllText(file).Replace("4711", "4712", StringComparison.Ordinal));
            string other = kept.Read().Single().Scan.Checks[0].Detail;
            Same("4712 files are too many.", other, "the changed sentence");
            Same("{0} files are too many.", Phrase.From(other).Pattern, "what another language needs to say it");

            // What can't be trusted is left out, and it stays where it is.
            string good = File.ReadAllText(file);
            foreach (var (what, text) in new[] { ("a cut-off file", good[..^20]), ("a later version", good.Replace("\"Format\":1", "\"Format\":2", StringComparison.Ordinal)), ("no checks", good.Replace("\"Checks\":[", "\"Checks\":null,\"Old\":[", StringComparison.Ordinal)),
                ("a state that doesn't exist", good.Replace("\"Status\":\"Problem\"", "\"Status\":99", StringComparison.Ordinal)), ("nothing", "null") })
            {
                if (text == good) throw new Exception("The file for \"" + what + "\" wasn't changed.");
                File.WriteAllText(file, text);
                Same(0, kept.Read().Count, what);
                Same(true, File.Exists(file), what + " stays");
            }

            // The newest come first and the oldest make room. Files of somebody else stay.
            string foreign = Path.Combine(folder, "notes.json");
            File.WriteAllText(foreign, "mine");
            for (int minute = 1; minute <= SavedReports.Most + 2; minute++)
                kept.Save(new("full", "Full system scan", new("Debian", Noon.AddMinutes(minute), TimeSpan.Zero, [unread])));
            var all = kept.Read();
            Same(SavedReports.Most, all.Count, "reports that stay");
            Same(Noon.AddMinutes(SavedReports.Most + 2), all[0].Scan.StartedUtc, "the first one");
            Same(Noon.AddMinutes(3), all[^1].Scan.StartedUtc, "the last one");
            Same(true, File.Exists(foreign), "a file that isn't a report stays");
            Same(SavedReports.Most + 1, Directory.GetFiles(folder).Length, "files in the folder");
            if (!OperatingSystem.IsWindows()) Same("UserWrite, UserRead", File.GetUnixFileMode(Directory.GetFiles(folder, "report-*")[0]).ToString(), "who may read it");
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        Console.WriteLine("PASS: Linux saved reports: a finished run comes back as it was, damaged files are left out, and the oldest make room.");
    }

    private static void Same<T>(T wanted, T found, string what) { if (!Equals(wanted, found)) throw new Exception($"{what}: wanted {wanted}, found {found}"); }
}
