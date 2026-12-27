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
    // Over the open tab, at the window's edge.
    private const double TitleTabsAbove = 2;
    // Windows 98's title bar holds the name, the search box and the buttons only. There the tabs have a row of their own above the page.
    private static bool TabsInTitleBar => ThemeManager.Current != Services.Theme.SE98;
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

    /// <summary>Puts the tabs into the title bar, which a tab fills down to its page, or into their row above the page.</summary>
    private void SizeTitleTabs()
    {
        bool title = TabsInTitleBar;
        Panel home = title ? CaptionBar : CheckTabRow;
        if (CheckTabHost.Parent is Panel now && now != home)
        {
            now.Children.Remove(CheckTabHost);
            home.Children.Insert(title ? home.Children.IndexOf(TitleSearchHost) : 0, CheckTabHost);
        }
        CheckTabHost.HorizontalAlignment = title ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
        CheckTabs.Margin = title ? new Thickness(-Controls.TabShade.Reach, 0, -Controls.TabShade.Reach, 0) : new Thickness();
        Resources["CheckTabRowEnds"] = title ? new Thickness(Controls.TabShade.Reach, 0, Controls.TabShade.Reach, 0) : new Thickness();
        Resources["CheckTabMarkMargin"] = title ? new Thickness(-7, 0, -2, 0) : new Thickness(-7, 2, -2, 2);
        Resources["CheckTabHeight"] = title ? (TryFindResource("TitleBarHeight") is double bar ? bar : 29) + ScaleHost.Margin.Top + 1 - TitleTabsAbove : 32.0;
        FitTitleTabs();
    }

    // In their own row the tabs scale with the page, and the title bar and the search box keep their size.
    private void FitTabRow()
    {
        if (CaptionBar.MinHeight > 0) CaptionBar.MinHeight = 0;
        if (CheckTabHost.LayoutTransform is ScaleTransform { ScaleX: not 1 }) CheckTabHost.LayoutTransform = new ScaleTransform(1, 1);
        if (CheckTabHost.Margin != new Thickness()) CheckTabHost.Margin = new Thickness();
        if (Math.Abs(TitleSearchHost.Width - searchWidth) > 0.01) TitleSearchHost.Width = searchWidth;
        TitleSearchHint.Opacity = 1;
        if (tabsOverPageCorner) return;
        tabsOverPageCorner = true;
        FitPageCorner();
    }

    private void FitTitleTabs()
    {
        if (LeftPanel is null || CheckTabHost is null || !titleSearchReady || CaptionBar.ActualWidth <= 0) return;
        if (!TabsInTitleBar) { FitTabRow(); return; }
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
        if (!TabsInTitleBar) return;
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
