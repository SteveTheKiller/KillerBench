using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KillerBench.Services;

namespace KillerBench.Shell;

// The page's tabs in the title bar. They start over the page's left edge, and further right where the narrow sidebar would put them
// under the app's name. They scale with the page, so above 100% the title bar grows for them as far as the window has the height, on every page, so that nothing
// jumps between Home and an area. When the tabs need the room, the search box folds to its icon until somebody uses it.
public partial class MainWindow
{
    // The least that is left beside the last tab to move the window by.
    private const double TitleTabsGrip = 24;
    // Over the open tab, at the window's edge. In 98SE a line of the title bar's color shows there.
    private static double TitleTabsAbove => ThemeManager.Current == Services.Theme.SE98 ? 1 : 2;
    // How high the scaled window has to be, in its own units, before a tab grows past 100%.
    private const double TitleTabsRoom = 320;
    private const double SearchIconWidth = 30;

    private double searchWidth = 210;
    private bool tabsOverPageCorner = true;
    private (double Row, double Tabs) tabsShown;

    private void InitializeTitleTabs()
    {
        // The sidebar, the window's width, a tab's title and the language all end in a layout pass. Nothing is set twice, so this settles.
        CaptionBar.LayoutUpdated += (_, _) => FitTitleTabs();
        TitleSearchBox.GotKeyboardFocus += (_, _) => FitTitleTabs();
        TitleSearchBox.LostKeyboardFocus += (_, _) => FitTitleTabs();
        CheckTabs.MouseLeave += (_, _) => FitTitleTabs();
    }

    /// <summary>A tab fills the title bar and runs down to its page. Windows 98's bar is lower than the others, and so are its tabs.</summary>
    private void SizeTitleTabs()
    {
        Resources["CheckTabHeight"] = (TryFindResource("TitleBarHeight") is double bar ? bar : 29) + ScaleHost.Margin.Top + 1 - TitleTabsAbove;
        FitTitleTabs();
    }

    private void FitTitleTabs()
    {
        if (LeftPanel is null || CheckTabHost is null || !titleSearchReady || CaptionBar.ActualWidth <= 0) return;
        double tab = TryFindResource("CheckTabHeight") is double height ? height : 32;
        // Down to the page and over its top line, which scales with it.
        double reach = ScaleHost.Margin.Top + appScale;
        // In a low window the page and the sidebar need the height more than the tabs do.
        double scale = Math.Min(appScale, Math.Max(1, ActualHeight / appScale / TitleTabsRoom));
        double grown = scale > 1 ? Math.Ceiling(tab * scale + TitleTabsAbove - reach) : 0;
        if (Math.Abs(CaptionBar.MinHeight - grown) > 0.5) CaptionBar.MinHeight = grown;
        if (CheckTabHost.LayoutTransform is not ScaleTransform now || now.ScaleX != scale) CheckTabHost.LayoutTransform = new ScaleTransform(scale, scale);

        // The sidebar runs 1px over the page's left line.
        double name = LogoBar.DesiredSize.Width, page = ScaleHost.Margin.Left + (LeftPanel.Width - 1) * appScale;
        // Between the name and the first tab there is room for the tab's shadow.
        double gap = Controls.TabShade.Reach * Math.Max(1, scale);
        bool over = page >= name + gap;
        double left = over ? page - name : gap;
        if (Math.Abs(CheckTabHost.Margin.Left - left) > 0.1 || Math.Abs(CheckTabHost.Margin.Bottom + reach) > 0.1)
            CheckTabHost.Margin = new Thickness(left, 0, TitleTabsGrip, -reach);
        if (tabsOverPageCorner != over) { tabsOverPageCorner = over; FitPageCorner(); }

        // In 98SE a closed tab's edges end where the raised edge over the page begins, and that edge has its light line beside the tabs.
        var bevel = new Thickness(0, 1, 0, ScaleHost.Margin.Top / scale + 1);
        if (Resources["CheckTabRestBevel"] is not Thickness edge || edge != bevel) Resources["CheckTabRestBevel"] = bevel;
        bool rail = ThemeManager.Current == Services.Theme.SE98 && CheckTabs.Visibility == Visibility.Visible;
        if (rail != (TabRail.Visibility == Visibility.Visible)) TabRail.Visibility = rail ? Visibility.Visible : Visibility.Collapsed;
        if (Math.Abs(TabRail.Margin.Left - page) > 0.1) TabRail.Margin = new Thickness(page, 0, ScaleHost.Margin.Right, 0);

        double tabs = CheckTabs.Visibility == Visibility.Visible
            ? checkTabs.Sum(open => (CheckTabs.ItemContainerGenerator.ContainerFromItem(open) as FrameworkElement)?.DesiredSize.Width ?? 0) * scale : 0;
        double free = CaptionBar.ActualWidth - name - left - TitleTabsGrip - CaptionButtons.DesiredSize.Width
            - TitleSearchHost.Margin.Left - TitleSearchHost.Margin.Right - searchWidth;
        // A click on a tab takes the focus from the box. It folds once the pointer has left the tabs, or a tab would move away under the click.
        bool pointed = CheckTabs.IsMouseOver && TitleSearchHost.Width > SearchIconWidth + 1;
        bool folded = tabs > free && !pointed && !TitleSearchBox.IsKeyboardFocusWithin && string.IsNullOrEmpty(TitleSearchBox.Text);
        double width = folded ? SearchIconWidth : searchWidth;
        if (Math.Abs(TitleSearchHost.Width - width) > 0.5) TitleSearchHost.Width = width;
        TitleSearchHint.Opacity = folded ? 0 : 1;

        // Whoever scrolls the row leaves it there. When it or its tabs change their width, the open tab comes back whole.
        var shown = (Math.Round(CheckTabHost.ActualWidth), Math.Round(tabs));
        if (shown == tabsShown || tabs <= 0) return;
        tabsShown = shown;
        Dispatcher.BeginInvoke(new Action(ShowOpenTab), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    /// <summary>Scrolls the row to the open tab and as far beyond it as its shadow reaches.</summary>
    private void ShowOpenTab()
    {
        if (CheckTabs.SelectedItem is not { } open) return;
        CheckTabs.ScrollIntoView(open);
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (!ReferenceEquals(CheckTabs.SelectedItem, open) || CheckTabs.Template?.FindName("CheckTabScroll", CheckTabs) is not ScrollViewer row
                || CheckTabs.ItemContainerGenerator.ContainerFromItem(open) is not FrameworkElement tab) return;
            Point? place = tab.TranslatePoint(new Point(0, 0), row);
            if (place is not { } at) return;
            double left = at.X - Controls.TabShade.Reach, right = at.X + tab.ActualWidth + Controls.TabShade.Reach - row.ViewportWidth;
            if (left < -0.5) row.ScrollToHorizontalOffset(Math.Max(0, row.HorizontalOffset + left));
            else if (right > 0.5) row.ScrollToHorizontalOffset(Math.Min(row.ScrollableWidth, row.HorizontalOffset + right));
        }), System.Windows.Threading.DispatcherPriority.Loaded);
    }
}
