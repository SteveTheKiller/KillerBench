// The areas of a Linux computer, their pages and the tabs. Shell/CategoryNavigation.cs, CheckTabs.cs and WorkspaceNavigation.cs do this for Windows.
using System.ComponentModel;
using System.Windows.Input;
using KillerBench.Controls;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Symptoms;
using KillerBench.Engine.Core.Texts;
using KillerBench.Engine.Linux;
using KillerBench.Services;
using Avalonia.VisualTree;
using KillerFamily.Compat;

namespace KillerBench.Shell;

/// <summary>One part of the computer: its checks, and what they last came to.</summary>
/// <param name="id">The picture that stands for the area, on Home and in the lists.</param>
/// <param name="name">The engine's name for it.</param>
/// <param name="title">The window's name for it, one word as the sidebar has room for: a text's key, or a word of the engine.</param>
/// <param name="glyph">Its icon in the sidebar.</param>
public sealed class ToolCategory(string id, string name, string title, char glyph) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    /// <summary>Everything that shows this area reads it again.</summary>
    internal void Refresh() => PropertyChanged?.Invoke(this, new(""));

    public string Id => id;
    /// <summary>What the engine calls it.</summary>
    internal string Name => name;
    public string Title => title.StartsWith("Str_", StringComparison.Ordinal) ? LocalizedText.Get(title) : LocalizedText.Of(title);
    /// <summary>What it is about, in one sentence.</summary>
    public string Description => LocalizedText.Of(LinuxChecks.AboutArea(name));
    /// <summary>What a part of the machine says about itself on Home.</summary>
    public string Hint => Title + ": " + Description;
    public string Icon { get; } = glyph.ToString();
    public IReadOnlyList<BenchTool> Tools { get; } = [.. LinuxChecks.All.Where(check => check.Area == name).Select(check => new BenchTool(check.Id, check.Title) { About = check.About, Looks = check.Looks })];
    /// <summary>What a look at the whole area runs. The checks that take minutes run only when someone starts them by name.</summary>
    internal IReadOnlyList<LinuxCheck> Scan { get; } = [.. LinuxChecks.All.Where(check => check.Area == name && !check.Slow)];
    internal bool Has(LinuxCheck check) => check.Area == name;

    /// <summary>What its checks came to. Null until one of them ran.</summary>
    internal OverviewScore? Score { get; set; }
    public string Tone => (Score?.Tone ?? OverviewTone.NotChecked).ToString();
    public string Badge => Score is not { } score ? "" : score.NeedsAttention > 0 ? score.NeedsAttention.ToString(System.Globalization.CultureInfo.CurrentCulture)
        : score.Tone == OverviewTone.Incomplete ? "?" : "";
    public string EvidenceState => LocalizedText.Get(StateKey);
    internal string StateKey { get; set; } = "Str_Workspace_NotChecked";
    /// <summary>A check started from Home is running, so the part pulses.</summary>
    public bool IsRunning { get; internal set; }
    public bool IsDemo => App.DemoMode && Score is not null;
    public override string ToString() => Title;
}

/// <summary>One tab on the Tools page: the current area's own tab, or an opened check.</summary>
public sealed class CheckTab : INotifyPropertyChanged
{
    private readonly Func<string> title, icon;

    // A page has the glyph of the area that it stands in, the one in the sidebar.
    private CheckTab(string key, Func<string> title, Func<string>? icon = null) => (Key, this.title, this.icon) = (key, title, icon ?? (() => MainWindow.HomeOf(this).Icon));

    internal static CheckTab ForArea(Func<string> title, Func<string> icon) => new("area", title, icon) { IsArea = true };
    internal static CheckTab ForCheck(string key, LinuxCheck check) => new(key, () => check.Title) { Checks = [check], Home = check };
    internal static CheckTab ForProblem(string key, Symptom problem) => new(key, () => problem.Title) { Checks = LinuxSymptoms.Checks(problem.Id), Home = LinuxSymptoms.Checks(problem.Id)[0], Problem = problem };
    internal static CheckTab ForRepair(string key, LinuxRepair repair) => new(key, () => repair.Title) { Repair = repair, Home = LinuxChecks.Find(repair.Check) };
    internal const string FullScan = "scan";
    /// <summary>Everything that doesn't take minutes.</summary>
    internal static CheckTab ForFullScan() => new(FullScan, () => LocalizedText.Get("Str_Workflow_CommonProblems")) { Checks = [.. LinuxChecks.All.Where(check => !check.Slow)] };

    public string Key { get; }
    public bool IsArea { get; private init; }
    /// <summary>What Start check runs on this page. Null on an area's own tab, which only lists its checks, and for a repair, which has a look of its own.</summary>
    internal IReadOnlyList<LinuxCheck>? Checks { get; private init; }
    /// <summary>The check whose area the page stands in. A problem stands where its first check does, a repair where the check that offers it does. The full scan has none.</summary>
    internal LinuxCheck? Home { get; private init; }
    /// <summary>The repair that this page is about.</summary>
    internal LinuxRepair? Repair { get; private init; }
    /// <summary>The problem in a person's words that this page looks into.</summary>
    internal Symptom? Problem { get; private init; }
    public string Title => LocalizedText.Of(EnglishTitle);
    /// <summary>The same as the engine calls it, for a report that is saved. An area and the full scan have the window's own name.</summary>
    internal string EnglishTitle => title();
    public string Icon => icon();
    public string CloseName => LocalizedText.Get("Str_Content_Close") + ": " + Title;
    public string CloseHint => MainWindow.TabCloseHint;
    /// <summary>The tab was showing its report when it was left, so coming back shows the report again.</summary>
    internal bool ShowingReport { get; set; }

    public bool IsRunning
    {
        get;
        set { if (field == value) return; field = value; Raise(nameof(IsRunning)); }
    }

    internal void Refresh()
    {
        Raise(nameof(Title));
        Raise(nameof(Icon));
        Raise(nameof(CloseName));
        Raise(nameof(CloseHint));
    }

    private void Raise(string name) => PropertyChanged?.Invoke(this, new(name));

    public event PropertyChangedEventHandler? PropertyChanged;
}

public partial class MainWindow
{
    private static readonly ToolCategory[] ToolCategories =
    [
        new("Updates", "Packages and updates", "Str_Category_Updates", '\uE895'),
        new("Repair", "Services and startup", "Services", '\uE90F'),
        new("Storage", "Storage", "Str_Category_Storage", '\uEDA2'),
        new("Startup", "Starting up", "Str_Category_Startup", '\uE7E8'),
        new("Network", "Network and clock", "Str_Category_Network", '\uE968'),
        new("Devices", "Devices", "Str_Category_Devices", '\uE772'),
        new("Diagnostics", "System health and signing in", "Str_Category_Diagnostics", '\uE9D9'),
    ];

    private bool synchronizingNavigation;
    private ToolCategory? homeScanPart;

    private ToolCategory? CurrentArea => CategoryList.SelectedItem as ToolCategory;
    private static ToolCategory AreaOf(LinuxCheck check) => ToolCategories.Single(area => area.Has(check));
    /// <summary>The area that a page stands in. The full scan looks at everything and stands in Diagnostics, as on Windows.</summary>
    internal static ToolCategory HomeOf(CheckTab tab) => tab.Home is { } home ? AreaOf(home) : ToolCategories.Single(area => area.Id == "Diagnostics");

    private void InitializeNavigation()
    {
        CategoryList.ContainerPrepared += (_, e) => e.Container.ClipToBounds = false;  // the open tab's shadow and curves reach over its edge, as in WPF
        CategoryList.ItemsSource = ToolCategories;
        CategoryList.SelectedIndex = 0;
        ShowCurrentArea();
    }

    private void InitializeWorkspace()
    {
        SystemAreas.ContainerPrepared += (_, e) =>
        {
            MachineMapPanel.SetPart(e.Container, ToolCategories[e.Index].Id);
            e.Container.ClipToBounds = false;  // its glow, badge and tag reach over its edge, as they may in WPF
            ShowPartState(ToolCategories[e.Index]);
        };
        foreach (var area in ToolCategories) area.PropertyChanged += (_, _) => ShowPartState(area);
        CheckTabs.ContainerPrepared += (_, e) =>
        {
            e.Container.ClipToBounds = false;  // the open tab's shadow reaches over its edge
            ShowTabState(e.Container);
        };
        SystemAreas.PreviewMouseLeftButtonDown += OnMachinePartDown;
        SystemAreas.ItemsSource = ToolCategories;
        SystemAreas.SelectedIndex = 0;
        OverviewScroll.LayoutUpdated += (_, _) => FitSystemMap();
        RefreshSessionHistory();
    }

    /// <summary>The area's own tab has its icon and can't be closed, and a running check's title has the accent color.</summary>
    private void ShowTabState(Avalonia.Controls.Control? row)
    {
        if (row?.DataContext is not CheckTab tab) return;
        row.Classes.Set("v-Area", tab.IsArea);
        row.Classes.Set("v-Running", tab.IsRunning);
    }

    /// <summary>Gives a part of the machine the look of its result: color, badge, demo tag, and a pulse while its check runs.
    /// Windows does this with triggers in the row's style.</summary>
    private void ShowPartState(ToolCategory area)
    {
        if (SystemAreas.ContainerFromItem(area) is not ListBoxItem part) return;
        Avalonia.Automation.AutomationProperties.SetHelpText(part, area.Description);
        Wpf.SetSwitch(part, area.Tone);
        part.Classes.Set("v-Running", area.IsRunning);
        part.Classes.Set("demo", area.IsDemo);
        part.ApplyTemplate();
        if (part.GetVisualDescendants().OfType<Avalonia.Controls.Border>().FirstOrDefault(border => border.Name == "PartGlow") is not { } glow) return;
        if (area.IsRunning && Anim.Enabled)
            glow.BeginAnimation(OpacityProperty, new DoubleAnimation(.25, .9, TimeSpan.FromSeconds(.7)) { AutoReverse = true, RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever });
        else
        {
            glow.BeginAnimation(OpacityProperty, null);
            glow.ClearValue(OpacityProperty);
        }
    }

    private void OnCategorySelected(object? sender, SelectionChangedEventArgs e)
    {
        if (synchronizingNavigation || CurrentArea is null) return;
        ShowCurrentArea();
        SelectAreaTab();
        if (!workflowOutputActive && readCancellation is null) SetOutputOpen(false);
        OpenSelectedAreaFromSidebar();
    }

    /// <summary>Marks an area in the sidebar without opening its page.</summary>
    private void MarkArea(ToolCategory area)
    {
        if (ReferenceEquals(CurrentArea, area)) return;
        synchronizingNavigation = true;
        try { CategoryList.SelectedItem = area; }
        finally { synchronizingNavigation = false; }
        ShowCurrentArea();
        areaTab?.Refresh();
    }

    /// <summary>The page's head and what the area lists.</summary>
    private void ShowCurrentArea()
    {
        if (CurrentArea is not { } area) return;
        ToolArt.Id = area.Id;
        ShowPageHeading();
        if (CheckTabs.SelectedItem is CheckTab { IsArea: true }) ShowTabMore();
    }

    /// <summary>A check or a problem is the heading of its own page, with its area under it. On the area's own tab the area is the heading.</summary>
    private void ShowPageHeading()
    {
        if (CurrentArea is not { } area) return;
        var page = CheckTabs.SelectedItem is CheckTab { IsArea: false } tab ? tab : null;
        CategoryTitle.Text = page?.Title ?? area.Title;
        CategoryDescription.Text = page is null ? area.Description : area.Title;
    }

    private void OpenCheck(BenchTool tool)
    {
        if (LinuxChecks.Find(tool.Id) is { } check) OpenPage(CheckKey + check.Id, key => CheckTab.ForCheck(key, check));
    }

    /// <summary>What a page says before its check runs: which checks it starts, by area.</summary>
    private void BuildCheckPage(CheckTab tab)
    {
        PageBody.Children.Clear();
        if (tab.IsArea) return;
        ShowTabMore();
        if (tab.Repair is { } repair) BuildRepairPage(repair);
        if (tab.Checks is not { } checks) return;
        if (tab.Problem is { } problem)
        {
            PageBody.Children.Add(Body(LocalizedText.Of(problem.Description), 13, new Thickness(0, 0, 0, 14)));
            PageBody.Children.Add(Heading(LocalizedText.Get("Str_Problem_Checked"), 13));
            PageBody.Children.Add(Facts(checks.Select(step => (LocalizedText.Of(step.Title), LocalizedText.Of(step.About)))));
            if (problem.Guidance.Length == 0) return;
            PageBody.Children.Add(Heading(LocalizedText.Get("Str_Problem_Otherwise"), 13));
            PageBody.Children.Add(Body(LocalizedText.Of(problem.Guidance), 13, new Thickness(0, 0, 0, 4)));
            return;
        }
        if (checks is [var only]) { PageBody.Children.Add(Body(LocalizedText.Of(only.About), 13, new Thickness(0, 0, 0, 4))); return; }
        PageBody.Children.Add(Heading(LocalizedText.Get("Str_Problem_Checked"), 13));
        PageBody.Children.Add(Facts(ToolCategories.Where(area => checks.Any(area.Has)).Select(area => (area.Title, LocalizedText.Of((Phrase)$"{Wording.List(checks.Where(area.Has).Select(check => Phrase.From(check.Title)))}")))));
    }

    private void OnCheckTabSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.RemovedItems.Count > 0 && e.RemovedItems[0] is CheckTab { IsArea: false } left && checkTabs.Contains(left))
            left.ShowingReport = OnToolsPage && TerminalPanel.Visibility == Visibility.Visible && !workflowOutputActive;
        if (CheckTabs.SelectedItem is not CheckTab tab)
        {
            // Ctrl+click clears a list's selection. The row always has an active tab, so it goes back.
            CheckTabs.SelectedItem = e.RemovedItems.Count > 0 && e.RemovedItems[0] is CheckTab was && checkTabs.Contains(was) ? was : areaTab;
            return;
        }
        bool idle = OnToolsPage && !workflowOutputActive && readCancellation is null;
        AreaCheckScroll.Visibility = tab.IsArea ? Visibility.Visible : Visibility.Collapsed;
        PageScroll.Visibility = tab.IsArea ? Visibility.Collapsed : Visibility.Visible;
        ToolScroll.Visibility = Visibility.Collapsed;
        if (!tab.IsArea)
        {
            MarkArea(HomeOf(tab));
            BuildCheckPage(tab);
        }
        else ShowTabMore();
        ShowPageHeading();
        RefreshCheckActions();
        if (e.AddedItems.Count > 0) { AreaCheckScroll.ScrollToTop(); PageScroll.ScrollToTop(); }
        if (idle && !(tab.ShowingReport && OpenTabReport(tab))) SetOutputOpen(false);
        RefreshCheckResultsButton();
        ShowOpenTab();
    }

    // The area tab only lists checks, so it has nothing to start. Stop stays up there while a run is on.
    private void RefreshCheckActions()
    {
        bool idle = CheckTabs.SelectedItem is not CheckTab { IsArea: false };
        MainGo.Visibility = idle ? Visibility.Collapsed : Visibility.Visible;
        CancelButton.Visibility = idle && !CancelButton.IsEnabled ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnWorkspaceSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (WorkspaceNavigation?.SelectedItem is not ListBoxItem { Tag: string page } || OverviewPage is null) return;
        RefreshWorkspaceToolbarSelection();
        RefreshPageVisibility();
        if (page == "Overview") ShowAreaEvidence();
        else SetOutputView();
        if (page == "History")
        {
            _ = ShowOpenRepairsAsync();
            _ = ReadSavedReportsAsync();   // SavedReports.Linux.cs
        }
        // A page switch always lands on the page; details swap in only when something on it is chosen.
        SetOutputOpen(false);
    }

    private void OnReviewArea(object? sender, RoutedEventArgs e)
    {
        if (SystemAreas.SelectedItem is not ToolCategory area) return;
        CategoryList.SelectedItem = area;
        SelectAreaTab();
        ShowToolsWorkspace();
    }

    private void SetAreaEvidenceMode(bool area)
    {
        AreaEvidencePanel.Visibility = AreaHeaderBlock.Visibility = ReviewAreaButton.Visibility = area ? Visibility.Visible : Visibility.Collapsed;
        EvidenceTitle.Visibility = ExportReportButton.Visibility = OutputViewButtons.Visibility = CoverageLabel.Visibility = area ? Visibility.Collapsed : Visibility.Visible;
        OutputViewButtons.IsEnabled = ExportReportButton.IsEnabled = !area;
        SearchBox.IsEnabled = !area && !workflowOutputActive;
    }
}
