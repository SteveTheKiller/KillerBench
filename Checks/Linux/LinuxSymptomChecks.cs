using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Primitives;
using KillerBench.Engine.Core.Recipes;
using KillerBench.Engine.Core.Symptoms;
using KillerBench.Engine.Linux;

/// <summary>The list of problems people have: every entry leads to checks that exist, a cause that was found is never called ruled out, and nobody hears "fine" when something couldn't be read.</summary>
internal static class LinuxSymptomChecks
{
    internal static async Task RunAsync()
    {
        var catalog = LinuxSymptoms.Catalog;
        var library = LinuxSymptoms.Library(new RecordedLinux());
        var pack = RecipePackValidation.Validate(LinuxSymptoms.Pack, library);
        LinuxSample.Require(pack.IsValid, "The checks are valid recipes: " + string.Join(" ", pack.Issues.Select(issue => issue.ToString())));
        var valid = SymptomCatalogValidation.Validate(catalog, [LinuxSymptoms.Pack], library);
        LinuxSample.Require(valid.IsValid, "The list of problems is valid: " + string.Join(" ", valid.Issues.Select(issue => issue.ToString())));
        LinuxSample.Require(LinuxSymptoms.Pack.Recipes.All(recipe => recipe.DiagnosticOnly), "Nothing here repairs anything.");
        string[] unused = [.. LinuxChecks.All.Where(check => !check.Slow && !LinuxSymptoms.Pack.Recipes.Any(recipe => recipe.Detect.Primitive == check.Id && recipe.Symptoms.Count > 0)).Select(check => check.Id)];
        LinuxSample.Require(unused.Length == 0, "Every check of the scan helps with some problem: " + string.Join(", ", unused));
        // A window asks which checks a problem looks at before it looks.
        LinuxSample.Require(LinuxSymptoms.Checks("clock.wrong").Select(check => check.Id).SequenceEqual(["network.clock", "network.names"]), "The checks of a problem are known in their order.");
        // And from a check back to the problems that lead to it, for the check's own page. The slow check is the only one that none leads to.
        foreach (var check in LinuxChecks.All) LinuxSample.Require(check.Slow || LinuxSymptoms.Index.For(check.Id).Count > 0, check.Id + " knows the problems it helps with.");
        LinuxSample.Require(LinuxSymptoms.Index.For("network.clock")[0].Id == "clock.wrong", "The clock's first problem is the wrong time.");
        foreach (var problem in catalog.Symptoms)
            LinuxSample.Require(LinuxSymptoms.Index.In(LinuxSymptoms.Checks(problem.Id)[0].Area).Contains(problem), problem.Id + " stands in the area of its first check.");
        // The advice is the same for everyone, so it can't leave a gap for a name.
        foreach (var problem in catalog.Symptoms) LinuxSample.Require(!problem.Guidance.Split(' ').Any(word => word is "NAME" or "FILE" or "NUMBER"), problem.Id + " leaves a gap in its advice: " + problem.Guidance);
        Search(catalog);
        await RunsAsync();
        Console.WriteLine("PASS: the Linux list of " + catalog.Symptoms.Count + " problems leads to real checks, and found, unknown and fine stay apart; recorded computer only.");
    }

    private static void Search(SymptomCatalog catalog)
    {
        foreach (var (typed, wanted) in new[]
        {
            ("no sound", "sound.none"), ("wifi", "network.no-wifi"), ("no internet", "network.no-internet"), ("disk full", "storage.full"), ("login loop", "start.sign-in-loop"), ("won't boot", "start.fails"),
            ("printer", "printing.nothing-prints"), ("slow", "computer.slow"), ("broken packages", "packages.fail"), ("wrong time", "clock.wrong"), ("after update", "packages.after-update"), ("bluetooth", "network.bluetooth")
        })
        {
            var found = catalog.Search(typed);
            LinuxSample.Require(found.Count > 0 && found[0].Id == wanted, "'" + typed + "' should find " + wanted + " first and finds: " + string.Join(", ", found.Select(symptom => symptom.Id)));
        }
        LinuxSample.Require(catalog.Search("quantum").Count == 0, "Nonsense finds nothing.");

        // In another language its own words are found, and the English ones as well.
        var slow = catalog.Symptoms.Single(symptom => symptom.Id == "computer.slow");
        var german = PhraseChecks.Book("de-DE", (slow.Title, "\"Der Computer ist langsam\""), (SymptomCatalog.SearchWords(slow), "\"lahm, ruckelt, hängt\""));
        foreach (string typed in new[] { "langsam", "ruckelt", "Lahm", "slow" })
            LinuxSample.Require(catalog.Search(typed, say: german.Say) is [{ Id: "computer.slow", Title: "The computer is slow" }, ..], "'" + typed + "' finds the slow computer in German.");
        LinuxSample.Require(catalog.Search("ruckelt").Count == 0, "In English nobody types that.");
        // Thai texts have marks between their words, where a line may break. Nobody types those, and nothing that is saved or copied keeps them.
        const string Mark = "\u200B", Slow = "คอมพิวเตอร์" + Mark + "ทำงาน" + Mark + "ช้า";
        var thai = PhraseChecks.Book("th-TH", (slow.Title, "\"" + Slow + "\""), (SymptomCatalog.SearchWords(slow), "\"เครื่อง" + Mark + "หน่วง, ค้าง\""));
        foreach (string typed in new[] { "ทำงานช้า", "เครื่องหน่วง", "ค้าง", "slow" })
            LinuxSample.Require(catalog.Search(typed, say: thai.Say) is [{ Id: "computer.slow" }, ..], "'" + typed + "' finds the slow computer in Thai.");
        LinuxSample.Require(KillerBench.Engine.Core.Checks.ReportLanguage.Plain(Slow) == "คอมพิวเตอร์ทำงานช้า", "Saved Thai has no marks in it.");
        LinuxSample.Require(KillerBench.Engine.Core.Checks.ReportLanguage.Encode(Slow) == "คอมพิวเตอร์ทำงานช้า", "A page has no marks in it either. A browser knows where Thai words end.");
    }

    private static async Task RunsAsync()
    {
        const string Clock = "Timezone=UTC\nLocalRTC=no\nCanNTP=yes\nNTP={0}\nNTPSynchronized={0}\n";
        static RecordedLinux Named(string clock) => new RecordedLinux().File("/etc/resolv.conf", "nameserver 192.0.2.53\n").Answer("getent ahosts example.com", "192.0.2.80 STREAM example.com\n").Answer("timedatectl show", clock);
        var fine = await LinuxSymptoms.RunAsync("clock.wrong", Named(Clock.Replace("{0}", "yes", StringComparison.Ordinal)));
        Ends(fine, GoalOutcome.RuledOut, 0);
        LinuxSample.Require(fine.Scan.Checks.Select(check => check.Status).SequenceEqual([CheckStatus.Healthy, CheckStatus.Healthy]), "Both checks ran and are fine.");
        string silent = string.Concat(Enumerable.Repeat("Id=x.service\nActiveState=inactive\n\n", 8));
        var off = await LinuxSymptoms.RunAsync("clock.wrong", Named(Clock.Replace("{0}", "no", StringComparison.Ordinal))
            .Answer("systemctl show chrony.service chronyd.service ntpsec.service ntpd.service ntp.service ntpd-rs.service openntpd.service phc2sys.service --property=Id,ActiveState", silent));
        Ends(off, GoalOutcome.NeedsHuman, 3);
        LinuxSample.Require(off.Scan.Checks.Count == 2 && off.Scan.Checks[0] is { Id: "network.clock", Status: CheckStatus.Problem, Next: { Length: > 0 } }, "The cause is a problem, says what to do, and the rest is still looked at.");
        var mute = await LinuxSymptoms.RunAsync("clock.wrong", new RecordedLinux().File("/etc/resolv.conf", "nameserver 192.0.2.53\n").Answer("getent ahosts example.com", "192.0.2.80 STREAM example.com\n"));
        Ends(mute, GoalOutcome.Unresolved, 3);
        LinuxSample.Require(mute.Scan.Checks[0].Status == CheckStatus.Incomplete, "A check that couldn't run is incomplete.");

        // Stopped at the third check: what the first two found stays, and nothing is called fine. This service has a repair, which isn't looked up anymore.
        using var stop = new CancellationTokenSource();
        var seen = new List<string>();
        var halfway = await LinuxSymptoms.RunAsync("start.missing-program", new RecordedLinux().File("/etc/os-release", LinuxRepairChecks.Trixie)
            .Answer("systemctl list-units --failed --output=json --no-pager", """[{"unit":"cups.service","load":"loaded","active":"failed","sub":"failed","description":"CUPS Scheduler"}]""").Answer("systemctl --user list-units --failed --output=json --no-pager", "[]"), new StopAt("Timers", stop, seen), stop.Token);
        // A person who watches reads the names of the checks and nothing about the engine.
        LinuxSample.Require(seen.SequenceEqual(["Startup programs", "Services", "Timers"]), "What is shown while it looks: " + string.Join(" | ", seen));
        LinuxSample.Require(halfway is { Stopped: true, Scan.Checks: [{ Id: "services.autostart" }, { Id: "services.failed", Status: CheckStatus.Problem }] }, "A look that was stopped keeps what it read: " + halfway.Report.Outcome + ", " + string.Join(", ", halfway.Scan.Checks.Select(check => check.Id + " " + check.Status)));

        // A muted output is only a note in the scan. For someone who hears nothing, it is the cause.
        var muted = new RecordedLinux().File("/proc/asound/cards", " 0 [PCH ]: HDA-Intel\n").Answer("pactl --format=json list sinks", """[{"name":"a","description":"Speakers","mute":true,"volume":{"mono":{"value":65536}}}]""").Answer("pactl get-default-sink", "a\n");
        LinuxSample.Is(await LinuxSample.CheckAsync(muted, "devices.sound"), CheckStatus.Information);
        var sound = await LinuxSymptoms.RunAsync("sound.none", muted);
        Ends(sound, GoalOutcome.NeedsHuman, 3);
        LinuxSample.Require(sound.Scan.Checks.First() is { Id: "devices.sound", Status: CheckStatus.Problem }, "The muted output is the cause.");
        // And so is a sound service that isn't there at all.
        var bare = await LinuxSymptoms.RunAsync("sound.none", new RecordedLinux());
        LinuxSample.Require(bare.Scan.Checks.First() is { Id: "devices.sound", Status: CheckStatus.Problem }, "Something that has to be there and isn't is the cause.");

        // A computer that has no battery and no sensors has no cause there, and nothing there is fine either.
        var heat = await LinuxSymptoms.RunAsync("computer.battery", new RecordedLinux());
        LinuxSample.Require(heat.Scan.Checks[0] is { Id: "devices.power", Status: CheckStatus.NotPresent } && LinuxSymptoms.Text(heat).Contains("Not here: Battery and temperature", StringComparison.Ordinal), "What isn't there is said as such: " + LinuxSymptoms.Text(heat));

        string text = LinuxSymptoms.Text(sound);
        LinuxSample.Require(text.StartsWith("No sound", StringComparison.Ordinal) && text.Contains("muted", StringComparison.Ordinal) && !text.Contains("not conclusive", StringComparison.Ordinal), "The text says what was found: " + text);
        LinuxSample.Require(LinuxSymptoms.Text(fine).Contains("Fine: Clock, Name lookup", StringComparison.Ordinal), "What is fine takes one line: " + LinuxSymptoms.Text(fine));
        LinuxSample.Require(LinuxJson.Write(sound.Report).Contains("\"SymptomId\": \"sound.none\"", StringComparison.Ordinal), "The result can be written as JSON.");
    }

    /// <summary>Stops the look when it gets to a check.</summary>
    private sealed class StopAt(string check, CancellationTokenSource stop, List<string> seen) : IProgress<string>
    {
        public void Report(string line) { seen.Add(line); if (line.StartsWith(check, StringComparison.Ordinal)) stop.Cancel(); }
    }

    private static void Ends(SymptomResult result, GoalOutcome outcome, int exit) =>
        LinuxSample.Require(result.Report.Outcome == outcome && result.Report.GetExitCode() == exit, result.Report.SymptomId + " should end with " + outcome + " and ends with " + result.Report.Outcome + ": " + result.Report.Detail);
}
