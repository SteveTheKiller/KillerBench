using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KillerBench.Services;
using Fit = KillerFamily.Windowing.TitleTabs;

namespace KillerBench.Shell;

// The page's tabs in the title bar, in every theme, by the family's rules and sizes (Shell or Controls TitleTabs.cs, KillerUI): beside the search box,
// with their feet on the page. They are one width, and room that is left goes to the long names. The box shows its whole hint, or folds to its icon until
// somebody uses it when the names need that room, and tabs that still don't fit are in the menu at the end of the row. The whole bar grows with
// the app as one piece (Controls\TitleBarSize.cs), on every page, so that nothing jumps between Home and an area. The window card's "Tabs in title bar" puts them into a row of their own.
public partial class MainWindow
{
    private const double SearchIconWidth = 30, SearchIconLeast = 26, SearchReadable = 150;
    // 98SE's tab from the open one's top to its foot on the page, as tall as in KillerScan and Killendar.
    private const double ClassicTabHeight = 27;
    private const string TabsInTitleSetting = "TabsInTitleBar";

    private double searchWidth = 210;   // what the box's hint needs, from ReflowCaption
    private bool tabsInTitle = true;
    private (object? Open, int At, int Count, double Row, double Tab, double Page) tabsShown;

    private static bool Classic => ThemeManager.Current == Services.Theme.SE98;

    private void InitializeTitleTabs()
    {
        // The window's width, the tabs, a theme and the language all end in a layout pass. Nothing is set twice, so this settles.
        CaptionBar.LayoutUpdated += (_, _) => FitTitleTabs();
        TitleSearchBox.GotKeyboardFocus += (_, _) => FitTitleTabs();
        TitleSearchBox.LostKeyboardFocus += (_, _) => FitTitleTabs();
        CheckTabs.MouseLeave += (_, _) => FitTitleTabs();
        // A scrolled row knows where it is only after the layout pass, and the tabs lean by where they are.
        CheckTabs.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((_, _) => FitTitleTabs()));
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
            home.Children.Insert(0, CheckTabHost);
        }
        CheckTabHost.HorizontalAlignment = tabsInTitle ? HorizontalAlignment.Right : HorizontalAlignment.Stretch;
        // Windows 98's title bar ends where the page begins. The others are one surface with the window around the page.
        var around = ScaleHost.Margin;
        double above = tabsInTitle && Classic ? 0 : 4;
        if (around.Top != above) ScaleHost.Margin = new Thickness(around.Left, above, around.Right, around.Bottom);
        // Room at both ends of the row: for the open tab's shadow, or in 98SE for what it is wider than its place. In a row of its own the first tab
        // stands on the page's left side.
        SetRowEnds();
        // The page starts one line above the row's foot, and in 98SE two.
        CheckTabRow.Margin = new Thickness(0, 0, 0, Classic ? -2 : -1);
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
        // In a row of its own the first tab hangs a little past the page's side, and the row begins that much further left (FitTitleTabs).
        Resources["CheckTabRowEnds"] = new Thickness(tabsInTitle || Classic ? ends : RowHang, 0, ends, RowFoot);
        CheckTabMore.Margin = new Thickness(0, 0, 0, RowFoot);
    }

    // Room for the first tab's overhang and its line.
    private const double RowHang = Controls.CutTab.Hang + 1;

    // The scrolled row reaches this far below its tabs in 98SE, or it cuts off what the open one covers of the page's lines at uneven app sizes.
    // In whole pixels, so that nothing else moves.
    private double RowFoot => Classic && VisualTreeHelper.GetDpi(this).DpiScaleX is var pixels ? 2 * Math.Max(1, Math.Round(pixels)) / pixels : 0;

    // In a small window at a large app size the box covers the app's name while somebody types in it.
    private void CoverName(bool cover)
    {
        // Only the icon of the piece is left. The piece keeps the room of the whole, or the name would seem to fit again.
        bool icon = cover && TitleMark.HasPiece;
        if (icon != (TitleMark.Shows == Controls.AppMarkPart.Icon))
        {
            TitleMark.MinWidth = icon ? Controls.AppMark.Art!.Whole.Width : 0;
            TitleMark.Shows = icon ? Controls.AppMarkPart.Icon : Controls.AppMarkPart.Whole;
        }
        int column = cover ? 0 : 3;
        if (Grid.GetColumn(TitleSearchHost) == column) return;
        Grid.SetColumn(TitleSearchHost, column);
        Grid.SetColumnSpan(TitleSearchHost, cover ? 4 : 1);
        TitleSearchHost.HorizontalAlignment = cover ? HorizontalAlignment.Right : HorizontalAlignment.Stretch;
        foreach (UIElement part in LogoBar.Children) if (part != TitlebarIcon) part.Opacity = cover ? 0 : 1;
    }

    // The bar's height at 100%.
    private double TallAtOne => Classic ? Fit.ClassicBar(ClassicTabHeight) : TryFindResource("TitleBarHeight") is double height ? height : 29;

    // What the bar was last sized for, and its height.
    private (double Tall, double App, bool Classic, bool Contrast, double Pixels) barFor;
    private double barHeight;

    private void FitTitleTabs()
    {
        // What is around the bar says how wide it is. On Linux the bar itself can come out a pixel wider without the tabs than with them, and at one width
        // of the window they would go back and forth without end.
        if (CheckTabHost is null || !titleSearchReady || CaptionBar.Parent is not FrameworkElement { ActualWidth: > 0 and var wide }) return;
        // Every width in here is in the bar's own units, before it grows.
        double scale = Fit.BarScale(appScale, Classic), pixels = VisualTreeHelper.GetDpi(this).DpiScaleX;
        MeasureClassicLine(scale * pixels);
        double from = TitleMark.DesiredSize.Width + Fit.Grab;
        // The smallest window at the largest app size has room for the name, the folded box and the window's buttons, and for little between them.
        // When even that is too much, the gaps go first and then a little of the box, never the window's buttons.
        double between = wide / scale - TitleMark.DesiredSize.Width - CaptionButtons.DesiredSize.Width;
        double gap = between < SearchIconWidth + 4 ? 0 : between < SearchIconWidth + 20 ? 2 : 8, folded = Math.Clamp(between, SearchIconLeast, SearchIconWidth);
        if (TitleSearchHost.Margin.Left != gap) TitleSearchHost.Margin = new Thickness(gap, 0, gap, 0);
        double beside = CaptionButtons.DesiredSize.Width + TitleSearchHost.Margin.Left + TitleSearchHost.Margin.Right, to = wide / scale - beside;
        double more = CheckTabMore.Width;
        bool several = CheckTabs.Visibility == Visibility.Visible;
        double[] names = several ? NameWidths() : [Fit.Narrowest];
        int count = names.Length;

        bool used = TitleSearchBox.IsKeyboardFocusWithin || !string.IsNullOrEmpty(TitleSearchBox.Text);
        // A click on a tab takes the focus from the box. It changes once the pointer has left the tabs, or a tab would move away under the click.
        bool held = several && tabsInTitle && CheckTabs.IsMouseOver && tabsShown.Count == count;
        // In a small window at a large app size the box gives way before the window's buttons do.
        double full = Math.Clamp(to - TitleMark.DesiredSize.Width, folded, searchWidth);
        if (full < searchWidth && !used) full = folded;
        bool cover = used && full < Math.Min(SearchReadable, searchWidth);
        if (cover) full = Math.Clamp(to - (TitleMark.HasPiece ? Controls.AppMark.Art!.Icon.Width : TitlebarIcon.DesiredSize.Width) - TitleMark.Margin.Left, full, searchWidth);
        CoverName(cover);
        double search = held ? TitleSearchHost.Width : full;
        bool fits = Fits(search, out var strip, out double[] widths);
        if (!held && !used &&!(fits && strip.Shown == count && names.Zip(widths, (needs, has) => has >= needs - 0.5).All(whole => whole)))
            fits = Fits(search = folded, out strip, out widths);
        bool Fits(double box, out KillerFamily.Windowing.TitleTabStrip found, out double[] each) => Fit.Fit(from, to - box, names, TabEnds, 0, more, out found, out each);

        bool title = fits && TabsInTitleWanted;
        if (title != tabsInTitle) { tabsInTitle = title; PlaceTabs(); }
        if (!title || !several) search = full;
        if (Math.Abs(TitleSearchHost.Width - search) > 0.5) TitleSearchHost.Width = search;
        TitleSearchHint.Opacity = search <= SearchIconWidth ? 0 : 1;

        // The kit grows the whole bar: 98SE's is as tall as its tabs need, and the others' as the theme says. A tab starts under its top and ends on the
        // page. The page's edge is drawn in whole pixels, so at 150% each of its lines is two of them and not one and a half.
        double line = Math.Max(1, Math.Round(pixels, MidpointRounding.AwayFromZero) / pixels);
        double reach = ScaleHost.Margin.Top + (Classic ? Fit.ClassicFoot * Math.Max(line * appScale, classicLine * scale) : line * appScale);
        double tallest = TallAtOne;
        // A contrast theme can go on or off while the app is open, and its bar has no room over and under the name.
        bool contrast = SystemParameters.HighContrast;
        if (barFor != (tallest, appScale, Classic, contrast, pixels))
        {
            barFor = (tallest, appScale, Classic, contrast, pixels);
            barHeight = KillerFamily.Windowing.TitleBarSize.Grow(TitleBarParts, tallest, appScale, Classic);
        }
        double bar = barHeight;
        if (CaptionBar.Height != bar)
        {
            CaptionBar.Height = bar;
            // Trash Polka pins its ink to the window, and a taller bar moves what is under it.
            Dispatcher.BeginInvoke(new Action(Controls.ThemeMotif.Retune), System.Windows.Threading.DispatcherPriority.Loaded);
        }
        // The buttons end where the bar does, also where whole pixels made it another height than the theme's. 98SE's size is TitleBarSize's.
        if (Classic) { if (CaptionButtons.Resources.Contains("CaptionButtonHeight")) CaptionButtons.Resources.Remove("CaptionButtonHeight"); }
        else if (CaptionButtons.Resources["CaptionButtonHeight"] is not double fills || fills != bar / scale) CaptionButtons.Resources["CaptionButtonHeight"] = bar / scale;
        double tab = Classic ? ClassicTabHeight : title ? (bar + reach) / scale - Fit.Clear : 37;
        if (Resources["CheckTabHeight"] is not double tall || Math.Abs(tall - tab) > 0.001) Resources["CheckTabHeight"] = tab;
        // The bar has more room under the app's name than over it. This puts a tab's name on the app's line again. It is an even number of units more,
        // because half a pixel rounds another way in a tab without an X, and its name would stand beside the others' line.
        var room = new Thickness(10, 0, 6, title && !Classic && !contrast ? 3 : 1);
        if (Resources["CheckTabRoom"] is not Thickness has || has != room) Resources["CheckTabRoom"] = room;
        PlaceSideTabs();
        // 98SE's symbols are larger in the title bar, and a tab in a row of its own keeps its size.
        double symbol = title && TryFindResource("CaptionSymbolSize") is double inBar ? inBar : 14;
        if (Resources["CheckTabSymbolSize"] is not double drawn || drawn != symbol) Resources["CheckTabSymbolSize"] = symbol;
        double grown = title ? scale : 1;
        if (CheckTabHost.LayoutTransform is not ScaleTransform now || now.ScaleX != grown) CheckTabHost.LayoutTransform = new ScaleTransform(grown, grown);
        if (Resources["CheckTabRowEnds"] is not Thickness ends || ends.Bottom != RowFoot) SetRowEnds();
        var margin = title ? new Thickness(0, 0, (beside + search) * scale, -reach - RowFoot * scale) : new Thickness(Classic ? 0 : -RowHang, 0, 0, -RowFoot);
        if (Math.Abs(CheckTabHost.Margin.Bottom - margin.Bottom) > 0.1 || Math.Abs(CheckTabHost.Margin.Left - margin.Left) > 0.1 || Math.Abs(CheckTabHost.Margin.Right - margin.Right) > 0.1) CheckTabHost.Margin = margin;
        double width = title ? strip.TabWidth : double.NaN, whole = title ? strip.Width : double.NaN;
        // The row's width and not the host's: Windows scales an element's own size with its LayoutTransform, and Linux only what is inside.
        double row = strip.Shown < count ? whole - more : whole;
        if (!Near(CheckTabs.Width, row)) CheckTabs.Width = row;
        if (Resources["CheckTabWidth"] is not double was || !Near(was, width)) Resources["CheckTabWidth"] = width;
        // A tab with a long name has a width of its own, and so does one that gave it some of its own.
        var (leans, page) = several ? LeaningTabs(title && !Classic && !contrast, widths, pixels) : ([], double.NaN);
        for (int index = 0; several && index < count; index++)
        {
            if (CheckTabs.ItemContainerGenerator.ContainerFromIndex(index) is not ListBoxItem named) continue;
            double noName = besideName.TryGetValue(checkTabs[index], out object? others) ? (double)others - room.Left - room.Right : TabIcon;
            if (Lean(named, index < leans.Length ? leans[index] : null, Whole(widths[index], pixels), noName, room, pixels)) continue;
            bool own = title && !Near(widths[index], width);
            if (!own) { if (named.ReadLocalValue(WidthProperty) != DependencyProperty.UnsetValue) named.ClearValue(WidthProperty); }
            else if (!Near(named.Width, widths[index])) named.Width = widths[index];
        }
        var menu = title && strip.Shown < count ? Visibility.Visible : Visibility.Collapsed;
        if (CheckTabMore.Visibility != menu) CheckTabMore.Visibility = menu;

        // Whoever scrolls the row leaves it there. When the row, its tabs or the open one change, the open one comes back whole.
        // The tab's width is the one it is laid out with: another display scaling rounds it differently, and nine tabs make that five pixels. It is the width of
        // its slot, which stays the same while it leans.
        double laid = title && several && CheckTabs.SelectedIndex is >= 0 and var opened && opened < count ? Math.Round(Whole(widths[opened], pixels), 1) : 0;
        (object? Open, int At, int Count, double Row, double Tab, double Page) shown = (CheckTabs.SelectedItem, CheckTabs.SelectedIndex, count, Math.Round(CheckTabs.ActualWidth), laid, Math.Round(page));
        if (shown == tabsShown || CheckTabs.ActualWidth <= 0) return;
        tabsShown = shown;
        Dispatcher.BeginInvoke(new Action(ShowOpenTab), System.Windows.Threading.DispatcherPriority.Loaded);

        static bool Near(double a, double b) => double.IsNaN(a) ? double.IsNaN(b) : Math.Abs(a - b) < 0.01;
    }

    // A tab that would stand over the sidebar leans, so that its foot is on the page (KillerUI TitleTabs.LeanInPlace). It goes by where the tab is right now,
    // so this is asked again on every step of the scrolling. Everything is in the row's own units, and page is where the page begins. The sidebar with
    // icons only ends before the row does, and what has scrolled out there is cut off anyway.
    private (KillerFamily.Windowing.LeaningTab?[] Tabs, double Page) LeaningTabs(bool can, double[] widths, double pixels)
    {
        if (!can || sidebarCompact || !PageEdge.IsVisible || !CheckTabs.IsVisible || Resources["CheckTabRowEnds"] is not Thickness ends
            || CheckTabs.Template?.FindName("CheckTabScroll", CheckTabs) is not ScrollViewer row) return ([], double.NaN);
        Point? edge = PageEdge.TranslatePoint(new Point(0, 0), CheckTabs);
        if (edge is not { } at) return ([], double.NaN);
        return (Fit.LeanInPlace(ends.Left - row.HorizontalOffset, [.. widths.Select(width => Whole(width, pixels))], at.X, double.PositiveInfinity, CheckTabs.SelectedIndex), at.X);
    }

    // As wide as the tab is laid out.
    private static double Whole(double width, double pixels) => Math.Round(width * pixels) / pixels;

    // Leans a tab or stands it upright again, and says whether it leans. What it is narrower than its slot goes in front of it, so the row stays as
    // long as it was and the tabs after it stay where they are.
    private static bool Lean(ListBoxItem tab, KillerFamily.Windowing.LeaningTab? lean, double slot, double noName, Thickness room, double pixels)
    {
        var was = Controls.CutTab.GetLean(tab);
        // All of it is hidden inside its slot, because on Linux a hidden tab has no slot.
        var spot = tab.Template?.FindName("TabSpot", tab) as FrameworkElement;
        if (lean is null && was is null && spot?.Visibility != Visibility.Hidden && spot?.Visibility != Visibility.Collapsed) return false;
        var content = tab.Template?.FindName("TabContent", tab) as FrameworkElement;
        if (lean is null)
        {
            Controls.CutTab.SetLean(tab, null);
            tab.ClearValue(WidthProperty);
            tab.ClearValue(MarginProperty);
            spot?.ClearValue(VisibilityProperty);
            content?.ClearValue(MarginProperty);
            (tab.Template?.FindName("TabPicture", tab) as FrameworkElement)?.ClearValue(OpacityProperty);
            var close = tab.Template?.FindName("CheckTabClose", tab) as FrameworkElement;
            close?.ClearValue(OpacityProperty);
            close?.ClearValue(IsHitTestVisibleProperty);
            return false;
        }
        bool gone = lean.Width <= 0;
        // It begins on a whole pixel, or the layout would round it and its slot would change as it scrolls. Its edges stay where they are.
        double ahead = gone ? 0 : Whole(slot - lean.Width, pixels), wide = slot - ahead;
        if (!gone) (lean.Left, lean.Width) = (lean.Left + lean.Width - wide, wide);
        // A tab that is all the way over the sidebar is hidden and keeps the shape it had. Without a foot its corners are no numbers, and it would never be
        // drawn right again.
        if (!gone && (was is null || was.Open != lean.Open || Apart(was.Width, lean.Width) || Apart(was.Left, lean.Left) || Apart(was.Start[0].X, lean.Start[0].X) || Apart(was.Start[^1].X, lean.Start[^1].X)))
            Controls.CutTab.SetLean(tab, lean);
        if (Apart(tab.Width, wide)) tab.Width = wide;
        if (Apart(tab.Margin.Left, ahead)) tab.Margin = new Thickness(ahead, 0, 0, 0);
        if (spot is not null && spot.Visibility == Visibility.Visible == gone) spot.Visibility = gone ? Visibility.Hidden : Visibility.Visible;
        if (content is null) return true;
        // The icon is as far from the slanted edge as from an upright one, and stays for as long as all of it fits. The name gives way first and then the X,
        // which is gone once the name has no room left. From there on it keeps its place beside the icon, unseen, so the icon isn't squeezed.
        double before = gone ? room.Left : lean.NameFrom - lean.Left - (lean.Open ? Fit.LeanStroke : Fit.LeanClear) + room.Left;
        double has = wide - before - room.Right, after = wide - before - Math.Max(has, noName);
        if (Apart(content.Margin.Left, before) || Apart(content.Margin.Right, after) || content.Margin.Top != room.Top || content.Margin.Bottom != room.Bottom) content.Margin = new Thickness(before, room.Top, after, room.Bottom);
        // The last of the icon goes while it crosses the space that an upright tab has at its end.
        Show("TabPicture", Math.Clamp((has + room.Right - TabIcon) / room.Right, 0, 1));
        Show("CheckTabClose", Math.Clamp((has - noName) / 20, 0, 1));
        return true;

        void Show(string name, double much)
        {
            if (tab.Template?.FindName(name, tab) is not FrameworkElement part) return;
            if (Apart(part.Opacity, much)) part.Opacity = much;
            // The icon never takes a click.
            if (name == "CheckTabClose" && part.IsHitTestVisible != much > 0) part.IsHitTestVisible = much > 0;
        }
        static bool Apart(double a, double b) => !(Math.Abs(a - b) < 0.001);
    }

    private const double TabIcon = 20;

    // What each tab needs to show its whole name, up to the widest a tab gets for its name. A tab that leans has less room for it and needs the same.
    private double[] NameWidths()
    {
        var needs = new double[checkTabs.Count];
        var room = Resources["CheckTabRoom"] is Thickness has ? has : default;
        for (int index = 0; index < needs.Length; index++)
        {
            needs[index] = Fit.Widest;   // not laid out yet
            if (CheckTabs.ItemContainerGenerator.ContainerFromIndex(index) is not ListBoxItem { Template: { } parts } tab || parts.FindName("TabTitleClip", tab) is not Border clip
                || parts.FindName("TabTitle", tab) is not TextBlock name || parts.FindName("TabContent", tab) is not FrameworkElement content) continue;
            // Everything in the tab but its name. Once the name has no room at all, it is what it was before.
            if (clip.ActualWidth > 0) besideName.AddOrUpdate(checkTabs[index], content.ActualWidth - clip.ActualWidth + room.Left + room.Right);
            if (besideName.TryGetValue(checkTabs[index], out object? beside)) needs[index] = Math.Clamp((double)beside + name.ActualWidth, Fit.Narrowest, Fit.Named);
        }
        return needs;
    }

    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<CheckTab, object> besideName = [];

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
        // Its slot counts, also while it leans, and the sidebar covers the start of the row.
        double ends = TabEnds / 2, left = at.X - shown.Margin.Left - Math.Max(ends, double.IsNaN(tabsShown.Page) ? 0 : tabsShown.Page), right = at.X + shown.ActualWidth + ends - row.ViewportWidth;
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
