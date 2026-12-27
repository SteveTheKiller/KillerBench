using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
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

    /// <summary>A tab's top corners follow the theme's panel corner, at least 8px as KillerScan's are, and square on a
    /// flat theme. The bottom corners stay square, since that is where the tab opens into the page.</summary>
    private void ApplyCheckTabCorners()
    {
        double panel = TryFindResource("PanelCornerRadius") is CornerRadius corner ? corner.TopLeft : 6;
        double top = panel > 0 ? Math.Max(panel, 8) : 0;
        Resources["CheckTabCornerRadius"] = new CornerRadius(top, top, 0, 0);
        // Windows 98's title bar is a color of its own, which the names of the other tabs can't be read on. There every tab is
        // the window's plain gray and stands side by side with the next, one step lower than the open one.
        bool classic = ThemeManager.Current == Services.Theme.SE98;
        Resources["CheckTabRestBrush"] = classic && TryFindResource("BackgroundBrush") is Brush rest ? rest : Brushes.Transparent;
        Resources["CheckTabGap"] = new Thickness(0, 0, classic ? 0 : 2, 0);
        Resources["CheckTabLine"] = classic ? new Thickness() : new Thickness(1, 1, 1, 0);
        Resources["CheckTabRestMargin"] = classic ? new Thickness(0, 1, 0, 1) : new Thickness();
        Resources["CheckTabOpenBevel"] = new Thickness(0, 0, 0, 1);
        CheckTabs.SetResourceReference(ForegroundProperty, classic ? "TextBrush" : "MutedTextBrush");
        SizeTitleTabs();
        FitPageCorner();
    }

    /// <summary>The page squares its top-left corner while a tab runs straight into it there: the first check tab
    /// above it, when it starts at the page's left edge, or the sidebar's Home tab beside it.</summary>
    private void FitPageCorner()
    {
        if (ToolCard is null || TerminalPanel is null || OverviewPage is null || CheckTabs is null) return;
        double panel = TryFindResource("PanelCornerRadius") is CornerRadius corner ? corner.TopLeft : 6;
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
