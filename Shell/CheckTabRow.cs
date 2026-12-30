using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using KillerBench.Services;

namespace KillerBench.Shell;

// The row of tabs itself: which are open, how one closes and scrolls, and how the open one joins its page. What a tab opens is each
// system's own (Shell/CheckTabs.cs, Linux/CheckTabs.Linux.cs).
public partial class MainWindow
{
    private readonly ObservableCollection<CheckTab> checkTabs = [];
    private CheckTab? areaTab;
    private CheckTab? runningCheckTab;

    private void InitializeCheckTabs()
    {
        areaTab = CheckTab.ForArea(() => CurrentArea?.Title ?? string.Empty, () => CurrentArea?.Icon ?? string.Empty);
        checkTabs.Add(areaTab);
        CheckTabs.ItemsSource = checkTabs;
        Controls.TabGlide.Follow(CheckTabs);
        // The row ends at the title bar's right, so it moves when a tab comes or goes. It has its new width in the same go, or the tabs would glide from the wrong place.
        checkTabs.CollectionChanged += (_, _) => FitTitleTabs();
        CheckTabs.SelectedItem = areaTab;
        ApplyCheckTabCorners();
        // Every run turns Stop on and off itself, so the area tab follows the button rather than each run.
        CancelButton.IsEnabledChanged += (_, _) => RefreshCheckActions();
        // The row's offset changes at the next layout, so the page's corner is fitted once it has.
        CheckTabs.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((_, _) => FitPageCorner()));
        ThemeManager.ThemeChanged += OnCheckTabThemeChanged;
        Closed += (_, _) => ThemeManager.ThemeChanged -= OnCheckTabThemeChanged;
    }

    private void OnCheckTabThemeChanged() =>
        Dispatcher.BeginInvoke(new Action(ApplyCheckTabCorners), System.Windows.Threading.DispatcherPriority.Loaded);

    private bool OnToolsPage => WorkspaceNavigation.SelectedItem is ListBoxItem { Tag: "Tools" };

    private void SelectAreaTab()
    {
        if (areaTab is null) return;
        areaTab.Refresh();
        CheckTabs.SelectedItem = areaTab;
    }

    /// <summary>Opens a page that isn't a check, or brings its open tab forward.</summary>
    private void OpenPage(string key, Func<string, CheckTab> make)
    {
        var tab = checkTabs.FirstOrDefault(open => open.Key == key);
        if (tab is null) checkTabs.Add(tab = make(key));
        CheckTabs.SelectedItem = tab;
    }

    private void OnCheckTabClose(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is not FrameworkElement { DataContext: CheckTab { IsArea: false } tab }) return;
        Controls.TabGlide.Close(CheckTabs, tab, () => RemoveCheckTab(tab));
    }

    // The tab has faded out by now, and meanwhile others may have opened or closed. A check that started meanwhile locks the tabs, so this one stays and comes back.
    private void RemoveCheckTab(CheckTab tab)
    {
        if (!CheckTabs.IsEnabled) return;
        int index = checkTabs.IndexOf(tab);
        if (index < 0) return;
        // Closing the active tab opens the one after it, or the one before it at the end of the row.
        if (Equals(CheckTabs.SelectedItem, tab))
            CheckTabs.SelectedItem = checkTabs[index + 1 < checkTabs.Count ? index + 1 : index - 1];
        checkTabs.Remove(tab);
        if (ReferenceEquals(runningCheckTab, tab)) runningCheckTab = null;
    }

    // A long row of tabs scrolls sideways under the wheel instead of trimming the labels.
    private void OnCheckTabsWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
    {
        if (CheckTabs.Template.FindName("CheckTabScroll", CheckTabs) is not ScrollViewer scroll || scroll.ScrollableWidth <= 0) return;
        KillerFamily.Controls.WheelScroll.By(scroll, -e.Delta / 2.0, sideways: true);
        e.Handled = true;
    }

    private void RefreshCheckTabTitles()
    {
        foreach (var tab in checkTabs) tab.Refresh();
    }

    /// <summary>A round top tells the family's tab (TabSurfaceBorder) that it is an open one, which it then cuts from paper. Only a Windows
    /// contrast theme shows the corners. The bottom ones stay square, since that is where the tab opens into the page.</summary>
    private void ApplyCheckTabCorners()
    {
        double panel = TryFindResource("PanelCornerRadius") is CornerRadius corner ? corner.TopLeft : 0;
        double top = Classic ? 0 : 8;
        Resources["CheckTabCornerRadius"] = new CornerRadius(top, top, 0, 0);
        // The shadow at the foot of a scrolling page stays inside the page's corners.
        double inside = Classic ? 5 : Math.Max(0, panel - 1);
        foreach (var viewer in new[] { AreaCheckScroll, PageScroll, ToolScroll, KsListHostScroll })
            viewer.Resources["ScrollCueCorners"] = new CornerRadius(0, 0, inside, inside);
        SizeTitleTabs();
        FitPageCorner();
    }

    /// <summary>The page squares its top-left corner while a tab runs straight into it there: the first check tab
    /// above it, when it starts at the page's left edge, or the sidebar's Home tab beside it.</summary>
    private void FitPageCorner()
    {
        if (ToolCard is null || TerminalPanel is null || OverviewPage is null || CheckTabs is null) return;
        double panel = TryFindResource("PanelCornerRadius") is CornerRadius corner ? corner.TopLeft : 0;
        bool scrolled = CheckTabs.Template?.FindName("CheckTabScroll", CheckTabs) is ScrollViewer { HorizontalOffset: > 0.5 };
        bool joined = CheckTabs.Visibility == Visibility.Visible ? CheckTabs.SelectedIndex == 0 && !scrolled && tabsOverPageCorner
            : Controls.SideTabFace.GetIsOpen(SidebarHome);
        PageShade.Corners = new CornerRadius(joined ? 0 : panel, panel, panel, panel);
        foreach (var page in new[] { ToolCard, TerminalPanel, OverviewPage })
        {
            if (joined)
            {
                var square = new CornerRadius(0, panel, panel, panel);
                page.CornerRadius = square;
                if (page.Child is Grid { Children.Count: > 0 } layers && layers.Children[0] is Border grain) grain.CornerRadius = square;
            }
            else
            {
                page.ClearValue(Border.CornerRadiusProperty);
                if (page.Child is Grid { Children.Count: > 0 } layers && layers.Children[0] is Border grain)
                    grain.SetResourceReference(Border.CornerRadiusProperty, "PanelCornerRadius");
            }
        }
    }
}
