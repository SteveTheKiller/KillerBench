using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KillerBench.Services;
using Fit = KillerFamily.Windowing.TitleTabs;

namespace KillerBench.Shell;

// The page's tabs in the title bar, in every theme, by the family's rules and sizes (Shell or Controls TitleTabs.cs, KillerUI): beside the search box,
// with their feet on the page. They are one width, and room that is left goes to the long names. The box shows its whole hint, or folds to its icon until
// somebody uses it when the names need that room, and tabs that still don't fit are in the menu at the end of the row. The tabs scale with the page, so above 100% the title bar grows for them as far as the window
// has the height, on every page, so that nothing jumps between Home and an area. The window card's "Tabs in title bar" puts them into a row of their own.
public partial class MainWindow
{
    // How high the scaled window has to be, in its own units, before a tab grows past 100%.
    private const double TitleTabsRoom = 320;
    private const double SearchIconWidth = 30;
    // 98SE's tab from the open one's top to its foot on the page, as tall as in KillerScan and Killendar.
    private const double ClassicTabHeight = 27;
    private const string TabsInTitleSetting = "TabsInTitleBar";

    private double searchWidth = 210;   // what the box's hint needs, from ReflowCaption
    private bool tabsInTitle = true;
    private bool tabsOverPageCorner;
    private (object? Open, int At, int Count, double Row, double Tab) tabsShown;

    private static bool Classic => ThemeManager.Current == Services.Theme.SE98;

    private void InitializeTitleTabs()
    {
        // The window's width, the tabs, a theme and the language all end in a layout pass. Nothing is set twice, so this settles.
        CaptionBar.LayoutUpdated += (_, _) => FitTitleTabs();
        TitleSearchBox.GotKeyboardFocus += (_, _) => FitTitleTabs();
        TitleSearchBox.LostKeyboardFocus += (_, _) => FitTitleTabs();
        CheckTabs.MouseLeave += (_, _) => FitTitleTabs();
        CheckTabs.Tag = PageEdge;
        // 98SE's text boxes are at least 22 high, more than its title bar's buttons.
        TitleSearchHost.Resources["CompactInputMinHeight"] = 0.0;
        // So its text takes the whole height, one higher to keep a g's tail off the edge, and starts where the hint does.
        TitleSearchHost.Resources["CompactInputPadding"] = new Thickness(7, -1, 2, 1);
    }

    private void SetTabsInTitleBar(bool on)
    {
        ThemeManager.SetSetting(TabsInTitleSetting, on ? "1" : "0");
        FitTitleTabs();
    }

    private static bool TabsInTitleWanted => ThemeManager.GetSetting(TabsInTitleSetting) != "0";

    /// <summary>A theme changed, so the tabs' height and their foot on the page have to be set again.</summary>
    private void SizeTitleTabs()
    {
        PlaceTabs();
        FitTitleTabs();
    }

    // The strip stands in the title bar or in the row above the page.
    private void PlaceTabs()
    {
        Panel home = tabsInTitle ? CaptionBar : CheckTabRow;
        if (CheckTabHost.Parent is Panel now && now != home)
        {
            now.Children.Remove(CheckTabHost);
            home.Children.Insert(tabsInTitle ? home.Children.IndexOf(TitleSearchHost) : 0, CheckTabHost);
        }
        CheckTabHost.HorizontalAlignment = tabsInTitle ? HorizontalAlignment.Right : HorizontalAlignment.Stretch;
        // Windows 98's title bar ends where the page begins. The others are one surface with the window around the page.
        var around = ScaleHost.Margin;
        double above = tabsInTitle && Classic ? 0 : 4;
        if (around.Top != above) ScaleHost.Margin = new Thickness(around.Left, above, around.Right, around.Bottom);
        // Windows 98's small buttons stand in the middle of the bar, with the search box on their line.
        CaptionButtons.VerticalAlignment = Classic ? VerticalAlignment.Center : VerticalAlignment.Top;
        // Room at both ends of the row: for the open tab's shadow, or in 98SE for what it is wider than its place. In a row of its own the first tab
        // stands on the page's left side.
        SetRowEnds();
        double bar = TryFindResource("TitleBarHeight") is double height ? height : 29;
        Resources["CheckTabHeight"] = Classic ? ClassicTabHeight : tabsInTitle ? Fit.Height(bar) + ScaleHost.Margin.Top + 1 : 32.0;
        // The page starts one line above the row's foot, and in 98SE two.
        CheckTabRow.Margin = new Thickness(0, 0, 0, Classic ? -2 : -1);
        if (tabsOverPageCorner == tabsInTitle) { tabsOverPageCorner = !tabsInTitle; FitPageCorner(); }
        tabsShown = default;
    }

    private double TabEnds => 2 * (Classic ? classicEnd : Controls.TabShade.Reach);

    // 98SE's tabs are drawn in whole pixels (TabSurfaceBorder), so at 150% a line is two of them and at 70% still one. This is how many units that is, and
    // never less than one. The open tab is two of them wider than its place on each side, and at an uneven size it starts between two pixels, which takes
    // one more. With less room than that the row cuts off the tab's right edge, and its corner looks square.
    private double classicLine = 1, classicEnd = Fit.ClassicOverhang;

    private void MeasureClassicLine(double unit)
    {
        double drawn = Math.Max(1, Math.Round(unit)), spare = Math.Abs(unit - Math.Round(unit)) < 0.001 ? 0 : 1;
        double end = Math.Max(Fit.ClassicOverhang, (Fit.ClassicOverhang * drawn + spare) / unit);
        classicLine = Math.Max(1, drawn / unit);
        if (Math.Abs(end - classicEnd) < 0.001) return;
        classicEnd = end;
        if (Classic) SetRowEnds();
    }

    private void SetRowEnds()
    {
        double ends = TabEnds / 2;
        Resources["CheckTabRowEnds"] = new Thickness(tabsInTitle || Classic ? ends : 0, 0, ends, RowFoot);
        CheckTabMore.Margin = new Thickness(0, 0, 0, RowFoot);
    }

    // The scrolled row reaches this far below its tabs in 98SE, or it cuts off what the open one covers of the page's lines at uneven app sizes.
    // In whole pixels, so that nothing else moves.
    private double RowFoot => tabsInTitle && Classic && VisualTreeHelper.GetDpi(this).DpiScaleX is var pixels ? 2 * Math.Max(1, Math.Round(pixels)) / pixels : 0;

    private void FitTitleTabs()
    {
        if (CheckTabHost is null || !titleSearchReady || CaptionBar.ActualWidth <= 0) return;
        double tab = TryFindResource("CheckTabHeight") is double height ? height : 32;
        // In a low window the page and the sidebar need the height more than the tabs do.
        double scale = Math.Min(appScale, Math.Max(1, ActualHeight / appScale / TitleTabsRoom)), pixels = VisualTreeHelper.GetDpi(this).DpiScaleX;
        MeasureClassicLine((tabsInTitle ? scale : appScale) * pixels);
        double from = LogoBar.DesiredSize.Width + Fit.Grab;
        double to = CaptionBar.ActualWidth - CaptionButtons.DesiredSize.Width - TitleSearchHost.Margin.Left - TitleSearchHost.Margin.Right;
        double more = CheckTabMore.Width;
        bool several = CheckTabs.Visibility == Visibility.Visible;
        double[] names = several ? NameWidths() : [Fit.Narrowest];
        int count = names.Length;

        bool used = TitleSearchBox.IsKeyboardFocusWithin || !string.IsNullOrEmpty(TitleSearchBox.Text);
        // A click on a tab takes the focus from the box. It changes once the pointer has left the tabs, or a tab would move away under the click.
        bool held = several && tabsInTitle && CheckTabs.IsMouseOver && tabsShown.Count == count;
        double search = held ? TitleSearchHost.Width : searchWidth;
        bool fits = Fits(search, out var strip, out double[] widths);
        if (!held && !used &&!(fits && strip.Shown == count && names.Zip(widths, (needs, has) => has >= needs - 0.5).All(whole => whole)))
            fits = Fits(search = SearchIconWidth, out strip, out widths);
        bool Fits(double box, out KillerFamily.Windowing.TitleTabStrip found, out double[] each) => Fit.Fit(from / scale, (to - box) / scale, names, TabEnds, 0, more, out found, out each);

        bool title = fits && TabsInTitleWanted;
        if (title != tabsInTitle) { tabsInTitle = title; PlaceTabs(); }
        if (!title || !several) search = searchWidth;
        if (Math.Abs(TitleSearchHost.Width - search) > 0.5) TitleSearchHost.Width = search;
        TitleSearchHint.Opacity = search <= SearchIconWidth ? 0 : 1;

        // The bar is as tall as the tabs and what is over them, less what of them stands on the page. In 98SE that is more than its title takes.
        // The page's edge is drawn in whole pixels, so at 150% each of its lines is two of them and not one and a half.
        double line = Math.Max(1, Math.Round(pixels, MidpointRounding.AwayFromZero) / pixels);
        double reach = ScaleHost.Margin.Top + (Classic ? Fit.ClassicFoot * Math.Max(line * appScale, classicLine * scale) : line * appScale);
        double grown = title && (Classic || scale > 1) ? Math.Ceiling(tab * scale + Fit.Clear - reach - 0.01) : 0;
        if (Math.Abs(CaptionBar.MinHeight - grown) > 0.5) CaptionBar.MinHeight = grown;
        if (!title) scale = 1;
        if (CheckTabHost.LayoutTransform is not ScaleTransform now || now.ScaleX != scale) CheckTabHost.LayoutTransform = new ScaleTransform(scale, scale);
        if (Resources["CheckTabRowEnds"] is not Thickness ends || ends.Bottom != RowFoot) SetRowEnds();
        var margin = new Thickness(0, 0, 0, title ? -reach - RowFoot * scale : 0);
        if (Math.Abs(CheckTabHost.Margin.Bottom - margin.Bottom) > 0.1) CheckTabHost.Margin = margin;
        double width = title ? strip.TabWidth : double.NaN, whole = title ? strip.Width : double.NaN;
        // The row's width and not the host's: Windows scales an element's own size with its LayoutTransform, and Linux only what is inside.
        double row = strip.Shown < count ? whole - more : whole;
        if (!Near(CheckTabs.Width, row)) CheckTabs.Width = row;
        if (Resources["CheckTabWidth"] is not double was || !Near(was, width)) Resources["CheckTabWidth"] = width;
        // A tab with a long name has a width of its own.
        for (int index = 0; several && index < count; index++)
        {
            if (CheckTabs.ItemContainerGenerator.ContainerFromIndex(index) is not ListBoxItem named) continue;
            bool wider = title && widths[index] > width + 0.01;
            if (!wider) { if (named.ReadLocalValue(WidthProperty) != DependencyProperty.UnsetValue) named.ClearValue(WidthProperty); }
            else if (!Near(named.Width, widths[index])) named.Width = widths[index];
        }
        var menu = title && strip.Shown < count ? Visibility.Visible : Visibility.Collapsed;
        if (CheckTabMore.Visibility != menu) CheckTabMore.Visibility = menu;

        // Whoever scrolls the row leaves it there. When the row, its tabs or the open one change, the open one comes back whole.
        // The tab's width is the one it was laid out with: another display scaling rounds it differently, and nine tabs make that five pixels.
        double laid = title && CheckTabs.ItemContainerGenerator.ContainerFromIndex(CheckTabs.SelectedIndex) is ListBoxItem opened ? Math.Round(opened.ActualWidth, 1) : 0;
        (object? Open, int At, int Count, double Row, double Tab) shown = (CheckTabs.SelectedItem, CheckTabs.SelectedIndex, count, Math.Round(CheckTabs.ActualWidth), laid);
        if (shown == tabsShown || CheckTabs.ActualWidth <= 0) return;
        tabsShown = shown;
        Dispatcher.BeginInvoke(new Action(ShowOpenTab), System.Windows.Threading.DispatcherPriority.Loaded);

        static bool Near(double a, double b) => double.IsNaN(a) ? double.IsNaN(b) : Math.Abs(a - b) < 0.01;
    }

    // What each tab needs to show its whole name, up to the widest a tab gets for its name.
    private double[] NameWidths()
    {
        var needs = new double[checkTabs.Count];
        for (int index = 0; index < needs.Length; index++)
            needs[index] = CheckTabs.ItemContainerGenerator.ContainerFromIndex(index) is ListBoxItem tab && tab.Template?.FindName("TabTitleClip", tab) is Border clip
                && tab.Template.FindName("TabTitle", tab) is TextBlock name && clip.ActualWidth > 0
                ? Math.Clamp(tab.ActualWidth - clip.ActualWidth + name.ActualWidth, Fit.Narrowest, Fit.Named)
                : Fit.Widest;   // not laid out yet
        return needs;
    }

    /// <summary>Scrolls the row to the open tab and as far beyond it as its shadow or its edges reach, and sets what depends on a tab's neighbors.</summary>
    private void ShowOpenTab()
    {
        for (int index = 0; index < checkTabs.Count; index++)
        {
            if (CheckTabs.ItemContainerGenerator.ContainerFromIndex(index) is not ListBoxItem tab) continue;
            // The tab before the open one has no divider beside the open one's own edge.
            tab.Tag = index + 1 == CheckTabs.SelectedIndex ? "beforeOpen" : null;
            // On the page's left side the first tab runs straight down into it.
            if (tab.Template?.FindName("TabFace", tab) is Controls.TabSurfaceBorder face) face.FlareLeft = index > 0 || tabsInTitle;
        }
        if (CheckTabs.SelectedItem is not { } open || CheckTabs.Template?.FindName("CheckTabScroll", CheckTabs) is not ScrollViewer row
            || CheckTabs.ItemContainerGenerator.ContainerFromItem(open) is not FrameworkElement shown) return;
        Point? place = shown.TranslatePoint(new Point(0, 0), row);
        if (place is not { } at) return;
        double ends = TabEnds / 2, left = at.X - ends, right = at.X + shown.ActualWidth + ends - row.ViewportWidth;
        if (left < -0.5) row.ScrollToHorizontalOffset(Math.Max(0, row.HorizontalOffset + left));
        else if (right > 0.5) row.ScrollToHorizontalOffset(Math.Min(row.ScrollableWidth, row.HorizontalOffset + right));
    }

    // Every open tab, because the row shows only some of them.
    private void OnCheckTabMore(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = CheckTabMore, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        menu.SetResourceReference(StyleProperty, "CardMenu");
        foreach (var tab in checkTabs)
        {
            var item = new MenuItem { Header = tab.Title, IsChecked = ReferenceEquals(CheckTabs.SelectedItem, tab), IsEnabled = CheckTabs.IsEnabled };
            item.Click += (_, _) => CheckTabs.SelectedItem = tab;
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }
}
