using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using KillerBench.Controls;
using KillerBench.Services;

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
        CategoryList.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((_, e) => { PlaceAreaScrollBar(); if (e.VerticalChange != 0) RepaintMovedTabs(); }));
        CategoryList.Loaded += (_, _) => PlaceAreaScrollBar();
        ThemeManager.ThemeChanged += PlaceAreaScrollBar;
        Closed += (_, _) => ThemeManager.ThemeChanged -= PlaceAreaScrollBar;
        // The row of the page's tabs comes, goes and changes its height after the title bar has its own.
        CheckTabRow.SizeChanged += (_, _) => PlaceSideTabs();
        InitializeRail();
        RefreshSidebarWidth();
        RefreshSidebarSelection();
    }

    private double areaBarRoom;

    // The areas' scrollbar stands over the ends of the tabs and not beside them, or the open tab would stop short of its page. It ends where the
    // gap before the page starts, and the state's dot moves to its left.
    private void PlaceAreaScrollBar()
    {
        if (CategoryList.Template?.FindName("CategoryScroll", CategoryList) is not ScrollViewer scroll || scroll.Template?.FindName("PART_VerticalScrollBar", scroll) is not ScrollBar bar) return;
        // Linux has the tabs in a border of their own.
        if ((scroll.Template.FindName("ViewportFadeHost", scroll) ?? scroll.Template.FindName("PART_ScrollContentPresenter", scroll)) is UIElement tabs && Grid.GetColumnSpan(tabs) != 2) Grid.SetColumnSpan(tabs, 2);
        double reach = -CategoryList.Margin.Right - LeftPanel.Margin.Right;
        if (bar.Margin.Right != reach) bar.Margin = new Thickness(0, 0, reach, 0);
        double room = !sidebarCompact && bar.IsVisible ? 1 - LeftPanel.Margin.Right + (TryFindResource("ScrollBarThickness") is double thick ? thick : 12) : 16;
        if (areaBarRoom == room) return;
        areaBarRoom = room;
        SetAreaPadding();
    }

    private void SetAreaPadding() => LeftPanel.Resources["SidebarRowPadding"] = sidebarCompact ? new Thickness(17, 0, 16, 0) : new Thickness(10, 0, Math.Max(16, areaBarRoom), 0);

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

    private bool raisedSideTabs;

    // A Windows 98 side tab belongs to its page's left edge over its whole height. So where the tabs are raised, the first one starts just below the
    // page's top corner, also when the page's own tabs have a row over it. Home and History have no such row, and there the tabs stay where they are,
    // or all of them would move when one of the two opens. Elsewhere the first one stands level with the top of the column.
    private void PlaceSideTabs()
    {
        bool raised = TryFindResource("RetroTabJoinVisibility") is Visibility.Visible;
        double row = ContentPane.RowDefinitions[0].ActualHeight;
        // The layout puts the tab and the margin under it on whole pixels, each for itself.
        if (row == 0 && !tabsInTitle && VisualTreeHelper.GetDpi(this).DpiScaleX is var pixels)
            row = (Math.Round(ClassicTabHeight * pixels) + Math.Round(CheckTabRow.Margin.Bottom * pixels)) / pixels;
        double under = raised ? row + 4 : 0;
        if (Math.Abs(SidebarHome.Margin.Top - under) > 0.01) SidebarHome.Margin = new Thickness(0, under, 0, 0);
        if (raisedSideTabs != raised)
        {
            raisedSideTabs = raised;
            RefreshSidebarSelection();
        }
        PlacePageEdge();
    }

    // A line of 98SE's raised edge is one unit, which is one and a half pixels at 150%, and the page can start between two pixels there. Both blur the
    // two lines into each other. So the edge is drawn from whole pixel to whole pixel, in lines as thick as those of the tabs that stand on it.
    private void PlacePageEdge()
    {
        double pixels = VisualTreeHelper.GetDpi(this).DpiScaleX, unit = appScale * pixels;
        if (!raisedSideTabs && CheckTabs.RenderTransform is TranslateTransform { X: not 0 }) CheckTabs.RenderTransform = new TranslateTransform();
        if (!raisedSideTabs || !(PageEdge.ActualWidth > 0) || !(PageEdge.ActualHeight > 0)) return;
        // The plain line in the same cell, which stays where the layout puts it.
        var at = PageEdge.TranslatePoint(new Point(), this);
        // In a row of its own the first tab's left edge is the page's. The room before it (SetRowEnds) is whole units, and the two lines that the open
        // tab is wider there are whole pixels, so the row moves by what is between them.
        double edge = Math.Round(at.X * pixels, 3), room = Math.Round(TabEnds / 2 * pixels) / pixels;
        double aside = tabsInTitle ? 0 : (Math.Round(edge) + 2 * Math.Max(1, Math.Round(unit)) - edge) / unit - room;
        if (Math.Abs(((CheckTabs.RenderTransform as TranslateTransform)?.X ?? 0) - aside) > 0.001) CheckTabs.RenderTransform = new TranslateTransform(aside, 0);
        // How many pixels the edge has for one that the layout gives it.
        double grown = Math.Max(1, Math.Round(unit)) / Math.Max(1, Math.Round(pixels));
        var (left, wide, across) = Whole(at.X, PageEdge.ActualWidth);
        var (top, high, down) = Whole(at.Y, PageEdge.ActualHeight);
        if (!Same(PageRaisedEdge.Width, wide)) PageRaisedEdge.Width = wide;
        if (!Same(PageRaisedEdge.Height, high)) PageRaisedEdge.Height = high;
        var now = new Matrix(across, 0, 0, down, left, top);
        if (PageRaisedEdge.RenderTransform is not MatrixTransform had || had.Matrix != now) PageRaisedEdge.RenderTransform = new MatrixTransform(now);

        (double Shift, double Length, double Scale) Whole(double place, double length)
        {
            double start = Math.Round(place * pixels, 3), from = Math.Round(start), to = Math.Round(Math.Round(start + length * unit, 3));
            double laid = Math.Max(1, Math.Round((to - from) / grown)) / pixels;
            return ((from - start) / unit, laid, (to - from) / (laid * unit));
        }

        static bool Same(double a, double b) => Math.Abs(a - b) < 0.001;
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
        SideTabFace.Mark([SidebarHome], page == "Overview" && !area ? SidebarHome : null, atTop: !raisedSideTabs);
        SideTabFace.Mark([SidebarHistory], page == "History" && !area ? SidebarHistory : null, atTop: false);
        var areas = Enumerable.Range(0, CategoryList.Items.Count)
            .Select(index => CategoryList.ItemContainerGenerator.ContainerFromIndex(index)).OfType<UIElement>().ToList();
        var open = area && CategoryList.SelectedItem is { } current ? CategoryList.ItemContainerGenerator.ContainerFromItem(current) as UIElement : null;
        SideTabFace.Mark(areas, open, atTop: false);
        SidebarHome.ReportOpen();
        SidebarHistory.ReportOpen();
    }

    private void RefreshSidebarWidth()
    {
        if (LeftPanel is null) return;
        // Effective width, so 250% zoom on a small window collapses the same way a small window at 100% does.
        // "No text" in the appearance menu keeps it icons only at any width.
        bool compact = _labelMode == LabelMode.None || ActualWidth > 0 && ActualWidth / appScale < 900;
        sidebarCompact = compact;
        // Large app buttons in a row need more than the tabs do.
        LeftPanel.Width = compact ? SidebarIconWidth : Math.Max(SidebarFullWidth, RailRowWidth);
        var labels = compact ? Visibility.Collapsed : Visibility.Visible;
        SidebarHomeText.Visibility = labels;
        SidebarHistoryText.Visibility = labels;
        // Icons only: no label gap, and the 18px glyph centered in the 53px tab (1px border each side).
        LeftPanel.Resources["SidebarLabelVisibility"] = labels;
        LeftPanel.Resources["SidebarIconGap"] = compact ? new Thickness(0) : new Thickness(0, 0, 10, 0);
        SetAreaPadding();
        LeftPanel.Resources["SidebarDotAlignment"] = compact ? VerticalAlignment.Top : VerticalAlignment.Center;
        // A 16px scrollbar would eat the narrow column, so it hides there; the wheel and arrow keys still scroll.
        ScrollViewer.SetVerticalScrollBarVisibility(CategoryList, compact ? ScrollBarVisibility.Hidden : ScrollBarVisibility.Auto);
        SidebarHome.Padding = SidebarHistory.Padding = compact ? new Thickness(17, 0, 16, 0) : new Thickness(10, 0, 16, 0);
        ArrangeRail(compact);
    }

    private double railRoom;

    // The spacer keeps the tabs clear of the rail: one step per stacked button. The sidebar ends where the
    // activity log starts, so the log leaves the rail as much room as it is high right now, also while it moves. Never
    // under 16px: History's curve has to end before the page's rounded bottom corner starts.
    private void FitRailSpacer()
    {
        double log = ActivityPanel.Visibility == Visibility.Visible ? ActivityPanel.ActualHeight + ActivityPanel.Margin.Top : 0;
        if (LeftPanel.Child is DockPanel dock && dock.Children[0] is Border spacer)
            spacer.Height = Math.Max(16, railRoom - log);
    }
}
