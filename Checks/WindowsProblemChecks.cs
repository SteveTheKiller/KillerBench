using KillerBench.Engine.Core.Checks;

/// <summary>What the window gets for a problem in a person's words: every step as a row of the results table, and where its repair is.</summary>
internal static class WindowsProblemChecks
{
    internal static async Task RunAsync()
    {
        await Rows().ConfigureAwait(false);
        await EveryProblem().ConfigureAwait(false);
        await RepairThatWantsAValue().ConfigureAwait(false);
        await OpenRepairIsNotHealthy().ConfigureAwait(false);
        await Stopped().ConfigureAwait(false);
        await Reports().ConfigureAwait(false);
        Homes();
        Console.WriteLine("PASS: a problem only looks, its steps are rows of the results table, and every repair it names has a home in the window.");
    }

    private static async Task Rows()
    {
        using var bench = NoInternet();
        var result = await WindowsProblems.RunAsync("network.no-internet", bench.Desk, elevated: true).ConfigureAwait(false);
        Same("every step once, in the order of the walk",
            "Healthy DHCP Client runs. | Problem DNS Client is disabled by policy. | Incomplete This couldn't be checked: This test doesn't answer that. | Information Network List Service starts when it is needed. | Problem IP Helper is stopped.",
            string.Join(" | ", result.Scan.Checks.Select(row => row.Status + " " + row.Detail)));
        var fixable = result.Scan.Checks[^1];
        Same("what can be put right names its repair", "network.ip-helper", string.Join(",", fixable.Repairs));
        Same("the next step is what the repair does", Repairs.Plan(RecipeCatalog.All.Single(recipe => recipe.Id == "network.ip-helper").Action).Title, fixable.Next);
        Same("what nobody can put right names nothing", "", string.Join(",", result.Scan.Checks[1].Repairs) + result.Scan.Checks[1].Next);
        Same("the table puts what can be put right first", fixable.Id, ResultsTable.From(result.Scan.Checks).Rows[0].Id);
        Require(bench.Changed.Count == 0 && bench.Desk.Store.ListOpen().Count == 0, "Looking into a problem changes nothing, also as administrator.");
    }

    // Whatever a problem runs into, it never says that something nobody could read is fine.
    private static async Task EveryProblem()
    {
        foreach (var problem in WindowsSymptomCatalog.Build().Symptoms)
        {
            using var bench = new FakeDesk();
            var result = await WindowsProblems.RunAsync(problem.Id, bench.Desk, elevated: false).ConfigureAwait(false);
            var steps = WindowsProblems.Steps(problem, bench.Desk);
            Same(problem.Id + ", its steps", string.Join(",", steps.Select(step => step.Id)), string.Join(",", result.Scan.Checks.Select(row => row.Id).Concat(result.Offers)));
            Require(result.Scan.Checks.All(row => row.Status == CheckStatus.Incomplete && row.Title.Length > 0 && row.Detail.Length > 0), problem.Id + ": what can't be read is incomplete.");
            Require(result.Offers.All(id => bench.Desk.Recipe(id) is { Action: not null } recipe && WindowsProblems.NeedsValue(recipe)), problem.Id + ": only a repair that wants a value is offered unseen.");
            Require(WindowsBench.List.Areas.Any(area => area.Id == WindowsBench.AreaOf(problem)), problem.Id + " stands in an area of the window.");
            string advice = WindowsProblems.Advice(problem);
            Require(advice.Length > 0 && !advice.Contains("symptom run", StringComparison.Ordinal) && !advice.Contains("--", StringComparison.Ordinal), problem.Id + ": the advice has no command line in it: " + advice);
            if (problem.Id == "time.wrong-clock") Same("the clock has only advice, and it opens the time check", "0 time", steps.Count + " " + WindowsBench.ToolFor(problem, bench.Desk));
        }
    }

    // Until it's told what to repair, nobody looked. So it can't say that there is a problem.
    private static async Task RepairThatWantsAValue()
    {
        using var bench = new FakeDesk((_, _) => FakeDesk.Says("0", "No adapter is disabled."));
        var result = await WindowsProblems.RunAsync("network.adapter-missing", bench.Desk, elevated: true).ConfigureAwait(false);
        Require(result.Scan.Checks.All(row => !row.CanFix), "Nothing is said to be broken before anybody looked.");
        Same("the repair is offered beside the table", "network.adapter-enable", string.Join(",", result.Offers));
    }

    // A repair that nobody has confirmed yet is still open, so nothing can be said about it.
    private static async Task OpenRepairIsNotHealthy()
    {
        using var bench = new FakeDesk((probe, _) => probe == "service.check" ? FakeDesk.Says("Repairable", "Print Spooler is stopped.") : null);
        var recipe = bench.Desk.Recipe("printing.spooler") ?? throw new InvalidOperationException("There is a recipe for the print spooler.");
        using (await bench.Desk.Store.TryBeginAsync(RecipeOperationIdentity.FromResolvedRecipe(recipe), CancellationToken.None).ConfigureAwait(false)) { }
        var result = await WindowsProblems.RunAsync("printing.nothing-prints", bench.Desk, elevated: true).ConfigureAwait(false);
        Require(result.Scan.Checks is [{ Status: CheckStatus.Incomplete, CanFix: false }] rows && rows[0].Detail.Contains("unresolved", StringComparison.Ordinal), "An open repair is shown as unknown: " + result.Scan.Checks[0]);
    }

    private static async Task Stopped()
    {
        using var stop = new CancellationTokenSource();
        using var bench = new FakeDesk((_, values) =>
        {
            if (values == "Dnscache") stop.Cancel();
            return FakeDesk.Says("Clear", "It runs.");
        });
        var result = await WindowsProblems.RunAsync("network.no-internet", bench.Desk, elevated: false, token: stop.Token).ConfigureAwait(false);
        Require(result.Stopped && ResultsTable.From(result.Scan.Checks, stopped: result.Stopped).Verdict == ResultsVerdict.Incomplete, "A look that was stopped is never called clear.");
        Require(result.Scan.Checks.Count < 5, "What came after the stop wasn't looked at.");
    }

    // A report about one problem says which one, and what to do next. A whole scan reads as before.
    private static async Task Reports()
    {
        using var bench = NoInternet();
        var result = await WindowsProblems.RunAsync("network.no-internet", bench.Desk, elevated: false).ConfigureAwait(false);
        var subject = new ScanSubject("No internet <now>", "Restart the router.");
        string text = ScanText.Write(result.Scan, subject), page = ScanHtml.Write(result.Scan, "2.0.0", subject);
        Require(text.Contains("No internet <now>", StringComparison.Ordinal) && text.Contains("IP Helper is stopped.", StringComparison.Ordinal) && text.TrimEnd().EndsWith("Next: Restart the router.", StringComparison.Ordinal), "The text report names the problem and ends with the next step: " + text);
        Require(page.Contains("No internet &lt;now&gt;", StringComparison.Ordinal) && page.Contains("Restart the router.", StringComparison.Ordinal) && page.Contains("Nothing was changed", StringComparison.Ordinal), "The page names the problem and says that nothing was changed.");
        Require(!ScanHtml.Write(result.Scan, "2.0.0", subject with { Changed = true }).Contains("Nothing was changed", StringComparison.Ordinal), "After a repair the page doesn't say that nothing was changed.");
        // One that was stopped says so. Otherwise "Healthy: 1" would read as if everything was looked at.
        const string Stopped = "Stopped before the end. What isn't listed here was not checked.";
        var cut = subject with { Stopped = true };
        Require(ScanText.Write(result.Scan, cut).Contains(Stopped, StringComparison.Ordinal) && System.Net.WebUtility.HtmlDecode(ScanHtml.Write(result.Scan, "2.0.0", cut)).Contains(Stopped, StringComparison.Ordinal), "A saved report says that the look was stopped.");
        Require(!text.Contains("Stopped before", StringComparison.Ordinal) && !page.Contains("Stopped before", StringComparison.Ordinal), "One that went to its end doesn't.");
        string raw = WindowsProblems.Raw(result);
        Require(raw.Contains("DNS Client is disabled by policy.", StringComparison.Ordinal) && raw.Contains("IP Helper is stopped.", StringComparison.Ordinal), "The raw output has what each step read.");
    }

    // The check with the fewest repairs is the one that is about this repair. The full scan has all of them and is never the answer.
    private static void Homes()
    {
        Same("the print spooler", "printing", WindowsBench.HomeOf("printing.spooler"));
        Same("background transfers", "bits-service", WindowsBench.HomeOf("update.transfers"));
        foreach (var recipe in WindowsPacks.All().SelectMany(pack => pack.Recipes).Where(recipe => recipe.Action is not null && RecipeCatalog.All.Any(own => own.Id == recipe.Id)))
            Require(WindowsBench.HomeOf(recipe.Id) is { } home && WorkflowCatalog.Find(home) is { } tool && tool.Kind != WorkflowKind.CommonProblems, recipe.Id + " has a check of its own.");
        Require(WindowsBench.HomeOf("no.such-repair") is null, "A repair that doesn't exist has no home.");
    }

    internal static FakeDesk NoInternet() => new((probe, values) => (probe, values) switch
    {
        ("service.check", "Dhcp") => FakeDesk.Says("Clear", "DHCP Client runs."),
        ("service.check", "Dnscache") => FakeDesk.Says("Attention", "DNS Client is disabled by policy."),
        ("service.check", "netprofm") => FakeDesk.Says("Information", "Network List Service starts when it is needed."),
        ("service.check", "iphlpsvc") => FakeDesk.Says("Repairable", "IP Helper is stopped."),
        _ => null
    });

    private static void Same(string what, string? expected, string? actual) => Require(expected == actual, what + Environment.NewLine + "  expected: " + expected + Environment.NewLine + "  found:    " + actual);
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
