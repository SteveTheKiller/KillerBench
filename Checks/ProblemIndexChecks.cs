using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Symptoms;

/// <summary>From a check or a repair back to the problems it helps with. Every page shows them, so nobody ends in front of an empty one.</summary>
internal static class ProblemIndexChecks
{
    internal static void Run()
    {
        Neutral();
        Windows();
        About();
        Console.WriteLine("PASS: every Windows check says in one sentence what it looks at, and it knows the problems that lead to it.");
    }

    private static void Neutral()
    {
        Symptom sound = Problem("sound"), wifi = Problem("wifi"), print = Problem("print"), dns = Problem("dns"), slow = Problem("slow");
        var index = new ProblemIndex([new(sound, "Devices", ["audio", "drivers"]), new(wifi, "Network", ["drivers", "radio", "connection"]), new(print, "Devices", ["printer"]),
            new(dns, "Network", ["names", "connection", "radio"]), new(slow, "System", [])]);
        Same("A check knows its problems, the ones that look at it first in front", "wifi sound", index.For("drivers"));
        Same("The order within a place is the order of the list", "wifi dns", index.For("radio"));
        Same("A check that no problem looks at has none", "", index.For("memory"));
        Same("Like it are the ones that look at the same things, the most of them first", "dns sound", index.Like(wifi));
        Same("Standing in the same area doesn't make two problems alike", "", index.Like(print));
        Same("What a problem looks at, in its order", "drivers radio connection", string.Join(" ", index.ToolsOf(wifi)));
        Same("What else the problems of a check look at, what they share in front", "connection drivers names", string.Join(" ", index.Beside("radio")));
        Same("A check that no problem looks at has nothing beside it", "", string.Join(" ", index.Beside("memory")));
        Same("An area's problems", "sound print", index.In("Devices"));
        Same("An area without problems", "", index.In("Privacy"));
    }

    private static void Windows()
    {
        using var bench = new FakeDesk();
        var index = WindowsBench.Problems(bench.Desk);
        var problems = bench.Desk.Problems;
        void Leads(string tool, string problem) => Require(index.For(tool).Any(found => found.Id == problem), tool + " knows " + problem + ": " + string.Join(", ", index.For(tool).Select(found => found.Id)));
        // By a step of the problem, by the check that has the step's repair, and by the check that the advice names.
        Leads("storage.assign-letter", "storage.usb-drive-not-mounting");
        Leads("storage-service", "storage.usb-drive-not-mounting");
        Leads("app-packages", "store.apps-fail");
        Leads("apps.foxit-auto-update-off", "apps.foxit-auto-updates");
        foreach (var repair in WindowsRepairs.All) Require(index.For(repair).Count > 0, repair + " helps with a problem that a person can have.");
        foreach (var problem in problems.Symptoms) Require(!index.Like(problem).Contains(problem), problem.Id + " isn't like itself.");
        Require(index.Like(problems.Symptoms.Single(problem => problem.Id == "storage.usb-drive-not-mounting")).Any(found => found.Id == "perf.disk-100-percent"), "Two problems that look at the same service are alike, also from two areas.");
        // A problem's page lists its steps before anything runs, so a step says what it looks at and never sounds as if it would change something by itself.
        string[] looking = ["Looks ", "Checks ", "Watches "];
        string[] silent = [.. problems.Symptoms.SelectMany(problem => WindowsProblems.Steps(problem, bench.Desk)).Where(step => !WindowsProblems.NeedsValue(step)).DistinctBy(step => step.Id)
            .Where(step => WindowsProblems.About(step) is var about && !(looking.Any(word => about.StartsWith(word, StringComparison.Ordinal)) && about.EndsWith('.'))).Select(step => step.Id)];
        Require(silent.Length == 0, "Every step says what it looks at. These don't: " + string.Join(" ", silent));
        Same("The service's own name", "Checks whether the service Print Spooler runs. If it has stopped, KillerBench can start it.", WindowsProblems.About(bench.Desk.Recipe("printing.spooler") ?? throw new InvalidOperationException("There is no recipe for the print spooler.")));
        // Every problem is in the area that its page stands in.
        foreach (var problem in problems.Symptoms) Require(index.In(WindowsBench.AreaOf(problem)).Contains(problem), problem.Id + " is in its area.");
    }

    private static void About()
    {
        string[] silent = [.. WindowsBench.List.Areas.SelectMany(area => area.Tools).Where(tool => string.IsNullOrWhiteSpace(tool.About)).Select(tool => tool.Id)];
        Require(silent.Length == 0, silent.Length + " tools don't say what they are for: " + string.Join(", ", silent));
        var said = WindowsBench.List.Areas.SelectMany(area => area.Tools).GroupBy(tool => tool.About, StringComparer.Ordinal).FirstOrDefault(same => same.Count() > 1);
        Require(said is null, "Every tool has a sentence of its own: " + said?.Key);
        foreach (var tool in WindowsBench.List.Areas.SelectMany(area => area.Tools))
            Require(tool.About.EndsWith('.') && !tool.About.Contains('\n', StringComparison.Ordinal) && tool.About.Length <= 180, tool.Id + " says it briefly and in whole sentences: " + tool.About);
        // A name that no check has would leave its lines out without a word.
        Same("The checks that say what they look at", "cleanup profiles tasks debloat depot computer-name bitlocker privacy storage storage-spaces", Named(tool => tool.Looks.Count > 0));
        Same("The checks that say what can be changed", "bitlocker privacy", Named(tool => tool.Changes.Count > 0));

        static string Named(Func<BenchTool, bool> says) => string.Join(" ", WindowsBench.List.Areas.SelectMany(area => area.Tools).Where(says).Select(tool => tool.Id));
    }

    private static Symptom Problem(string id) => new(id, id, "Area", "Description.");
    private static void Same(string what, string expected, IReadOnlyList<Symptom> found) => Same(what, expected, string.Join(" ", found.Select(problem => problem.Id)));
    private static void Same(string what, string expected, string found) => Require(found == expected, what + ". Expected: " + expected + ". Found: " + found);
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
