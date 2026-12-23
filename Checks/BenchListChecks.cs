using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Primitives;

/// <summary>What every window shows the same way: the areas with their tools, and a table of results with one verdict above it. Uses only Engine.Core, so it runs on every system.</summary>
internal static class BenchListChecks
{
    internal static void Run()
    {
        Table();
        Areas();
        Console.WriteLine("PASS: results stand in the order in which a person needs them, the worst that is true is said above them, and every tool belongs to exactly one area.");
    }

    private static void Table()
    {
        var problem = Row("b", CheckStatus.Problem);
        var table = ResultsTable.From(
            [Row("z", CheckStatus.Healthy), Row("n", CheckStatus.NotPresent), Row("i", CheckStatus.Information), Row("u", CheckStatus.Incomplete), problem, Row("d", CheckStatus.Problem) with { CanFix = true },
             Row("c", CheckStatus.Problem) with { Repairs = ["service.restart"] }, Row("a", CheckStatus.Healthy)], repaired: true);
        Require(string.Join(" ", table.Rows.Select(row => row.Id)) == "c d b u a z i n", "What can be put right comes first, then what needs a look, what nobody knows, what is fine, and what is only a note: " + string.Join(" ", table.Rows.Select(row => row.Id)));
        Require(!problem.CanFix && table.Rows[0].CanFix, "A problem with a repair can be put right, and one without can't.");
        Require(table.Verdict == ResultsVerdict.Problems && table.Count(CheckStatus.Problem) == 3, "A problem that is left outweighs a repair that worked.");

        Verdict(ResultsVerdict.Fixed, repaired: true, CheckStatus.Healthy, CheckStatus.Incomplete);
        Verdict(ResultsVerdict.Incomplete, repaired: false, CheckStatus.Healthy, CheckStatus.Incomplete);
        Verdict(ResultsVerdict.AllGood, repaired: false, CheckStatus.Healthy, CheckStatus.Information, CheckStatus.NotPresent);
        // An action that worked leaves only a note, and that is fine. A run that was stopped before its first check says nothing at all.
        Verdict(ResultsVerdict.AllGood, repaired: false, CheckStatus.Information);
        Verdict(ResultsVerdict.Incomplete, repaired: false);
        Require(ResultsTable.From([Row("a", CheckStatus.Healthy)], stopped: true).Verdict == ResultsVerdict.Incomplete, "What was read before Stop says nothing about the rest.");
        Require(ResultsTable.From([Row("a", CheckStatus.Problem)], stopped: true).Verdict == ResultsVerdict.Problems, "A problem that was found before Stop is still a problem.");
    }

    private static void Verdict(ResultsVerdict expected, bool repaired, params CheckStatus[] found)
    {
        var verdict = ResultsTable.From(found.Select((status, at) => Row(at.ToString(System.Globalization.CultureInfo.InvariantCulture), status)), repaired).Verdict;
        Require(verdict == expected, string.Join(", ", found) + (repaired ? " after a repair" : "") + " is " + expected + ", not " + verdict + ".");
    }

    private static void Areas()
    {
        var list = new BenchList([new("Storage", [new("storage.space", "Free space"), new("storage.health", "Disk health")]), new("Network", [new("network.dns", "Names")])]);
        Require(list.AreaOf("storage.health").Id == "Storage" && list.AreaOf("network.dns").Id == "Network", "Each tool knows its area.");
        Require(list.Find("network.dns")?.Title == "Names" && list.Find("network.nothing") is null, "A tool is found by its name.");
        Refuses(() => new BenchList([new("Storage", [new("storage.space", "Free space")]), new("Network", [new("storage.space", "Free space")])]), "A tool in two areas");
        Refuses(() => new BenchList([new("Storage", [])]), "An area without tools");
        Refuses(() => list.AreaOf("network.nothing"), "The area of a tool that doesn't exist");
    }

    private static CheckResult Row(string id, CheckStatus status) => new(id, "Area", id, status, "Detail.");

    private static void Refuses(Func<object> make, string what)
    {
        try { make(); }
        catch (ArgumentException) { return; }
        throw new InvalidOperationException(what + " is refused.");
    }

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
