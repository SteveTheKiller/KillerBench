using System.Collections;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using KillerBench.Engine.Core.Texts;
using KillerBench.Engine.Infrastructure;
using KillerBench.Engine.Workflows;
using KillerBench.Services;
using KillerBench.Shell;
using static BenchWindow;

// What stands around the answers of a check: how it ended, what to do next, the names of repairs, the hints for options, what is wrong with an
// option, and the page that is saved. The answers themselves are made up in capitals here, because real ones are English in every language.
internal static partial class WindowLanguageChecks
{
    private static readonly WorkflowCheck Row = new("A ROW", CheckState.Information, "AN ANSWER");

    [GeneratedRegex("<(style|script)>.*?</\\1>", RegexOptions.Singleline)]
    private static partial Regex Unseen();
    [GeneratedRegex("<[^>]*>|\\r?\\n")]
    private static partial Regex Tag();
    [GeneratedRegex("(?:aria-label|title)=['\"]([^'\"]+)['\"]")]
    private static partial Regex Label();
    [GeneratedRegex(@"var [TA]=(\[\[.*?\]\]);")]
    private static partial Regex Colors();

    private static void Results(MainWindow window, SortedDictionary<string, string> found)
    {
        foreach (string status in Endings()) Ask(found, Invoke(window, "InWords", status) as string, "How a check ended");
        foreach (var outcome in Outcomes())
        {
            string came = Invoke(window, "Came", outcome) is Phrase phrase ? phrase : "";
            Ask(found, EngineTexts.Of(came), "How a change ended, " + outcome.GetType().Name + "." + outcome);
            // Not knowing how it ended is an answer of its own. A name that nobody gave a sentence would look the same.
            Expect(outcome.ToString() is "Uncertain" or "Inconclusive" || !came.StartsWith("It isn't clear how it ended", StringComparison.Ordinal), outcome.GetType().Name + "." + outcome + " has a sentence of its own.");
        }
        foreach (var result in Situations()) Ask(found, Invoke(window, "NextAction", result) as string, "What to do next, " + result.Kind);

        var recipe = RecipeCatalog.All.First(one => one.Id == "printing.spooler");
        var broken = Row with { State = CheckState.Repairable, Repair = recipe.Action };
        var full = Result(WorkflowKind.Printing, "Needs attention", Row, broken) with
        {
            Repairs = [new RepairResult(Environment.MachineName, recipe.Action, DateTimeOffset.UtcNow, "Repair command completed; verification pending", "", [])],
            Actions = [new WorkflowAction("AN ACTION", "Restart required", "AN ANSWER", "Restart Windows, then return to this report and reconcile the selected operation.", false)],
            Recipes = [new RecipeResult(recipe.Id, recipe.Version, RecipeOutcome.RepairAvailable, broken, null, "AN ANSWER")]
        };
        Invoke(window, "RenderNamedWorkflowReport", full, "Default printer");
        Pump(80);
        ClickReport(window, window.TryFindResource("Str_Results_ShowDetails") as string ?? "");
        Look(window, found, "The report of a check with everything");

        // An older record that somebody opens, and what the hints on options say.
        using var record = JsonDocument.Parse("{}");
        foreach (string status in new[] { "Needs attention", "Restart required", "Stopped" })
        {
            var older = new WorkflowJournalSnapshot("SAVED.JSON", Environment.MachineName, "Services", status, DateTimeOffset.UtcNow, 3, 1, record.RootElement.Clone());
            Invoke(window, "RenderNamedWorkflowReport", Invoke(window, "BuildHistoricalWorkflowReport", older), null);
            Pump(80);
            ClickReport(window, window.TryFindResource("Str_Results_ShowDetails") as string ?? "");
            Look(window, found, "An older report, " + status);
        }
        foreach (string control in DesktopWorkflowOptionBindings.Hints.Keys)
            Expect(Named<FrameworkElement>(window, control).ToolTip is string { Length: > 0 }, "The option " + control + " has its hint.");

        var saved = full with { Checks = [.. full.Checks, Row with { Name = "PRINTING readiness verdict" }] };
        foreach (bool html in new[] { true, false })
            foreach (bool repairs in new[] { true, false })
                foreach (string? source in new[] { null, "SAVED.JSON" })
                    Saved(found, Invoke(window, "WorkflowPage", saved, html, repairs, source) as string ?? "", "The saved report of a check");
    }

    // The words of a page as a browser shows them.
    private static void Saved(SortedDictionary<string, string> found, string page, string where)
    {
        Expect(page.Length > 0, where + " is there.");
        string body = Unseen().Replace(page, "");
        // This name is what finds the verdict of an area among the rows.
        foreach (string text in Tag().Split(body)) Ask(found, WebUtility.HtmlDecode(text).Replace("readiness verdict", "", StringComparison.Ordinal), where);
        foreach (Match label in Label().Matches(body)) Ask(found, WebUtility.HtmlDecode(label.Groups[1].Value), where + " (screen reader)");
        // The buttons for the colors get their names from the script. The first word there is for the script itself.
        foreach (Match list in Colors().Matches(page))
            foreach (string[] one in JsonSerializer.Deserialize<string[][]>(list.Groups[1].Value) ?? [])
                foreach (string name in one.Skip(1).Where(name => !name.StartsWith('#'))) Ask(found, name, where + " (script)");
    }

    // What the full scan can be told to look at, and what its repairs change.
    private static void Chooser(MainWindow window, SortedDictionary<string, string> found)
    {
        Invoke(window, "OpenCheck", WorkflowKind.CommonProblems);
        Named<Expander>(window, "RecipeSelectionPanel").IsExpanded = true;
        Named<CheckBox>(window, "CustomizeRecipes").IsChecked = true;
        Pump(80);
        foreach (var expander in Find<Expander>(Named<Expander>(window, "RecipeSelectionPanel")).ToArray()) expander.IsExpanded = true;
        Look(window, found, "Choosing the repairs of the full scan");
        Ask(found, Named<TextBlock>(window, "RecipeEffectsSummary").Text, "What the repairs of the full scan change");
        Named<CheckBox>(window, "CustomizeRecipes").IsChecked = false;
        Named<CheckBox>(window, "FocusDiagnosticAreas").IsChecked = true;
        Named<CheckBox>(window, "ShowDetailedDiagnosticAreas").IsChecked = true;
        Named<ListBox>(window, "DiagnosticAreaList").MaxHeight = 5000;
        Look(window, found, "Choosing the areas of the full scan");
        foreach (var area in CommonDiagnosticCatalog.All) Ask(found, EngineTexts.Of(area.Description), "An area of the full scan");
        Named<CheckBox>(window, "ShowDetailedDiagnosticAreas").IsChecked = false;
        Named<CheckBox>(window, "FocusDiagnosticAreas").IsChecked = false;
    }

    // Start with something missing or wrong says so at the bottom, and nothing starts.
    private static void Mistakes(MainWindow window, SortedDictionary<string, string> found)
    {
        Wrong(WorkflowKind.Mace);
        Wrong(WorkflowKind.Mace, () => Named<CheckBox>(window, "MaceRestoreFolders").IsChecked = true, () => Named<CheckBox>(window, "MaceOutlook").IsChecked = true);
        Wrong(WorkflowKind.Orca, () => Named<CheckBox>(window, "OrcaClearCaches").IsChecked = false);
        Wrong(WorkflowKind.Depot);
        Wrong(WorkflowKind.Debloat);
        Wrong(WorkflowKind.Installer, () => Named<TextBox>(window, "InstallerProductCode").Text = "abc");
        Wrong(WorkflowKind.TimeService, () => Named<ComboBox>(window, "TimeSourceChoice").SelectedIndex = 2, () => Named<TextBox>(window, "TimePeers").Text = "");
        Wrong(WorkflowKind.Network, () => Named<TextBox>(window, "NetworkLookupHost").Text = "https://x");
        Named<TextBox>(window, "NetworkLookupHost").Text = "";
        Wrong(WorkflowKind.Network, () => Named<TextBox>(window, "NetworkTcpHost").Text = "a b", () => Named<TextBox>(window, "NetworkTcpPort").Text = "80");
        Wrong(WorkflowKind.ComputerName, () => Named<TextBox>(window, "ProposedComputerName").Text = "-");
        Wrong(WorkflowKind.SystemRestore, () => Named<CheckBox>(window, "SystemRestoreCreate").IsChecked = true, () => Named<TextBox>(window, "SystemRestoreDescription").Text = "");
        Wrong(WorkflowKind.BitLocker, () => Named<TextBox>(window, "BitLockerVolume").Text = "here");
        Wrong(WorkflowKind.AvailableUpdates, () => Named<CheckBox>(window, "UpdateSoftware").IsChecked = false, () => Named<CheckBox>(window, "UpdateDrivers").IsChecked = false);

        void Wrong(WorkflowKind kind, params Action[] options)
        {
            Invoke(window, "OpenCheck", kind);
            Pump(40);
            foreach (var option in options) option();
            Named<TextBlock>(window, "StatusLabel").Text = "";
            Click(Named<Button>(window, "MainGo"));
            Pump(40);
            string said = Named<TextBlock>(window, "StatusLabel").Text;
            Expect(Field(window, "readCancellation") is null, "A wrong option doesn't start " + kind + ".");
            Expect(said.Length > 0, "The window says what is wrong with the options of " + kind + ".");
            Expect(!said.Contains("Parameter", StringComparison.OrdinalIgnoreCase), "What is wrong with an option is said without a word of the code: " + said);
            Ask(found, said, "A wrong option of " + kind);
        }
    }

    // ---- What can happen ----

    private static WorkflowResult Result(WorkflowKind kind, string status, params WorkflowCheck[] checks) => new(kind, Environment.MachineName, DateTimeOffset.UtcNow, status, checks, [], "");

    private static IEnumerable<string> Endings() => Constants(typeof(WorkflowStatus)).Concat(WorkflowStatus.Clean.Values)
        // Those that end in a space go on with a reason, and that is English.
        .Concat(Constants(typeof(RepairStatus)).Where(status => status != RepairStatus.MayHaveChanged).Select(status => status.EndsWith(' ') ? status + "AN ANSWER" : status))
        .Append("Execution failed: AN ANSWER. " + RepairStatus.MayHaveChanged).Append(RepairStatus.CommandFailed(5));

    private static IEnumerable<string> Constants(Type type) => type.GetFields().Where(field => field.IsLiteral).Select(field => field.GetRawConstantValue() as string ?? "");

    // Every way a change can end that the window names in a report.
    private static IEnumerable<Enum> Outcomes() => new[] { typeof(Repairs).Assembly, typeof(WindowsBench).Assembly }.SelectMany(assembly => assembly.GetTypes())
        .Where(type => type.IsEnum && type.Name.EndsWith("Outcome", StringComparison.Ordinal) && type != typeof(RecipeOutcome) && Enum.GetNames(type).Any(name => name is "Stopped" or "NoPendingRecord" or "Preview"))
        .SelectMany(type => ((IEnumerable)Enum.GetValues(type)).Cast<Enum>());

    private static IEnumerable<WorkflowResult> Situations()
    {
        var late = new ToolResult(0, "", "", false) { TimedOut = true };
        foreach (var kind in Enum.GetValues<WorkflowKind>())
        {
            foreach (var state in Enum.GetValues<CheckState>())
                yield return Result(kind, state is CheckState.Clear or CheckState.Information ? "No issues detected in checked scopes" : "Needs attention", Row with { State = state });
            yield return Result(kind, "Running", Row);
            yield return Result(kind, "Stopped; checks or verification may be incomplete", Row);
            yield return Result(kind, "Needs attention", new WorkflowCheck("Administrator", CheckState.Attention, "AN ANSWER"));
            yield return Result(kind, "Needs attention", new WorkflowCheck("Restart", CheckState.Attention, "AN ANSWER"));
            yield return Result(kind, "Needs attention", Row with { State = CheckState.Unknown, Evidence = late });
            foreach (var recipe in RecipeCatalog.ForWorkflow(kind).Where(recipe => recipe.Dependencies.Count == 0).Take(40))
                yield return Result(kind, "Needs attention", Row with { State = CheckState.Attention }) with
                {
                    Recipes = [new RecipeResult(recipe.Id, recipe.Version, RecipeOutcome.RepairAvailable, Row with { State = CheckState.Repairable, Repair = recipe.Action }, null, "AN ANSWER")]
                };
        }
    }
}
