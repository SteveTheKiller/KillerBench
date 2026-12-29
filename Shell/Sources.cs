using System.IO;
using System.Windows;
using System.Windows.Controls;
using KillerBench.Engine;

namespace KillerBench.Shell;

// The session's evidence: captured files, the reports of the checks and the reports of the pages, in one list.
public partial class MainWindow
{
    private readonly List<TextEvidence> sources = [];
    private sealed record WorkflowSourceIdentity(Guid Id);
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<TextEvidence, WorkflowSourceIdentity> workflowSourceIdentities = [];

    private double ConsoleSize => SizeSlider.Value;

    private void InitializeSources()
    {
        SidebarChrome.WireEdgeFades(SourcesList, SourceFadeTop, SourceFadeBottom);
        SizeSlider.Value = ReadNumber("ConsoleSize", 14, 12, 24);
    }

    private bool shellReady;
    partial void ShellReady() => shellReady = true;

    private void SaveDisplayPreferences()
    {
        if (!shellReady) return;
        Services.Preferences.Set("ConsoleSize", ConsoleSize.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    private void RegisterSource(TextEvidence item)
    {
        WorkflowSourceIdentity? identity = workflowSummaries.TryGetValue(item, out _) || pageReports.TryGetValue(item, out _)
            ? workflowSourceIdentities.GetValue(item, _ => new(Guid.NewGuid())) : null;
        int old = sources.FindIndex(source => identity is not null
            ? workflowSourceIdentities.TryGetValue(source, out var previous) && previous.Id == identity.Id
            : source.Source == item.Source && !workflowSourceIdentities.TryGetValue(source, out _));
        if (old >= 0) { sources.RemoveAt(old); SourcesList.Items.RemoveAt(old); }
        if (sources.Count >= (capture is null ? 12 : Capture.MaximumSources + 1))
        {
            int remove = sources.FindIndex(source => source.Source != "Synthetic demonstration");
            if (remove < 0) remove = 0;
            sources.RemoveAt(remove);
            SourcesList.Items.RemoveAt(remove);
            Report(Controls.LocalizedText.Get("Str_Ui_SourceRemoved"));
        }
        sources.Add(item);
        SourcesList.Items.Add(new ListBoxItem
        {
            Content = new TextBlock { Text = item.Source == "Synthetic demonstration" ? Controls.LocalizedText.Get("Str_Content_Load_sample") : Path.GetFileName(item.Source), TextTrimming = TextTrimming.CharacterEllipsis },
            ToolTip = identity is null ? item.Source : item.Source + "\nResult ID: " + identity.Id, Tag = item
        });
        SourcesList.SelectedIndex = sources.Count - 1;
        SessionLabel.Text = Controls.LocalizedText.Format("Str_Session_SourceCount", sources.Count);
        RefreshSessionHistory();
    }

    private void OnSourceSelected(object sender, SelectionChangedEventArgs e)
    {
        if (SourcesList.SelectedItem is not ListBoxItem { Tag: TextEvidence selected }) return;
        evidence = selected;
        ModeLabel.SetResourceReference(System.Windows.Controls.TextBlock.TextProperty,
            selected.Source == "Synthetic demonstration" ? "Str_Text_SAMPLE_MODE" : "Str_Mode_Imported");
        if (capture is not null && (selected.Source == "Windows Update capture" || capture.Sources.Any(s => ReferenceEquals(s.Evidence, selected))))
            ModeLabel.SetResourceReference(System.Windows.Controls.TextBlock.TextProperty, "Str_Mode_Imported");
        if (workflowSummaries.TryGetValue(selected, out var demoWorkflow) && demoWorkflow.Machine == DemoWorkflow.MachineName)
            ModeLabel.Text = Controls.LocalizedText.Get("Str_Mode_Ended");
        SearchBox.Clear();
        bool page = pageReports.TryGetValue(selected, out var pageReport);
        if (page) ModeLabel.Text = Controls.LocalizedText.Get("Str_Mode_Ended");
        else if (!workflowSummaries.TryGetValue(selected, out _)) ClearWorkflowReport();
        ShowEvidence();
        if (pageReport is not null) RenderPageReport(pageReport);
        if (lookups.TryGetValue(selected, out _)) ShowRawOutput();
        if (workflowSummaries.TryGetValue(selected, out var workflow))
        {
            if (workflowReportTitles.TryGetValue(selected, out var reportTitle)) RenderNamedWorkflowReport(workflow, reportTitle);
            else RenderWorkflowReport(workflow);
        }
        if (SourceDetails.Visibility == Visibility.Visible) SetDetailsOpen(true);
    }

    private void SetDetailsOpen(bool _) => DetailsPanel.Visibility = Visibility.Collapsed;
    private void OnSourceTab(object sender, RoutedEventArgs e)
    { RepairPanel.Visibility = Visibility.Collapsed; SourceDetails.Visibility = Visibility.Visible; DisplaySettings.Visibility = Visibility.Collapsed; FindingsPanel.Visibility = Visibility.Collapsed; }
    private void OnDisplayTab(object sender, RoutedEventArgs e)
    { RepairPanel.Visibility = Visibility.Collapsed; SourceDetails.Visibility = Visibility.Collapsed; DisplaySettings.Visibility = Visibility.Visible; FindingsPanel.Visibility = Visibility.Collapsed; }
}
