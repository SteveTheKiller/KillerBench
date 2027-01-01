using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using KillerBench.Controls;
using KillerBench.Engine;
using KillerBench.Engine.Core.Checks;
using KillerBench.Services;

namespace KillerBench.Shell;

// The top of every report: a plain verdict, one Fix button that repairs and checks again,
// and a table with one row for every check. The full technical report sits under a toggle below it.
public partial class MainWindow
{
    // The note about what this computer can do stands in the technical report, not between the checks.
    private static ResultsTable CheckTable(WorkflowResult result) =>
        WorkflowTable.From(result with { Checks = [.. result.Checks.Where(check => check.EffectiveState != CheckState.Information || check.Name != NativeCapabilityCheckName)] });

    // Counts what Fix will actually repair, the same list the confirm step shows.
    private static (string Headline, string Explain, string Tone) CheckVerdict(WorkflowResult result, string title) => VerdictWords(CheckTable(result), RunnableRepairs(result).Length, title);

    /// <summary>True when a check found no problem and couldn't finish. The engine says "Needs attention" for that too. A change that isn't
    /// confirmed and a repair that is waiting do need it.</summary>
    private static bool UnfinishedOnly(WorkflowResult result) =>
        result.Status == WorkflowStatus.NeedsAttention && result.Checks.Count > 0 && result.Repairs.Count == 0 && result.Actions.All(action => action.Verified) &&
        !result.Recipes.Any(recipe => recipe.ExecutionUncertain || recipe.EffectiveOutcome is RecipeOutcome.RepairAvailable or RecipeOutcome.Repaired or RecipeOutcome.NeedsAttention) &&
        CheckTable(result).Verdict == ResultsVerdict.Incomplete;

    /// <summary>The footer's light after a check: red for what was found, yellow for what wasn't looked at. Demo mode shows the same one.</summary>
    private static string WorkflowLight(WorkflowResult result) =>
        result.GetExitCode() == 0 ? "ready" : result.Status == WorkflowStatus.NeedsAttention && !UnfinishedOnly(result) ? "attention" : "incomplete";

    private void BuildResultsVerdict(StackPanel host, WorkflowResult result, string reportTitle, bool demo)
    {
        var table = CheckTable(result);
        var fixes = RunnableRepairs(result);
        bool canFix = fixes.Length > 0;
        int fixableCount = fixes.Length;
        AddVerdict(host, CheckVerdict(result, reportTitle), reportTitle, result.StartedUtc);

        // One row of actions. Fix is the loud one; everything else is a quiet way to the right tool.
        var actions = new WrapPanel { Margin = new Thickness(0, 4, 0, 12) };
        var confirm = new StackPanel { Visibility = Visibility.Collapsed };
        bool live = !demo || App.DemoMode;
        if (canFix && live)
        {
            var fix = ResultsButton(fixableCount > 1 ? LocalizedText.Format("Str_Results_FixCount", fixableCount) : LocalizedText.Get("Str_Results_Fix"), "PrimaryButton");
            fix.Click += (_, _) =>
            {
                confirm.Visibility = Visibility.Visible;
                Controls.Anim.FadeIn(confirm);
                actions.Visibility = Visibility.Collapsed;
            };
            actions.Children.Add(fix);
            BuildFixConfirm(confirm, actions, result, fixes);
        }
        else if (!demo && FixableRepairs(result).Length > 0) actions.Children.Add(RepairNavigationButton(result));
        if (!demo)
        {
            if (HasMaintenanceOptions(result)) actions.Children.Add(MaintenanceNavigationButton(result.Kind));
            if (HasSecurityOptions(result)) actions.Children.Add(SecurityNavigationButton(result.Kind));
            if (HasNetworkOptions(result)) actions.Children.Add(NetworkNavigationButton());
        }
        if (live)
        {
            var again = CheckAgainButton(besideFilled: canFix);
            again.Click += async (_, _) => await RunFromReportAsync(result, autoRepair: false);
            actions.Children.Add(again);
        }
        foreach (var button in actions.Children.OfType<Button>()) button.Margin = new Thickness(0, 0, 8, 6);
        if (actions.Children.Count > 0) host.Children.Add(actions);
        host.Children.Add(confirm);

        if (table.Rows.Count == 0) return;
        NoteEnglish(host, table.Rows.Select(row => row.Detail), Shown);
        host.Children.Add(BuildResultsTable(table.Rows, DisplayReportCheckName, Shown,
            row => row.Repairs is [var repair] && Enum.TryParse<RepairKind>(repair, out var kind) ? LocalizedText.Of(Repairs.Plan(kind).Effects) : null));

        string Shown(string detail) => ShownAnswer(result.Kind, detail);
    }

    /// <summary>What a check found. The answers about profiles, BitLocker and app packages are in the window's own texts.</summary>
    private static string ShownAnswer(WorkflowKind kind, string detail) =>
        kind is WorkflowKind.Profiles or WorkflowKind.BitLocker ? LocalizeBitLockerResultText(LocalizeProfileResultText(detail))
        : kind == WorkflowKind.AppPackages ? LocalizePackageReviewText(detail) : detail;

    private static void NoteEnglish(StackPanel host, IEnumerable<string> answers, Func<string, string> shown)
    {
        if (EnglishNote(answers, shown) is { } note) host.Children.Add(Body(note, 12, new Thickness(0, 0, 0, 6), "MutedTextBrush"));
    }

    /// <summary>Many answers are there in English only. The window and a saved report say so, or it looks as if a translation was forgotten.</summary>
    private static string? EnglishNote(IEnumerable<string> answers, Func<string, string> shown)
    {
        return LocaleManager.LanguageTag != "en-US" && answers.Any(StayedEnglish) ? LocalizedText.Get("Str_Results_InEnglish") : null;

        // Where people read from right to left, an English answer gets marks around it that nobody sees.
        bool StayedEnglish(string answer) => answer.Length > 0 && ReportLanguage.Plain(LocalizedText.Of(shown(answer))) == answer;
    }

    // Fix asks once, in place: what will change, then Fix now or Cancel. Nothing runs until Fix now.
    private void BuildFixConfirm(StackPanel confirm, WrapPanel actions, WorkflowResult result, RepairKind[] fixes)
    {
        var body = new StackPanel();
        var title = Body(LocalizedText.Get("Str_Results_ConfirmTitle"), 15, new Thickness(0, 0, 0, 8));
        title.FontWeight = FontWeights.SemiBold;
        body.Children.Add(title);
        foreach (var kind in fixes)
        {
            // Name the problem the way its row does; the engine's step title stays in the tooltip.
            var plan = Repairs.Plan(kind);
            string repair = LocalizedText.Of(plan.Title);
            var owner = result.Checks.FirstOrDefault(check => check.EffectiveState == CheckState.Repairable && check.Repair == kind);
            var line = Body("•  " + LocalizedText.Format("Str_Results_FixLine", owner is null ? repair : DisplayReportCheckName(owner.Name)), 13, new Thickness(0, 0, 0, 4));
            line.ToolTip = repair + "\n\n" + LocalizedText.Of(plan.Effects);
            body.Children.Add(line);
        }
        body.Children.Add(Body(LocalizedText.Get("Str_Results_ConfirmNote"), 12, new Thickness(0, 6, 0, 10), "MutedTextBrush"));
        var now = ResultsButton(LocalizedText.Get("Str_Results_FixNow"), "PrimaryButton");
        now.Click += async (_, _) =>
        {
            now.IsEnabled = false;
            try { await RunFromReportAsync(result, autoRepair: true); }
            finally { now.IsEnabled = true; }
        };
        AddConfirmButtons(confirm, actions, body, now);
    }

    // The exact repairs this result offers, from repairable checks and recipes that found a repair.
    private static RepairKind[] FixableRepairs(WorkflowResult result) =>
        [.. result.Checks.Where(check => check.EffectiveState == CheckState.Repairable)
            .Select(check => check.Repair)
            .Concat(result.Recipes.Where(recipe => recipe.EffectiveOutcome == RecipeOutcome.RepairAvailable)
                .Select(recipe => recipe.Repair?.Kind ?? recipe.Check?.Repair ?? RecipeCatalog.All.FirstOrDefault(item => item.Id == recipe.RecipeId)?.Action))
            .OfType<RepairKind>()
            .Distinct()];

    // The repairs Fix can really run: all of them on a check that repairs, and on a full scan only those
    // whose owning check repairs. The confirm list and the button count both use this.
    private static RepairKind[] RunnableRepairs(WorkflowResult result) =>
        Workflows.SupportsRepair(result.Kind) ? FixableRepairs(result)
            : [.. FixableRepairs(result).Where(kind => RepairWorkflow(kind) is { } owner && Workflows.SupportsRepair(owner))];

    // The checks whose guarded auto-repair covers these repairs. A check that repairs runs itself; a full
    // scan, which only diagnoses, hands each repair to the focused check that owns it.
    private static WorkflowKind[] FixWorkflows(WorkflowResult result, RepairKind[] fixes) =>
        fixes.Length == 0 ? [] : Workflows.SupportsRepair(result.Kind) ? [result.Kind]
            : [.. fixes.Select(RepairWorkflow).OfType<WorkflowKind>().Where(Workflows.SupportsRepair).Distinct()];

    // Fix runs each owning check with auto-repair on (each repairs, then verifies), and then runs the
    // original check again so the page ends on a fresh verdict. Check again is that last step alone.
    // A Home part that owned the old result takes the new one, so its color follows the fix.
    private async Task RunFromReportAsync(WorkflowResult result, bool autoRepair)
    {
        if (readCancellation is not null || workflowOutputActive) return;
        string? part = partSources.FirstOrDefault(pair => workflowSummaries.TryGetValue(pair.Value, out var owned) && ReferenceEquals(owned, result)).Key;
        var runs = new List<(WorkflowKind Kind, bool Repair)>();
        if (autoRepair) runs.AddRange(FixWorkflows(result, RunnableRepairs(result)).Select(kind => (kind, true)));
        if (!runs.Any(run => run.Kind == result.Kind)) runs.Add((result.Kind, false));
        try
        {
            foreach (var (kind, repair) in runs)
            {
                // Compare the newest source, not the count: a full list drops its oldest entry as it adds one.
                var before = sources.LastOrDefault();
                MainWorkflow.SelectedItem = WorkflowCatalog.All.Single(workflow => workflow.Kind == kind);
                MainAutoRepair.IsChecked = repair;
                await StartMainWorkflowAsync(this, new RoutedEventArgs());
                // A stopped or refused run leaves no new result; the rest of the plan waits for the person.
                if (sources.Count == 0 || ReferenceEquals(sources[^1], before)) break;
                if (kind == result.Kind && part is not null) partSources[part] = sources[^1];
            }
        }
        finally
        {
            MainAutoRepair.IsChecked = false;
            RefreshMapEvidence();
        }
    }
}
