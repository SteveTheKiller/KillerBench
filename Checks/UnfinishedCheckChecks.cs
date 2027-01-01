using System.IO;
using System.Text.Json;
using System.Windows.Automation;
using System.Windows.Controls;
using KillerBench.Engine;
using KillerBench.Shell;
using static BenchWindow;

/// <summary>A check that couldn't finish and found no problem is yellow and says so in the same words everywhere. Red is for what was found.</summary>
internal static class UnfinishedCheckChecks
{
    private const string Unfinished = "Nothing wrong found so far", Attention = "Needs attention", Yellow = ", #FFE0A317", Red = ", #FFD0453A";
    private static readonly WorkflowCheck NotSeen = new("Service dependencies", CheckState.Unknown, "One service could not be queried.");

    internal static int Run()
    {
        using var desk = new FakeDesk();
        string folder = Directory.CreateTempSubdirectory("kb-unfinished-").FullName;
        try
        {
            return BenchWindow.Run(desk, window => Everywhere(window, folder), "An unfinished check without a problem is yellow everywhere, and what was found stays red.");
        }
        finally
        {
            MainWindow.SavedResults = null;
            Directory.Delete(folder, true);
        }
    }

    private static void Everywhere(MainWindow window, string folder)
    {
        Demo(window, WorkflowKind.Printing, repaired: false);
        Same("The footer after a check that found a problem", Attention + Red, Footer(window));
        Same("History, for a check that found a problem", Attention, LastInHistory(window));

        Demo(window, WorkflowKind.CoreWindowsServices, repaired: true);
        Same("The footer after a check that couldn't finish", Unfinished + Yellow, Footer(window));
        Same("The line under that report", Unfinished, Named<TextBlock>(window, "CoverageLabel").Text.Split(" | ")[0]);
        Same("History, for that check", Unfinished, LastInHistory(window));
        Expect(Find<TextBlock>(Named<Panel>(window, "ReportContent")).Concat(Technical(window)).Any(text => text.Text.StartsWith(Unfinished + " | ", StringComparison.Ordinal)),
            "The technical details of that report say it in the same words.");

        // No problem in the checks alone isn't enough: a change that isn't confirmed stays red, and so does a repair that waits.
        var open = Result(NotSeen);
        Same("An unfinished check", "incomplete", Light(window, open));
        Same("An unfinished check beside a problem", "attention", Light(window, Result(NotSeen, new("Print queue", CheckState.Attention, "It is offline."))));
        Same("An unfinished check after a change that isn't confirmed", "attention", Light(window, open with { Actions = [new("Time", "Needs review", "It isn't confirmed.", "", false)] }));
        Same("An unfinished check with a repair that is available", "attention", Light(window, open with { Recipes = [new("service.print-spooler", 1, RecipeOutcome.RepairAvailable, null, null, "Ready.")] }));
        Same("An unfinished check with a repair that nobody knows the end of", "attention", Light(window, open with { Recipes = [new("service.print-spooler", 1, RecipeOutcome.Unknown, null, null, "Lost.") { ExecutionUncertain = true }] }));
        Same("A result without any check", "attention", Light(window, Result()));

        foreach (bool html in new[] { false, true })
        {
            string page = (string)Invoke(window, "WorkflowPage", open, html, false, null)!;
            Expect(page.Contains(Unfinished, StringComparison.Ordinal) && !page.Contains(Attention, StringComparison.Ordinal), "A report saved as " + (html ? "a web page" : "text") + " says it in the same words.");
        }

        // A saved result whose checks can't be read keeps the status it was saved with.
        using var empty = JsonDocument.Parse("{}");
        var damaged = (WorkflowResult)Invoke(window, "BuildHistoricalWorkflowReport", new WorkflowJournalSnapshot("old.json", "Fixture", "Services", Attention, open.StartedUtc, 3, 1, empty.RootElement.Clone()))!;
        Expect(damaged.Checks.Any(check => check.Detail == "The saved file says: Something needs a look."), "A saved result that can't be read keeps its status: " + string.Join(" ", damaged.Checks.Select(check => check.Detail)));

        Save(folder, "workflow-1.json", open);
        Save(folder, "workflow-2.json", Result(new WorkflowCheck("Print queue", CheckState.Attention, "It is offline.")) with { Kind = WorkflowKind.Printing });
        MainWindow.SavedResults = folder;
        var pages = Named<ListBox>(window, "WorkspaceNavigation");
        pages.SelectedIndex = 1;
        pages.SelectedIndex = 2;
        for (int i = 0; i < 40 && Cards(window).Length < 2; i++) Pump(50);
        string[] cards = [.. Cards(window).Select(card => string.Join(" | ", Find<TextBlock>(card).Select(text => text.Text)))];
        Expect(cards.Any(card => card.Contains("Core Windows services", StringComparison.Ordinal) && card.Contains(Unfinished, StringComparison.Ordinal)) &&
            cards.Any(card => card.Contains("Printing", StringComparison.Ordinal) && card.Contains(Attention, StringComparison.Ordinal)), "Results from before say it in the same words: " + string.Join("; ", cards));
        if (Cards(window).FirstOrDefault(card => AutomationProperties.GetName(card).StartsWith("Core Windows services", StringComparison.Ordinal)) is not { } saved) return;
        Click(saved);
        Finish(window);
        Expect(Named<TextBlock>(window, "CoverageLabel").Text.Contains(Unfinished, StringComparison.Ordinal), "The saved result says it when it is open: " + Named<TextBlock>(window, "CoverageLabel").Text);
        Expect(!Rows(window).Contains("needs a look", StringComparison.Ordinal), "Its table doesn't call it a problem either: " + Rows(window));
    }

    private static WorkflowResult Result(params WorkflowCheck[] checks) =>
        new(WorkflowKind.CoreWindowsServices, "Fixture", new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero), Attention, checks, [], "");

    private static void Save(string folder, string name, WorkflowResult result) =>
        File.WriteAllText(Path.Combine(folder, name), JsonSerializer.Serialize(result, Capture.JsonOptions));

    private static void Demo(MainWindow window, WorkflowKind kind, bool repaired)
    {
        ((Task)Invoke(window, "RunDemoWorkflowAsync", kind, repaired, true)!).GetAwaiter().GetResult();
        Pump(300);
    }

    private static string Light(MainWindow window, WorkflowResult result) => (string)Invoke(window, "WorkflowLight", result)!;

    private static string Footer(MainWindow window) => Named<TextBlock>(window, "StatusLabel").Text + ", " + Named<Border>(window, "ScanLight").Background;

    private static string LastInHistory(MainWindow window) => Text(Named<ListBox>(window, "SessionHistory").Items.Cast<object>().Last(), "Summary");

    // They are folded away, so they have no place in the visual tree yet.
    private static IEnumerable<TextBlock> Technical(MainWindow window) =>
        Named<Panel>(window, "ReportContent").Children.OfType<StackPanel>().Where(part => part.Tag is "TechnicalDetails").SelectMany(part => part.Children.OfType<TextBlock>());

    private static Button[] Cards(MainWindow window) =>
        [.. Find<Button>(Named<Panel>(window, "HistoryMore")).Where(card => AutomationProperties.GetName(card).Contains("2026", StringComparison.Ordinal))];
}
