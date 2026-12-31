using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using KillerBench.Controls;
using KillerBench.Engine;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Symptoms;
using KillerBench.Engine.Evidence;
using KillerBench.Engine.Windows;
using KillerBench.Engine.Workflows;
using KillerBench.Services;

namespace KillerBench.Shell;

/// <summary>One tab on the Tools page: the current area's own tab, an opened check, or a page of its own for a problem or a repair.</summary>
internal sealed class CheckTab : INotifyPropertyChanged
{
    private readonly Func<string> title, icon;

    // A page has the glyph of the area that it stands in, the one in the sidebar.
    private CheckTab(string key, Func<string> title, Func<string>? icon = null) => (Key, this.title, this.icon) =
        (key, title, icon ?? (() => Workflow is { } check ? MainWindow.AreaIcon(check.Kind) : PageArea is { } area ? MainWindow.AreaIcon(area) : string.Empty));

    public static CheckTab ForArea(Func<string> title, Func<string> icon) => new("area", title, icon) { IsArea = true };
    public static CheckTab ForCheck(WorkflowDefinition workflow) => new("check " + workflow.Key, () => LocalizedText.Workflow(workflow.Kind)) { Workflow = workflow };
    public static CheckTab ForProblem(string key, Symptom problem) => new(key, () => LocalizedText.Of(problem.Title)) { Problem = problem, PageArea = WindowsBench.AreaOf(problem) };

    public static CheckTab ForRepair(string key, BenchTool repair) => new(key, () => LocalizedText.Of(repair.Title)) { Repair = repair, PageArea = WindowsBench.List.AreaOf(repair.Id).Id };

    /// <summary>Names the tab, so that a report finds its way back to it.</summary>
    public string Key { get; }
    public bool IsArea { get; private init; }
    public WorkflowDefinition? Workflow { get; private init; }
    public Symptom? Problem { get; private init; }
    public BenchTool? Repair { get; private init; }
    /// <summary>The area a page stands in. Null for the area's own tab and for a check, whose area is known by its workflow.</summary>
    public string? PageArea { get; private init; }
    public string Title => title();
    public string Icon => icon();
    public string CloseName => LocalizedText.Get("Str_Content_Close") + ": " + Title;
    public string CloseHint => MainWindow.TabCloseHint;

    private bool isRunning;
    public bool IsRunning
    {
        get => isRunning;
        set { if (isRunning == value) return; isRunning = value; Raise(nameof(IsRunning)); }
    }

    /// <summary>The tab was showing its report when it was left, so coming back shows the report again.</summary>
    public bool ShowingReport { get; set; }

    public void Refresh()
    {
        Raise(nameof(Title));
        Raise(nameof(Icon));
        Raise(nameof(CloseName));
        Raise(nameof(CloseHint));
    }

    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public event PropertyChangedEventHandler? PropertyChanged;
}

// The Tools page is a row of tabs over one page. The first tab is the current area's: it lists the area's checks.
// Opening a check (its button there, search, a report's handoff, or a Home run) gives it a tab of its own, and the
// tabs stay open across areas, so WMI, Windows Update and Cleanup can sit side by side. The active tab is the check
// MainWorkflow holds, which is the check Start check runs, or a page of its own such as a problem, which Start check
// then runs instead. A run's report swaps in under its tab.
public partial class MainWindow
{
    // Set while a tab click moves MainWorkflow, so the change is not taken for a new check being opened.
    private bool switchingCheckTab;
    // Set while browsing (an area in the sidebar, a Home area summary) moves MainWorkflow to the area's first check.
    private bool browsingArea;

    private ToolCategory? CurrentArea => CategoryList.SelectedItem as ToolCategory;

    /// <summary>Keeps the active tab on the check MainWorkflow holds: browsing lands on the area's tab, and any other
    /// change of check opens that check's tab or brings its open tab forward.</summary>
    private void SyncCheckTabToWorkflow()
    {
        if (areaTab is null) return;
        // The area follows the check, including when a tab from another area is chosen, so its tab is renamed first.
        areaTab.Refresh();
        if (switchingCheckTab) return;
        if (browsingArea || MainWorkflow.SelectedItem is not WorkflowDefinition workflow) SelectAreaTab();
        else OpenCheckTab(workflow);
    }

    private void OpenCheckTab(WorkflowDefinition workflow)
    {
        var tab = checkTabs.FirstOrDefault(open => open.Workflow?.Kind == workflow.Kind);
        if (tab is null)
        {
            tab = CheckTab.ForCheck(workflow);
            checkTabs.Add(tab);
        }
        CheckTabs.SelectedItem = tab;
    }

    /// <summary>Opens a check on purpose. The tab is opened directly, since an area's first check can already be the
    /// one MainWorkflow holds, and then no change is raised to open it.</summary>
    private void OpenCheck(WorkflowKind kind)
    {
        var workflow = WorkflowCatalog.All.Single(item => item.Kind == kind);
        MainWorkflow.SelectedItem = workflow;
        OpenCheckTab(workflow);
    }

    private void OnCheckTabSelected(object sender, SelectionChangedEventArgs e)
    {
        // A tab left while its report was showing gets the report back when it is chosen again.
        if (e.RemovedItems.Count > 0 && e.RemovedItems[0] is CheckTab { IsArea: false } left && checkTabs.Contains(left))
            left.ShowingReport = OnToolsPage && TerminalPanel.Visibility == Visibility.Visible && !workflowOutputActive;
        if (CheckTabs.SelectedItem is not CheckTab tab)
        {
            // Ctrl+click clears a list's selection. The row always has an active tab, so it goes back.
            CheckTabs.SelectedItem = e.RemovedItems.Count > 0 && e.RemovedItems[0] is CheckTab was && checkTabs.Contains(was) ? was : areaTab;
            return;
        }
        bool idle = OnToolsPage && !workflowOutputActive && readCancellation is null;
        switchingCheckTab = true;
        try
        {
            AreaCheckScroll.Visibility = tab.IsArea ? Visibility.Visible : Visibility.Collapsed;
            ToolScroll.Visibility = tab.Workflow is null ? Visibility.Collapsed : Visibility.Visible;
            PageScroll.Visibility = tab.PageArea is null ? Visibility.Collapsed : Visibility.Visible;
            RefreshCheckActions();
            if (tab.Workflow is { } workflow && !Equals(MainWorkflow.SelectedItem, workflow))
            {
                MainAutoRepair.IsChecked = false;
                MainWorkflow.SelectedItem = workflow;
            }
            if (tab.PageArea is { } area)
            {
                MainAutoRepair.IsChecked = false;
                // The area is the one of the check MainWorkflow holds, so it moves to the page's area with that area's first check.
                if (CurrentArea?.Id != area)
                    MainWorkflow.SelectedItem = WorkflowCatalog.All.Single(check => check.Kind == ToolCategories.Single(category => category.Id == area).Tools[0]);
            }
            BuildPage(tab);
            if (e.AddedItems.Count > 0) { ToolScroll.ScrollToTop(); AreaCheckScroll.ScrollToTop(); PageScroll.ScrollToTop(); }
            if (idle && !(tab.ShowingReport && OpenTabReport(tab))) SetOutputOpen(false);
        }
        finally { switchingCheckTab = false; }
        ShowPageHeading();
        RefreshCheckResultsButton();
        ShowOpenTab();
    }

    private void BuildPage(CheckTab tab)
    {
        if (tab.Problem is { } problem) BuildProblemPage(problem);
        else if (tab.Repair is { } repair) BuildRepairPage(repair);
        else if (tab.Workflow is { } check) BuildCheckPage(check);
        ShowTabMore();
    }

    /// <summary>What a check says before it runs. Its options stand between the two parts.</summary>
    private void BuildCheckPage(WorkflowDefinition check)
    {
        CheckAbout.Text = LocalizedText.Of(WindowsBench.List.Find(check.Key)?.About ?? "");
        CheckFixes.Children.Clear();
        (string Title, string About)[] fixes = [.. FixesOf(check)];
        if (fixes.Length == 0) return;
        var heading = Heading(LocalizedText.Get("Str_More_CanFix"), 13);
        heading.Margin = new Thickness(0, 14, 0, 5);
        CheckFixes.Children.Add(heading);
        CheckFixes.Children.Add(Facts(fixes));
    }

    /// <summary>What a check can repair. The full scan has the repairs of nearly every check, and it runs none of them.</summary>
    private static IEnumerable<(string Title, string About)> FixesOf(WorkflowDefinition check) =>
        check.Kind == WorkflowKind.CommonProblems ? [] : RecipeCatalog.ForWorkflow(check.Kind).Select(recipe => Repairs.InShort(recipe.Action)).OfType<(string Title, string About)>().Select(fix => (LocalizedText.Of(fix.Title), LocalizedText.Of(fix.About)));

    /// <summary>The area tab only lists checks, so it has nothing to start, and neither has a problem that comes with nothing but
    /// advice. Stop stays up there while a run is on.</summary>
    private void RefreshCheckActions()
    {
        bool idle = CheckTabs.SelectedItem is CheckTab { IsArea: true } || CheckTabs.SelectedItem is CheckTab { Problem: { } problem } && !CanLook(problem);
        MainGo.Visibility = idle ? Visibility.Collapsed : Visibility.Visible;
        CancelButton.Visibility = idle && !CancelButton.IsEnabled ? Visibility.Collapsed : Visibility.Visible;
    }

    private void MarkRunningCheckTab(bool running)
    {
        if (areaTab is null) return;
        if (runningCheckTab is not null) runningCheckTab.IsRunning = false;
        runningCheckTab = !running ? null : runningPage ?? (MainWorkflow.SelectedItem is WorkflowDefinition workflow
            ? checkTabs.FirstOrDefault(tab => tab.Workflow?.Kind == workflow.Kind) : null);
        if (runningCheckTab is not null) runningCheckTab.IsRunning = true;
        // The report is registered just after the run ends, so the report button looks once that has happened.
        if (!running) Dispatcher.BeginInvoke(new Action(RefreshCheckResultsButton), System.Windows.Threading.DispatcherPriority.Background);
    }

    private TextEvidence? LatestCheckSource(WorkflowKind kind) =>
        sources.LastOrDefault(source => workflowSummaries.TryGetValue(source, out var result) && result.Kind == kind);

    private void RefreshCheckResultsButton()
    {
        if (CheckResultsButton is null) return;
        bool available = CheckTabs.SelectedItem is CheckTab tab && (tab.Workflow is { } workflow ? LatestCheckSource(workflow.Kind) : LatestPageSource(tab.Key)) is not null;
        CheckResultsButton.Visibility = available ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnCheckResults(object sender, RoutedEventArgs e)
    {
        if (CheckTabs.SelectedItem is CheckTab tab) OpenTabReport(tab);
    }

    private bool OpenTabReport(CheckTab tab) => tab.Workflow is { } workflow ? OpenCheckReport(workflow.Kind) : OpenPageReport(tab.Key);

    /// <summary>Shows the check's last report this session, as the area summary does for an area.</summary>
    private bool OpenCheckReport(WorkflowKind kind)
    {
        var source = LatestCheckSource(kind);
        if (source is null || !workflowSummaries.TryGetValue(source, out var result)) return false;
        int sourceIndex = sources.IndexOf(source);
        if (SourcesList.SelectedIndex == sourceIndex)
        {
            evidence = source;
            ShowEvidence();
        }
        else SourcesList.SelectedIndex = sourceIndex;
        AreaEvidencePanel.Visibility = Visibility.Collapsed;
        if (workflowReportTitles.TryGetValue(source, out var title)) RenderNamedWorkflowReport(result, title);
        else RenderWorkflowReport(result);
        SetOutputView();
        return true;
    }
}
