using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KillerBench.Controls;
using KillerBench.Engine;

namespace KillerBench.Shell;

public partial class MainWindow
{
    private TextEvidence? areaSummarySource;

    private void BuildAreaSummary(ToolCategory area, TextEvidence? source, WorkflowResult? result)
    {
        areaSummarySource = source;
        // The sidebar marks the area whose summary is open, so the Tools page behind it follows too.
        if (!workflowOutputActive && readCancellation is null)
        {
            browsingArea = true;
            try { MainWorkflow.SelectedItem = WorkflowCatalog.All.Single(w => w.Kind == area.Tools[0]); }
            finally { browsingArea = false; }
        }
        AreaTitle.Text = area.Title;
        SelectedAreaArt.Id = area.Id;
        AreaDescription.Text = area.Description;
        AreaReviewCards.Children.Clear();
        AreaCoverageChart.Children.Clear();
        AreaCoverageChart.ColumnDefinitions.Clear();
        AreaStateChart.Children.Clear();
        AreaStateChart.ColumnDefinitions.Clear();
        AreaStateLegend.Children.Clear();
        AreaMetricChart.Children.Clear();
        AreaMetricChart.Visibility = Visibility.Collapsed;
        bool recorded = source is not null && result is not null;
        AreaCoverageChart.Visibility = AreaDetailActions.Visibility = recorded ? Visibility.Visible : Visibility.Collapsed;
        AreaStateChart.Visibility = AreaStateLegend.Visibility = recorded ? Visibility.Visible : Visibility.Collapsed;
        AreaBeforeCheck.Visibility = recorded ? Visibility.Collapsed : Visibility.Visible;
        AreaSectionTitle.SetResourceReference(TextBlock.TextProperty, recorded ? "Str_Area_ReviewNext" : "Str_Area_ChooseChecks");
        if (recorded)
        {
            string provenance = historicalWorkflows.TryGetValue(source!, out _) ? "Str_Mode_Historical"
                : result!.Machine == DemoWorkflow.MachineName ? "Str_Mode_DemoDiagnosis" : "Str_Session_ReadableReport";
            AreaState.Text = LocalizedText.Get(provenance) + ", " + result!.StartedUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);
            // Same numbers as the Overview gauge, so the two panes never disagree about one result.
            var score = OverviewScore.From([result]);
            AddAreaCoverage("Str_Report_Checked", score.Ran, score.Total, 0);
            AddAreaCoverage("Str_Report_NeedsReview", score.NeedsAttention, score.Total, 1);
            AddAreaCoverage("Str_Report_Incomplete", score.Unknown, score.Total, 2);
            BuildAreaStateChart(score);
            BuildAreaMetricChart(result.Checks);
            var problems = result.Checks.Where(check => check.EffectiveState is CheckState.Attention or CheckState.Repairable or CheckState.Unknown)
                .OrderBy(check => ReviewPriority(check.EffectiveState)).ToArray();
            foreach (var check in problems.Take(2))
            {
                var content = new StackPanel();
                var title = Body(DisplayReportCheckName(check.Name), 15, new Thickness(0, 0, 0, 6));
                title.FontWeight = FontWeights.SemiBold;
                content.Children.Add(title);
                content.Children.Add(Body(LocalizedText.Choice(check.EffectiveState), 11, new Thickness(0, 0, 0, 8), "PrimaryBrush"));
                string detail = result.Kind is WorkflowKind.Profiles or WorkflowKind.BitLocker
                    ? LocalizeBitLockerResultText(LocalizeProfileResultText(check.Detail))
                    : result.Kind == WorkflowKind.AppPackages ? LocalizePackageReviewText(check.Detail) : check.Detail;
                var text = Body(detail, 12, new Thickness(0));
                text.MaxHeight = 64;
                text.TextTrimming = TextTrimming.CharacterEllipsis;
                text.ToolTip = detail;
                content.Children.Add(text);
                AreaReviewCards.Children.Add(AreaCard(content));
            }
            if (problems.Length == 0)
                AreaReviewCards.Children.Add(AreaCard(Body(NextAction(result), 13, new Thickness(0))));
            if (problems.Length > 2)
                AreaReviewCards.Children.Add(Body(LocalizedText.Format("Str_Report_MoreReviewItems", problems.Length - 2), 12, new Thickness(0, 0, 0, 8), "MutedTextBrush"));
        }
        else
        {
            AreaState.SetResourceReference(TextBlock.TextProperty, "Str_Workspace_NotChecked");
            IEnumerable<WorkflowKind> choices = area.Tools.Take(3);
            foreach (var kind in choices)
            {
                // A 38px button per check, with a chevron that points to the check on the area page.
                var button = new Button
                {
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Padding = new Thickness(12, 0, 12, 0),
                    MinHeight = 38,
                    ToolTip = LocalizedText.Get("Str_Area_ChooseChecks")
                };
                var row = new DockPanel();
                var chevron = new TextBlock { Text = "", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 11, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
                SideArrow.SetGlyph(chevron, chevron.Text);
                chevron.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
                DockPanel.SetDock(chevron, Dock.Right);
                row.Children.Add(chevron);
                var name = Body(LocalizedText.Workflow(kind), 13, new Thickness(0));
                name.FontWeight = FontWeights.SemiBold;
                name.VerticalAlignment = VerticalAlignment.Center;
                row.Children.Add(name);
                button.Content = row;
                button.SetResourceReference(StyleProperty, "AreaChoiceButton");
                button.SetResourceReference(FontFamilyProperty, "UiFont");
                System.Windows.Automation.AutomationProperties.SetName(button, LocalizedText.Workflow(kind));
                button.Click += (_, _) => OpenAreaTool(kind);
                AreaReviewCards.Children.Add(AreaCard(button, new Thickness(0), 6));
            }
        }
        SetAreaEvidenceMode(true);
        ReportPane.Visibility = ConsolePane.Visibility = StartGuide.Visibility = ConsoleSearchPanel.Visibility = Visibility.Collapsed;
        SetOutputOpen(true);
    }

    private void BuildAreaMetricChart(IEnumerable<WorkflowCheck> checks) => FillMetricChart(AreaMetricChart, checks);

    // Used-space bars drawn only from typed metrics a check measured; nothing is parsed out of Detail text.
    private static void FillMetricChart(StackPanel host, IEnumerable<WorkflowCheck> checks)
    {
        host.Children.Clear();
        foreach (var (check, metric) in checks.Where(check => check.EffectiveState != CheckState.Unknown)
                     .SelectMany(check => (check.Metrics ?? []).Select(metric => (check, metric)))
                     .Where(pair => pair.metric.Unit == MetricUnit.Bytes && pair.metric.Maximum > 0 &&
                         pair.metric.Value >= 0 && pair.metric.Value <= pair.metric.Maximum)
                     .Take(6))
        {
            string text = LocalizedText.Format("Str_Area_SpaceUsed", metric.Label.TrimEnd(':'),FormatBytes(metric.Value), FormatBytes(metric.Maximum));
            var row = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            System.Windows.Automation.AutomationProperties.SetName(row, text);
            row.Children.Add(Body(text, 12, new Thickness(0, 0, 0, 4), "TextBrush"));
            double fraction = metric.Value / metric.Maximum;
            var bar = new Grid { Height = 10 };
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(fraction, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - fraction, GridUnitType.Star) });
            var track = new Border { Opacity = .18, CornerRadius = new CornerRadius(3) };
            track.SetResourceReference(Border.BackgroundProperty, "MutedTextBrush");
            Grid.SetColumnSpan(track, 2);
            bar.Children.Add(track);
            var fill = new Border { CornerRadius = new CornerRadius(3) };
            fill.SetResourceReference(Border.BackgroundProperty, check.EffectiveState switch
            {
                CheckState.Repairable => "DangerRed",
                CheckState.Attention => "WarnBrush",
                _ => "OkBrush",
            });
            bar.Children.Add(fill);
            row.Children.Add(bar);
            host.Children.Add(row);
        }
        host.Visibility = host.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static string FormatBytes(double bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB", "PB"];
        int unit = 0;
        // Binary units with Explorer's labels, so the bar reads the same as the drive's Properties page.
        while (bytes >= 1024 && unit < units.Length - 1) { bytes /= 1024; unit++; }
        return bytes.ToString(bytes >= 100 || unit == 0 ? "N0" : "N1", CultureInfo.CurrentCulture) + " " + units[unit];
    }

    private void OpenAreaTool(WorkflowKind kind)
    {
        if (!CanSearchWorkspace) return;
        MainAutoRepair.IsChecked = false;
        ShowToolsWorkspace();
        OpenCheck(kind);
        SynchronizeNavigation();
        CategoryWorkflow.Focus();
    }

    private void OnAreaOpenReport(object sender, RoutedEventArgs e)
    {
        if (!CanSearchWorkspace || areaSummarySource is not { } source || !sources.Contains(source) ||
            !workflowSummaries.TryGetValue(source, out var result)) return;
        evidence = source;
        ShowEvidence();
        if (workflowReportTitles.TryGetValue(source, out var title)) RenderNamedWorkflowReport(result, title);
        else RenderWorkflowReport(result);
        SetAreaEvidenceMode(false);
        if (sender is Button { Tag: "raw" }) ShowRawOutput();
        else { rawView = false; SetOutputView(); }
    }
}
