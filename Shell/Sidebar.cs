using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using KillerBench.Controls;

namespace KillerBench.Shell;

// One left column of side tabs drives every page: Home, one tab per area, History. WorkspaceNavigation stays the page model.
public partial class MainWindow
{
    // The tabs cross the 8px gap and cover the page's 1px left line, so the column is 9px wider than it was as a list.
    private const double SidebarFullWidth = 175;
    private const double SidebarIconWidth = 53;
    private bool sidebarCompact;
    private bool tabRepaintQueued;

    private void InitializeSidebar()
    {
        // The label-mode menu that used to sit on the tab bar now belongs to the sidebar it styles.
        WorkspaceNavigation.ContextMenu = null;
        LeftPanel.ContextMenu = ToolbarMenu;
        Controls.FlyoutPlacement.CloseOnSecondRightClick(LeftPanel);
        SizeChanged += (_, _) => RefreshSidebarWidth();
        CategoryList.SelectionChanged += (_, _) => RefreshSidebarSelection();
        // A language change rebuilds the area tabs, and the new ones have to be told which is open.
        CategoryList.ItemContainerGenerator.StatusChanged += (_, _) => RefreshSidebarSelection();
        CategoryList.AreaChosen += () => { ShowToolsWorkspace(); SelectAreaTab(); };
        // A theme's picture runs from the page into its open tab, and is repainted for a new size but not for a new
        // place. The tabs move without changing size when the sidebar's height changes or the areas scroll.
        LeftPanel.SizeChanged += (_, _) => RepaintMovedTabs();
        ActivityPanel.SizeChanged += (_, _) => FitRailSpacer();
        CategoryList.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((_, e) => { if (e.VerticalChange != 0) RepaintMovedTabs(); }));
        RefreshSidebarWidth();
        RefreshSidebarSelection();
    }

    // Once for any number of moves, after layout has placed the tabs. A part that did not move keeps its picture.
    private void RepaintMovedTabs()
    {
        if (tabRepaintQueued || TryFindResource("ThemeMotif") is not true) return;
        tabRepaintQueued = true;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () =>
        {
            tabRepaintQueued = false;
            ThemeMotif.Retune();
        });
    }

    private void OnSidebarHome(object sender, RoutedEventArgs e) => SelectPage("Overview");

    private void OnSidebarHistory(object sender, RoutedEventArgs e) => SelectPage("History");

    private void SelectPage(string tag)
    {
        if (!WorkspaceNavigation.IsEnabled) return;
        var item = WorkspaceNavigation.Items.OfType<ListBoxItem>().Single(candidate => Equals(candidate.Tag, tag));
        if (ReferenceEquals(WorkspaceNavigation.SelectedItem, item)) SetOutputOpen(false);
        else WorkspaceNavigation.SelectedItem = item;
    }

    // A click on an area row always opens that area, including the one that is already selected.
    private void OnSidebarAreaClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source ||
            ItemsControl.ContainerFromElement(CategoryList, source) is not ListBoxItem) return;
        if (!CategoryList.IsEnabled) return;
        // Clicking an area always shows its own tab, also when that area was already the current one. The tab that is left
        // comes first, because it only remembers a report that is still showing.
        SelectAreaTab();
        ShowToolsWorkspace();
    }

    // Keyboard selection in the area list opens the area too; programmatic syncs do not move the page.
    private void OpenSelectedAreaFromSidebar()
    {
        if (IsLoaded && CategoryList.IsKeyboardFocusWithin && !synchronizingNavigation) ShowToolsWorkspace();
    }

    // Exactly one sidebar tab is open: Home, the current area, or History.
    private void RefreshSidebarSelection()
    {
        if (SidebarHome is null || CategoryList is null || SidebarHistory is null) return;
        string page = WorkspaceNavigation.SelectedItem is ListBoxItem { Tag: string tag } ? tag : "Overview";
        // An open area summary belongs to its area, not to Home.
        bool areaSummary = AreaEvidencePanel?.Visibility == Visibility.Visible && TerminalPanel?.Visibility == Visibility.Visible;
        bool area = page == "Tools" || areaSummary;
        CategoryList.Tag = area ? "active" : null;
        SideTabFace.Mark([SidebarHome], page == "Overview" && !area ? SidebarHome : null, atTop: true);
        SideTabFace.Mark([SidebarHistory], page == "History" && !area ? SidebarHistory : null, atTop: false);
        var areas = Enumerable.Range(0, CategoryList.Items.Count)
            .Select(index => CategoryList.ItemContainerGenerator.ContainerFromIndex(index)).OfType<UIElement>().ToList();
        var open = area && CategoryList.SelectedItem is { } current ? CategoryList.ItemContainerGenerator.ContainerFromItem(current) as UIElement : null;
        SideTabFace.Mark(areas, open, atTop: false);
        SidebarHome.ReportOpen();
        SidebarHistory.ReportOpen();
        FitPageCorner();
    }

    private void RefreshSidebarWidth()
    {
        if (LeftPanel is null) return;
        // Effective width, so 250% zoom on a small window collapses the same way a small window at 100% does.
        // "No text" in the appearance menu keeps it icons only at any width.
        bool compact = _labelMode == LabelMode.None || ActualWidth > 0 && ActualWidth / appScale < 900;
        sidebarCompact = compact;
        LeftPanel.Width = compact ? SidebarIconWidth : SidebarFullWidth;
        var labels = compact ? Visibility.Collapsed : Visibility.Visible;
        SidebarHomeText.Visibility = labels;
        SidebarHistoryText.Visibility = labels;
        // Icons only: no label gap, and the 18px glyph centered in the 53px tab (1px border each side).
        LeftPanel.Resources["SidebarLabelVisibility"] = labels;
        LeftPanel.Resources["SidebarIconGap"] = compact ? new Thickness(0) : new Thickness(0, 0, 10, 0);
        LeftPanel.Resources["SidebarRowPadding"] = compact ? new Thickness(17, 0, 16, 0) : new Thickness(10, 0, 16, 0);
        LeftPanel.Resources["SidebarDotAlignment"] = compact ? VerticalAlignment.Top : VerticalAlignment.Center;
        // A 16px scrollbar would eat the narrow column, so it hides there; the wheel and arrow keys still scroll.
        ScrollViewer.SetVerticalScrollBarVisibility(CategoryList, compact ? ScrollBarVisibility.Hidden : ScrollBarVisibility.Auto);
        SidebarHome.Padding = SidebarHistory.Padding = compact ? new Thickness(17, 0, 16, 0) : new Thickness(10, 0, 16, 0);
        SidebarRail.Visibility = Visibility.Visible;
        // Icons only: the five app buttons stack in one column so they fit the narrow column. Full
        // width: five 20px buttons with 14px between them fill 10 + 100 + 56 = 166, the column up to
        // the gap beside the page. The last button carries no trailing gap.
        if (SidebarRail.Children.OfType<StackPanel>().FirstOrDefault() is { } rail)
            rail.Orientation = compact ? Orientation.Vertical : Orientation.Horizontal;
        var railButtons = SidebarRail.Children.OfType<StackPanel>().SelectMany(panel => panel.Children.OfType<Button>()).ToList();
        foreach (var button in railButtons)
            button.Margin = button == railButtons[^1] ? new Thickness(0)
                : compact ? new Thickness(0, 0, 0, 12) : new Thickness(0, 0, 14, 0);
        // One less on the right, or the buttons hold the column wider than 98SE's side tabs, which reach two lines into the page.
        SidebarRail.Margin = compact ? new Thickness(17, 0, -1, 4) : new Thickness(10, 0, -1, 10);
        railRoom = compact ? railButtons.Count * 32 : 34;
        FitRailSpacer();
    }

    private double railRoom;

    // The spacer keeps the tabs clear of the rail: one 32px step per stacked button. The sidebar ends where the
    // activity log starts, so the log leaves the rail as much room as it is high right now, also while it moves. Never
    // under 16px: History's curve has to end before the page's rounded bottom corner starts.
    private void FitRailSpacer()
    {
        double log = ActivityPanel.Visibility == Visibility.Visible ? ActivityPanel.ActualHeight + ActivityPanel.Margin.Top : 0;
        if (LeftPanel.Child is DockPanel dock && dock.Children[0] is Border spacer)
            spacer.Height = Math.Max(16, railRoom - log);
    }
}
