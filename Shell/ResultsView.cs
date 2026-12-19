using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using KillerBench.Controls;
using KillerBench.Engine;

namespace KillerBench.Shell;

// The top of every report: a plain verdict, one Fix button that repairs and checks again,
// and a table with one row for every check. The full technical report sits under a toggle below it.
public partial class MainWindow
{
    private void BuildResultsVerdict(StackPanel host, WorkflowResult result, string reportTitle, bool demo)
    {
        var problems = result.Checks.Where(check => check.EffectiveState is CheckState.Attention or CheckState.Repairable)
            .OrderBy(check => ReviewPriority(check.EffectiveState)).ThenBy(check => check.Name, StringComparer.Ordinal).ToArray();
        var unknown = result.Checks.Where(check => check.EffectiveState == CheckState.Unknown)
            .OrderBy(check => check.Name, StringComparer.Ordinal).ToArray();
        int passed = result.Checks.Count(check => check.EffectiveState == CheckState.Clear);
        var fixes = RunnableRepairs(result);
        bool canFix = fixes.Length > 0;
        // Fixed means a repair actually ran and verified; a check that merely says so is not enough.
        bool repaired = result.Repairs.Count > 0 && result.Repairs.All(Repairs.IsVerified);
        // Count what Fix will actually repair, the same list the confirm step shows.
        int fixableCount = fixes.Length;

        string headline, explain, tone;
        if (problems.Length > 0)
        {
            headline = problems.Length == 1 ? LocalizedText.Get("Str_Results_OneProblem") : LocalizedText.Format("Str_Results_Problems", problems.Length);
            explain = canFix
                ? fixableCount >= problems.Length ? LocalizedText.Get(problems.Length == 1 ? "Str_Results_CanFixAll" : "Str_Results_CanFixAllMany") : LocalizedText.Format("Str_Results_CanFixSome", fixableCount)
                : LocalizedText.Get("Str_Results_CantFix");
            tone = fixableCount > 0 ? "DangerRed" : "WarnBrush";
        }
        else if (repaired)
        {
            headline = LocalizedText.Get("Str_Results_Fixed");
            explain = LocalizedText.Get("Str_Results_FixedDetail");
            tone = "OkBrush";
        }
        else if (unknown.Length > 0)
        {
            headline = LocalizedText.Get("Str_Results_Incomplete");
            explain = unknown.Length == 1 ? LocalizedText.Get("Str_Results_IncompleteDetailOne") : LocalizedText.Format("Str_Results_IncompleteDetail", unknown.Length);
            tone = "MutedTextBrush";
        }
        else
        {
            headline = LocalizedText.Get("Str_Results_AllGood");
            explain = LocalizedText.Format("Str_Results_AllGoodDetail", passed);
            tone = "OkBrush";
        }

        // The verdict is a line of type on the pane, not a box. Its tone is in the words.
        var big = Body(headline, 17, new Thickness(0, 0, 0, 2));
        big.FontWeight = FontWeights.SemiBold;
        big.SetResourceReference(TextBlock.ForegroundProperty, tone == "MutedTextBrush" ? "TextBrush" : tone);
        host.Children.Add(big);
        host.Children.Add(Body(explain, 13, new Thickness(0, 0, 0, 2)));
        host.Children.Add(Body(LocalizedText.Format("Str_Results_Checked", reportTitle,
            result.StartedUtc.ToLocalTime().ToString("t", CultureInfo.CurrentCulture)), 12, new Thickness(0, 0, 0, 6), "MutedTextBrush"));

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
            var again = ResultsButton(LocalizedText.Get("Str_Results_CheckAgain"), "OutlineButton");
            again.Click += async (_, _) => await RunFromReportAsync(result, autoRepair: false);
            actions.Children.Add(again);
        }
        foreach (var button in actions.Children.OfType<Button>()) button.Margin = new Thickness(0, 0, 8, 6);
        if (actions.Children.Count > 0) host.Children.Add(actions);
        host.Children.Add(confirm);

        var review = problems.Concat(unknown).ToArray();
        var clear = result.Checks.Where(check => check.EffectiveState == CheckState.Clear).OrderBy(check => check.Name, StringComparer.Ordinal);
        var information = result.Checks.Where(check => check.EffectiveState == CheckState.Information && check.Name != NativeCapabilityCheckName)
            .OrderBy(check => check.Name, StringComparer.Ordinal).ToArray();
        var rows = review.Take(MaximumTableRows).Concat(clear).Concat(information.Take(MaximumTableRows)).ToArray();
        if (rows.Length > 0) host.Children.Add(ResultsTable(result, rows));
        if (review.Length > MaximumTableRows)
            host.Children.Add(Body(LocalizedText.Format("Str_Report_MoreReviewItems", review.Length - MaximumTableRows), 12, new Thickness(0, 0, 0, 4), "MutedTextBrush"));
        if (information.Length > MaximumTableRows)
            host.Children.Add(Body(LocalizedText.Format("Str_Report_MoreInformation", information.Length - MaximumTableRows), 12, new Thickness(0, 0, 0, 4), "MutedTextBrush"));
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
            var owner = result.Checks.FirstOrDefault(check => check.EffectiveState == CheckState.Repairable && check.Repair == kind);
            var line = Body("•  " + LocalizedText.Format("Str_Results_FixLine", owner is null ? plan.Title : DisplayReportCheckName(owner.Name)), 13, new Thickness(0, 0, 0, 4));
            line.ToolTip = plan.Title + "\n\n" + plan.Effects;
            body.Children.Add(line);
        }
        body.Children.Add(Body(LocalizedText.Get("Str_Results_ConfirmNote"), 12, new Thickness(0, 6, 0, 10), "MutedTextBrush"));
        var row = new WrapPanel();
        var now = ResultsButton(LocalizedText.Get("Str_Results_FixNow"), "PrimaryButton");
        now.Margin = new Thickness(0, 0, 8, 0);
        now.Click += async (_, _) =>
        {
            now.IsEnabled = false;
            try { await RunFromReportAsync(result, autoRepair: true); }
            finally { now.IsEnabled = true; }
        };
        var cancel = ResultsButton(LocalizedText.Get("Str_Results_Cancel"), "OutlineButton");
        cancel.Click += (_, _) =>
        {
            confirm.Visibility = Visibility.Collapsed;
            actions.Visibility = Visibility.Visible;
        };
        row.Children.Add(now);
        row.Children.Add(cancel);
        body.Children.Add(row);
        confirm.Children.Add(AreaCard(body));
    }

    private const int MaximumTableRows = 12;

    // Every check the run made, one row each, in the family table look: a header strip and striped rows.
    // The state word carries the tone. The last column appears only when a row has a repair to name.
    private Grid ResultsTable(WorkflowResult result, IReadOnlyList<WorkflowCheck> checks)
    {
        bool repairs = checks.Any(check => check.EffectiveState == CheckState.Repairable && check.Repair is not null);
        var table = new Grid { Tag = "ResultsTable", Margin = new Thickness(0, 0, 0, 8) };
        table.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MinWidth = 96 });
        table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });
        table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.6, GridUnitType.Star) });
        if (repairs) table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) });

        table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var header = RowFace(table, 0, "TableHeaderBrush");
        header.BorderThickness = new Thickness(0, 0, 0, 1);
        header.SetResourceReference(Border.BorderBrushProperty, "HeaderLineBrush");
        string[] titles = ["Str_Results_ColumnStatus", "Str_Results_ColumnCheck", "Str_Results_ColumnResult", "Str_Report_NextStep"];
        for (int column = 0; column < table.ColumnDefinitions.Count; column++)
            Cell(table, 0, column, LocalizedText.Get(titles[column]), 11, "MutedTextBrush");

        for (int index = 0; index < checks.Count; index++)
        {
            var check = checks[index];
            int row = index + 1;
            table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowFace(table, row, index % 2 == 0 ? "TableRowBrush" : "GridRowAltBrush");
            (string state, string brush) = check.EffectiveState switch
            {
                CheckState.Repairable => (LocalizedText.Get("Str_Results_StateFix"), "DangerRed"),
                CheckState.Attention => (LocalizedText.Get("Str_Results_StateLook"), "WarnBrush"),
                CheckState.Unknown => (LocalizedText.Get("Str_Results_StateUnknown"), "MutedTextBrush"),
                CheckState.Clear => (LocalizedText.Choice(CheckState.Clear), "OkBrush"),
                _ => (LocalizedText.Choice(check.EffectiveState), "MutedTextBrush")
            };
            Cell(table, row, 0, state, 12, brush).TextWrapping = TextWrapping.NoWrap;
            Cell(table, row, 1, DisplayReportCheckName(check.Name), 12.5, "TextBrush").FontWeight = FontWeights.SemiBold;
            string detail = result.Kind is WorkflowKind.Profiles or WorkflowKind.BitLocker
                ? LocalizeBitLockerResultText(LocalizeProfileResultText(check.Detail))
                : result.Kind == WorkflowKind.AppPackages ? LocalizePackageReviewText(check.Detail) : check.Detail;
            Cell(table, row, 2, detail, 12.5, "TextBrush");
            if (repairs && check is { EffectiveState: CheckState.Repairable, Repair: { } repair })
            {
                var plan = Repairs.Plan(repair);
                Cell(table, row, 3, plan.Title, 12.5, "TextBrush").ToolTip = plan.Effects;
            }
        }
        return table;
    }

    private static Border RowFace(Grid table, int row, string brush)
    {
        var face = new Border();
        face.SetResourceReference(Border.BackgroundProperty, brush);
        Grid.SetRow(face, row);
        Grid.SetColumnSpan(face, table.ColumnDefinitions.Count);
        table.Children.Add(face);
        return face;
    }

    private static TextBlock Cell(Grid table, int row, int column, string text, double size, string brush)
    {
        var cell = Body(text, size, new Thickness(8, 6, 8, 6), brush);
        Grid.SetRow(cell, row);
        Grid.SetColumn(cell, column);
        table.Children.Add(cell);
        return cell;
    }

    private static Button ResultsButton(string text, string style)
    {
        var button = new Button { Content = text, HorizontalAlignment = HorizontalAlignment.Left };
        button.SetResourceReference(StyleProperty, style);
        return button;
    }

    // The exact repairs this result offers, from repairable checks and recipes that found a repair.
    private static RepairKind[] FixableRepairs(WorkflowResult result) =>
        [.. result.Checks.Where(check => check.EffectiveState == CheckState.Repairable && check.Repair is not null)
            .Select(check => check.Repair!.Value)
            .Concat(result.Recipes.Where(recipe => recipe.EffectiveOutcome == RecipeOutcome.RepairAvailable)
                .Select(recipe => recipe.Repair?.Kind ?? recipe.Check?.Repair ?? RecipeCatalog.All.FirstOrDefault(item => item.Id == recipe.RecipeId)?.Action)
                .Where(repair => repair is not null)
                .Select(repair => repair!.Value))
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
            : [.. fixes.Select(RepairWorkflow).Where(kind => kind is { } found && Workflows.SupportsRepair(found))
                .Select(kind => kind!.Value).Distinct()];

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
