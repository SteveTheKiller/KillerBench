using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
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
        FitTabsToTheme();
        // Every run turns Stop on and off itself, so the area tab follows the button rather than each run.
        CancelButton.IsEnabledChanged += (_, _) => RefreshCheckActions();
        ThemeManager.ThemeChanged += OnCheckTabThemeChanged;
        Closed += (_, _) => ThemeManager.ThemeChanged -= OnCheckTabThemeChanged;
    }

    private void OnCheckTabThemeChanged() =>
        Dispatcher.BeginInvoke(new Action(FitTabsToTheme), System.Windows.Threading.DispatcherPriority.Loaded);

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
        if (sender is FrameworkElement { DataContext: CheckTab { IsArea: false } tab }) CloseCheckTab(tab);
    }

    /// <summary>What the X on a tab says.</summary>
    internal static string TabCloseHint => KillerFamily.Layout.ShortcutHints.WithHint(Controls.LocalizedText.Get("Str_KS_CloseTab"), ShortcutKeys("Str_KS_CloseTab"));

    private void CloseCheckTab(CheckTab tab) => Controls.TabGlide.Close(CheckTabs, tab, () => RemoveCheckTab(tab));

    /// <summary>Ctrl+Tab and Ctrl+Shift+Tab open the next and the previous tab, around the ends of the row, and Ctrl+W closes the open one, all as in
    /// the family's other apps. They are taken where they can't do anything too, so that none of them moves the focus or types into a box.</summary>
    private bool HandleTabKey(Key key, ModifierKeys held)
    {
        bool close = key == Key.W && held == ModifierKeys.Control, back = held == (ModifierKeys.Control | ModifierKeys.Shift);
        if (!close && !(key == Key.Tab && (back || held == ModifierKeys.Control))) return false;
        bool covered = ShortcutsOverlay.Visibility == Visibility.Visible || AboutOverlay.Visibility == Visibility.Visible;
        // A run locks the tabs, and they are only to be seen on their own page.
        if (covered || !OnToolsPage || !CheckTabs.IsEnabled || CheckTabs.SelectedItem is not CheckTab open) return true;
        if (!close) CheckTabs.SelectedItem = checkTabs[(checkTabs.IndexOf(open) + (back ? checkTabs.Count - 1 : 1)) % checkTabs.Count];
        else if (!open.IsArea) CloseCheckTab(open);
        return true;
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

    private void FitTabsToTheme()
    {
        // The shadow at the foot of a scrolling page. A page's corners are square, and 98SE keeps the shadow it had.
        double corner = Classic ? 5 : 0;
        foreach (var viewer in new[] { AreaCheckScroll, PageScroll, ToolScroll, KsListHostScroll })
            viewer.Resources["ScrollCueCorners"] = new CornerRadius(0, 0, corner, corner);
        SizeTitleTabs();
    }
}
