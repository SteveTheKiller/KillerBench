using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KillerBench.Engine.Workflows;
using KillerBench.Services;
using KillerBench.Shell;
using static BenchWindow;

/// <summary>The tabs stand in the title bar, between the app's name and the search box, in every theme, and the open one runs into its page.
/// In 98SE each is a raised Windows 98 tab, and the search box stands on the buttons' line.</summary>
internal static class TitleTabsChecks
{
    internal static int Run()
    {
        using var desk = new FakeDesk { Elevated = true };
        return BenchWindow.Run(desk, window =>
        {
            double home = Place(window, Named<FrameworkElement>(window, "OverviewPage")).Top;
            Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 1;
            Pump(200);
            Corners(window);
            Grows(window);
            EndsOverFooter(window);
            AreasScroll(window);
            foreach (var theme in new[] { Theme.Dark, Theme.Light })
            {
                ThemeManager.Apply(theme);
                Pump(300);
                Stands(window, theme.ToString());
                if (theme == Theme.Dark) Same(theme + ": the page starts where Home's does", home.ToString("0.#"), Page(window).Top.ToString("0.#"));
            }
            ThemeManager.Apply(Theme.Dark);
            // The empty part of the title bar still moves the window, so it isn't the tabs'.
            var bar = Place(window, Named<FrameworkElement>(window, "CaptionBar"));
            var search = Named<FrameworkElement>(window, "TitleSearchHost");
            var tabs = Named<ListBox>(window, "CheckTabs");
            double free = (Place(window, Named<FrameworkElement>(window, "TitleMark")).Right + Place(window, Tab(tabs, 0)).Left) / 2;
            Expect(window.InputHitTest(new Point(free, bar.Top + bar.Height / 2)) is DependencyObject hit && !Inside(hit, tabs), "The empty part of the title bar isn't the tabs'.");
            MarkMoves(window);

            double full = search.ActualWidth;
            foreach (var kind in new[] { WorkflowKind.WindowsUpdate, WorkflowKind.Network, WorkflowKind.Printing }) { Invoke(window, "OpenCheck", kind); Pump(150); }
            Stands(window, "Four tabs");
            Expect(Place(window, Tab(tabs, 3)).Right <= Place(window, search).Left, "Four tabs fit beside the search box.");
            UpdateIsWhole(window, tabs);
            ThemeManager.Apply(Theme.SE98);
            foreach (int open in new[] { 0, 1, 3 }) { tabs.SelectedIndex = open; Pump(300); Stands(window, $"98SE with tab {open + 1} open"); Classic(window, tabs, open); }
            // 98SE has its film grain on white only, so the gray open tab and its gray page stay clean.
            bool before = FilmGrain.Enabled;
            FilmGrain.Initialize();   // as App.OnStartup does
            foreach (bool grain in new[] { true, false, true })
            {
                FilmGrain.Set(grain);
                Pump(300);
                var at = Pixels(window);
                Rect tab = Place(window, Tab(tabs, 3)), page = Page(window);
                int Colors(double left, double top) => Enumerable.Range(0, 6 * 14).Select(i => at(left + i % 6, top + i / 6)).Distinct().Count();
                int onTab = Colors(tab.Left + 3, tab.Top + 6), onPage = Colors(page.Left + 4, page.Top + 6);
                Expect(onTab == 1 && onPage == 1,$"98SE with film grain {(grain ? "on" : "off")}: the open tab has {onTab} shades and its page {onPage}.");
            }
            FilmGrain.Set(before);
            ThemeManager.Apply(Theme.Dark);
            Pump(300);

            foreach (var kind in new[] { WorkflowKind.BitLocker, WorkflowKind.Services, WorkflowKind.Privacy, WorkflowKind.DeviceProblems }) { Invoke(window, "OpenCheck", kind); Pump(150); }
            Expect(search.ActualWidth < full && search.ActualWidth >= 30, $"The search box makes room for many tabs and keeps its icon. It went from {full:0} to {search.ActualWidth:0}.");
            Stands(window, "Eight tabs");
            var last = Place(window, Tab(tabs, 7));
            Expect(last.Right <= Place(window, tabs).Right - 11.5, $"The tab at the end of the row has room for its shadow. It ends at {last.Right:0}, the row at {Place(window, tabs).Right:0}.");
            Expect(last.Right <= Place(window, search).Left + 0.5,$"The tab that was opened last is scrolled into view. It ends at {last.Right:0}, and the search box starts at {Place(window, search).Left:0}.");
            bool cut = tabs.Template.FindName("CheckTabScroll", tabs) is ScrollViewer { ScrollableWidth: > 0.5 };
            Same("The menu with every tab shows when the row can't hold them", cut.ToString(), Named<FrameworkElement>(window, "CheckTabMore").IsVisible.ToString());
            Named<TextBox>(window, "TitleSearchBox").Focus();
            Pump(200);
            Expect(search.ActualWidth >= full - 1, "The search box is as wide as before while somebody types in it.");
            tabs.Focus();
            Shadow(window, tabs);

            Size screen = new(window.ActualWidth, window.ActualHeight);
            foreach (double scale in new[] { 0.8, 1.5, 2.5 })
            {
                Invoke(window, "SetAppScale", scale);
                OnSmallScreen(window, screen.Width, screen.Height);
                Pump(300);
                // The whole bar grows, so at 250% no tab fits beside its other parts, and the tabs have a row of their own under it.
                if (scale < 2) Stands(window, $"At {scale:P0}");
                else Expect(Place(window, tabs).Top >= Place(window, Named<FrameworkElement>(window, "CaptionBar")).Bottom, $"At {scale:P0} the tabs stand in a row of their own.");
                Rect open = Place(window, Tab(tabs, 7)), row = Place(window, tabs);
                Expect(open.Left >= row.Left - 1 && open.Right <= row.Right + 2 * scale + 1, $"At {scale:P0} the open tab is still whole. It goes from {open.Left:0} to {open.Right:0}, the row from {row.Left:0} to {row.Right:0}.");
            }
            Invoke(window, "SetAppScale", 1.0);
            window.FlowDirection = FlowDirection.RightToLeft;
            Pump(300);
            Stands(window, "From the right");
            window.FlowDirection = FlowDirection.LeftToRight;
            WholeNames(window, tabs);
        }, "the tabs stand in the title bar beside the app's name, the open one runs into its page, the search box makes room for them, and the empty part still moves the window.");
    }

    // The tabs keep no room free to move the window by, so the app's icon and its name do that, in 98SE's plain title bar too. A press on either one
    // has to reach the title bar, whose handler starts the move.
    internal static void MarkMoves(MainWindow window)
    {
        var caption = Named<Grid>(window, "CaptionBar");
        int presses = 0;
        System.Windows.Input.MouseButtonEventHandler press = (_, _) => presses++;
        caption.MouseLeftButtonDown += press;
        foreach (var theme in new[] { Theme.SE98, Theme.Light, Theme.Dark })
        {
            ThemeManager.Apply(theme);
            Pump(300);
            Rect mark = Place(window, Named<FrameworkElement>(window, "TitleMark"));
            foreach (var (part, x) in new[] { ("icon", mark.Left + 12), ("name", mark.Left + mark.Width * 0.6), ("name's end", mark.Right - 10) })
            {
                presses = 0;
                (window.InputHitTest(new Point(x, mark.Top + mark.Height / 2)) as UIElement)?.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left) { RoutedEvent = System.Windows.Input.Mouse.MouseDownEvent });
                Expect(presses == 1, $"{theme}: a press on the app's {part} moves the window.");
            }
        }
        caption.MouseLeftButtonDown -= press;
    }

    // The open tab has its shadow on both sides, with the sidebar's names showing and without them, in a full title bar too.
    private static void Shadow(MainWindow window, ListBox tabs)
    {
        double wide = window.Width;
        int was = tabs.SelectedIndex;
        ThemeManager.Apply(Theme.Light);
        foreach (double width in new[] { wide, 880 })
        {
            window.Width = width;
            foreach (int open in new[] { 0, 1 })
            {
                tabs.SelectedIndex = open;
                Pump(400);
                var with = Pixels(window);
                window.Resources["PaneShadowOpacity"] = 0.0;
                Pump(200);
                var without = Pixels(window);
                window.Resources.Remove("PaneShadowOpacity");
                Pump(200);
                int Dark(double x, double y) => Convert.ToInt32(without(x, y)[2..4], 16) - Convert.ToInt32(with(x, y)[2..4], 16);
                Rect tab = Place(window, Tab(tabs, open)), page = Page(window);
                double middle = tab.Top + tab.Height / 2;
                // A cut tab leans past its box by a few pixels, so the shadow is measured from the edge that is drawn.
                int Beside(double inside, int way)
                {
                    int edge = 0;
                    while (edge < 14 && Dark(inside + way * edge, middle) == 0) edge++;
                    return Dark(inside + way * (edge + 2), middle);
                }
                int left = Beside(tab.Left + 5, -1), right = Beside(tab.Right - 6, 1), on = Dark(tab.Left + 5, middle);
                string when = $"{width:0} wide, tab {open + 1} open, which starts {tab.Left - page.Left:0} from the page's left side";
                Expect(left >= 8 && right >= 8 && Math.Abs(left - right) <= 6 && on == 0, $"{when}: the tab has the same shadow on both sides and none on it. It is {left} on the left, {right} on the right and {on} on it.");
            }
        }
        window.Width = wide;
        tabs.SelectedIndex = was;
        ThemeManager.Apply(Theme.Dark);
        Pump(400);
    }

    // Room that is left in the title bar goes to the names that need it, up to 240 a tab and most to the longest. No tab goes into the menu for that.
    // A name that is still too long fades and scrolls.
    private static void WholeNames(MainWindow window, ListBox tabs)
    {
        var workflows = WorkflowCatalog.All.Select(item => item.Kind).Distinct().ToArray();
        double usual = window.Width;
        window.Width = 1300;
        foreach (var locale in Enum.GetValues<Locale>())
        {
            LocaleManager.Apply(locale);
            foreach (var kind in workflows.OrderByDescending(kind => Width(KillerBench.Controls.LocalizedText.Workflow(kind))).Take(3).Reverse()) Invoke(window, "OpenCheck", kind);
            while (tabs.Items.Count > 4) Invoke(window, "OnCheckTabClose", new Border { DataContext = tabs.Items[1] }, new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Pump(200);
            double free = Place(window, Tab(tabs, 0)).Left - Place(window, Named<FrameworkElement>(window, "TitleMark")).Right - 8;   // beyond the gap after the app's name
            var sizes = new List<(double Need, double Has)>();
            for (int index = 0; index < tabs.Items.Count; index++)
            {
                var tab = Tab(tabs, index);
                var name = Descendants(tab).OfType<TextBlock>().Single(part => part.Name == "TabTitle");
                var clip = Descendants(tab).OfType<Border>().Single(part => part.Name == "TabTitleClip");
                double need = tab.ActualWidth - clip.ActualWidth + name.ActualWidth;
                sizes.Add((need, tab.ActualWidth));
                Same($"{locale}: the tab's tooltip has its whole name", name.Text, tab.ToolTip as string ?? "none");
                Expect(name.ActualWidth <= clip.ActualWidth + 0.5 || Math.Abs(tab.ActualWidth - 240) < 0.5 || free < 14, $"{locale}: {name.Text} needs a tab of {need:0} and has {tab.ActualWidth:0}, with {free:0} free.");
                Expect(tab.ActualWidth <= Math.Max(165, Math.Min(240, need)) + 0.5, $"{locale}: no tab is wider than its name needs. {name.Text} needs {need:0} and has {tab.ActualWidth:0}.");
                Expect(name.ActualWidth <= clip.ActualWidth + 0.5 == (clip.OpacityMask is null), $"{locale}: only a name that is cut off fades. {name.Text} {(clip.OpacityMask is null ? "doesn't" : "does")}.");
            }
            Shares(tabs, locale.ToString());
            var ranked = sizes.OrderBy(size => size.Need).ToList();
            Expect(ranked.Zip(ranked.Skip(1), (shorter, longer) => longer.Has >= shorter.Has - 0.5).All(right => right), $"{locale}: a longer name has the wider tab. {string.Join(", ", ranked.Select(size => $"{size.Need:0} has {size.Has:0}"))}.");
            Expect(sizes.Max(size => size.Has) > 165.5, $"{locale}: a long name gets more than the family's 165. The widest tab has {sizes.Max(size => size.Has):0}.");
            // Four tabs need 400 at the least, and the title bar has more. Whole pixels can make them one or two wider than the row.
            Expect(tabs.Template.FindName("CheckTabScroll", tabs) is ScrollViewer { ScrollableWidth: < 2.5 } && !Named<FrameworkElement>(window, "CheckTabMore").IsVisible,
                $"{locale}: all four tabs show. The row goes on for {(tabs.Template.FindName("CheckTabScroll", tabs) as ScrollViewer)?.ScrollableWidth:0.##}, the tabs have {string.Join(", ", sizes.Select(size => $"{size.Has:0.##}"))}.");
            Rect last = Place(window, Tab(tabs, tabs.SelectedIndex)), row = Place(window, tabs);
            Expect(last.Left >= row.Left - 0.5 && last.Right <= row.Right + 0.5, $"{locale}: the open tab shows whole. It goes from {last.Left:0} to {last.Right:0}, the row from {row.Left:0} to {row.Right:0}.");
        }
        LocaleManager.Apply(Locale.EnUS);
        // Narrower and narrower, all four stay until each has 100, and only then does one go into the menu.
        foreach (double width in new[] { 1100, 940, 880 })
        {
            window.Width = width;
            Pump(300);
            // Whole pixels can make the four one or two wider than the row.
            Expect(tabs.Template.FindName("CheckTabScroll", tabs) is ScrollViewer { ScrollableWidth: < 2.5 } && !Named<FrameworkElement>(window, "CheckTabMore").IsVisible,
                $"{width} wide: all four tabs show. They have {string.Join(", ", Enumerable.Range(0, tabs.Items.Count).Select(index => $"{Tab(tabs, index).ActualWidth:0}"))}.");
            Shares(tabs, $"{width} wide");
            Expect(Place(window, Tab(tabs, 0)).Left - Place(window, Named<FrameworkElement>(window, "TitleMark")).Right >= 7, $"{width} wide: the tabs stay clear of the app's name.");
        }
        window.Width = usual;
        Pump(300);

        double Width(string text) { var block = new TextBlock { Text = text, FontSize = 12.5 }; block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); return block.DesiredSize.Width; }
    }

    // Diagnostics, Windows Update, Network and Printing in a window 1100 wide: the short names give Windows Update what it lacks.
    internal static void UpdateIsWhole(MainWindow window, ListBox tabs)
    {
        double usual = window.Width;
        window.Width = 1100;
        Pump(300);
        Shares(tabs, "Four tabs, 1100 wide");
        var (name, need, has) = Sizes(tabs).Single(size => size.Name == "Windows Update");
        Expect(has >= need - 0.5, $"1100 wide: {name} is whole. It needs {need:0.#} and has {has:0.#}. All: {string.Join(", ", Sizes(tabs).Select(size => $"{size.Name} {size.Has:0.#}"))}.");
        window.Width = usual;
        Pump(300);
    }

    // No name is cut off while another tab has more than 120 and more than its own name needs. Whole pixels can make a tab one wider.
    private static void Shares(ListBox tabs, string when)
    {
        var sizes = Sizes(tabs);
        var cut = sizes.Where(size => size.Has < Math.Min(240, size.Need) - 1).ToArray();
        var spare = sizes.Where(size => size.Has > Math.Max(120, size.Need) + 1).ToArray();
        Expect(cut.Length == 0 || spare.Length == 0, $"{when}: a tab with room to spare gives it to a name that is cut off. {string.Join(", ", sizes.Select(size => $"{size.Name} needs {size.Need:0.#} and has {size.Has:0.#}"))}.");
    }

    private static (string Name, double Need, double Has)[] Sizes(ListBox tabs) => [.. Enumerable.Range(0, tabs.Items.Count).Select(index =>
    {
        var tab = Tab(tabs, index);
        var name = Descendants(tab).OfType<TextBlock>().Single(part => part.Name == "TabTitle");
        return (name.Text, tab.ActualWidth - Descendants(tab).OfType<Border>().Single(part => part.Name == "TabTitleClip").ActualWidth + name.ActualWidth, tab.ActualWidth);
    })];

    // Windows 98's numbers. A closed tab is raised and gray, with a light left edge, two dark lines on the right and the page's light top line
    // under it. The open one is two lines taller, two wider on each side, over its neighbors, and nothing crosses between it and its page.
    private static void Classic(MainWindow window, ListBox tabs, int open)
    {
        string when = $"98SE with tab {open + 1} open";
        var at = Pixels(window);
        Rect minimize = Place(window, Named<Panel>(window, "CaptionButtons").Children.OfType<Button>().First()), search = Place(window, Named<FrameworkElement>(window, "TitleSearchBox"));
        Same($"{when}: the search box is as tall as the title bar's buttons and on their line", $"{minimize.Top:0.#} {minimize.Height:0.#}", $"{search.Top:0.#} {search.Height:0.#}");
        double page = Math.Round(Page(window).Top);
        string Across(double from, double y) => string.Join(" ", Enumerable.Range(0, 3).Select(i => at(from + i, y)));
        string Down(double x, double from, int count) => string.Join(" ", Enumerable.Range(0, count).Select(i => at(x, from + i)));
        for (int index = 0; index < tabs.Items.Count; index++)
        {
            var place = Place(window, Tab(tabs, index));
            bool isOpen = index == open;
            double left = Math.Round(place.Left) - (isOpen ? 2 : 0), right = Math.Round(place.Right) + (isOpen ? 2 : 0), top = Math.Round(place.Top) + (isOpen ? 0 : 2), middle = Math.Round(place.Top) + 12;
            // The family's closed tabs are darker than the open one.
            string face = isOpen ? "c0c0c0" : "9f9f9f", which = $"{when}, tab {index + 1}: ";
            Same(which + "its top", $"ffffff dfdfdf {face}", Down(left + 6, top, 3));
            Expect(at(left + 6, top - 1) is not ("ffffff" or "dfdfdf" or "c0c0c0"), which + "the title bar shows over it.");
            // The open tab lies over the edges of both its neighbors.
            if (index != open + 1) Same(which + "its left edge", $"ffffff dfdfdf {face}", Across(left, middle));
            if (index != open - 1) Same(which + "its right edge", $"{face} 808080 000000", Across(right - 3, middle));
            Same(which + "its foot", isOpen ? "c0c0c0 c0c0c0 c0c0c0 c0c0c0" : "9f9f9f ffffff dfdfdf c0c0c0", Down(left + 20, page - 1, 4));
        }
    }

    // The title bar grows with the app as one piece, as in the other apps: 34 high, and 27 in 98SE, times the app's size. In 98SE its buttons and the
    // search box fill it, with as much over them as under them and right of Close. KillerScan has 25 x 23 at 100%, 37 x 34 at 150 and 50 x 46 at 200.
    private static void Grows(MainWindow window)
    {
        double wide = window.Width, high = window.Height;
        window.Width = 1900;
        window.Height = 700;
        foreach (var theme in new[] { Theme.SE98, Theme.Dark, Theme.Light })
        {
            ThemeManager.Apply(theme);
            bool classic = theme == Theme.SE98;
            var whole = new Dictionary<string, Size>();
            foreach (double size in new[] { 1, 0.7, 0.85, 1.1, 1.25, 1.5, 1.75, 2, 2.5, 1 })
            {
                Invoke(window, "SetAppScale", size);
                Pump(300);
                string when = $"{theme} at {size:P0}: ";
                Rect bar = Place(window, Named<FrameworkElement>(window, "CaptionBar"));
                Expect(Math.Abs(bar.Height - (classic ? 27 : 34) * size) < 1.01 && Math.Abs(bar.Height - Math.Round(bar.Height)) < 0.01, $"{when}the title bar is {bar.Height:0.##} high.");
                // Killendar's, whose bar is as tall. KillerScan's has 35 and 40 at 125 and 150%, because its scan button is rounded first.
                if (classic && size is 1 or 1.25 or 1.5 or 2 or 2.5) Same(when + "height", size switch { 1 => "27", 1.25 => "34", 1.5 => "41", 2 => "54", _ => "68" }, $"{bar.Height:0.##}");
                foreach (string name in new[] { "TitlebarIcon", "TitleMark", "TitleSearchBox", "CaptionButtons" })
                {
                    Size now = Place(window, Named<FrameworkElement>(window, name)).Size;
                    if (!whole.TryGetValue(name, out var first)) { whole[name] = now; continue; }
                    Expect(Math.Abs(now.Height - first.Height * size) <= 2.5, $"{when}{name} is {now.Height:0.#} high and {first.Height:0.#} at 100%.");
                    // The box gives its room to the tabs, and the name and the buttons are whole pixels wide.
                    // 98SE's name is set in whole pixels at 100% and smoothly at the other sizes, which is narrower.
                    if (name != "TitleSearchBox" && !(classic && name == "TitleMark")) Expect(Math.Abs(now.Width - first.Width * size) <= 6, $"{when}{name} is {now.Width:0.#} wide and {first.Width:0.#} at 100%.");
                }
                Rect close = Place(window, Named<Panel>(window, "CaptionButtons").Children.OfType<Button>().Last()), box = Place(window, Named<FrameworkElement>(window, "TitleSearchBox"));
                if (classic)
                {
                    double edge = Math.Floor(2 * size + 0.5);
                    Same(when + "blue over, under and right of Close", $"{edge} {edge} {edge}", $"{Math.Round(close.Top - bar.Top)} {Math.Round(bar.Bottom - close.Bottom)} {Math.Round(bar.Right - close.Right)}");
                    Same(when + "Close", $"{bar.Height - edge} x {bar.Height - 2 * edge}", $"{close.Width:0.##} x {close.Height:0.##}");
                }
                else Same(when + "Close fills the title bar", $"{bar.Top:0.#} {bar.Bottom:0.#}", $"{close.Top:0.#} {close.Bottom:0.#}");
                // The footer grows the same way, with its texts, and the page ends over it, or at most two pixels lower (EndsOverFooter).
                Rect corner = Place(window, Named<FrameworkElement>(window, "FooterCell")), page = Place(window, Named<FrameworkElement>(window, "ToolCard"));
                double words = Place(window, Named<FrameworkElement>(window, "StatusLabel")).Height;
                if (size == 1) whole.TryAdd("StatusLabel", new Size(0, words));
                // 98SE's cell stands 2 in from the footer's top and foot.
                Expect(Math.Abs(corner.Height - (classic ? 20 : 24) * size) < 1.01 &&Math.Abs(words - whole["StatusLabel"].Height * size) < 1.01 && page.Bottom <= corner.Top + (size == 1 ? 0.01 : 1.5), $"{when}the footer is {corner.Height:0.##} high, its words {words:0.#}, and the page ends at {page.Bottom:0.#} over {corner.Top:0.#}.");
                Expect(box.Top > bar.Top && box.Bottom < bar.Bottom, $"{when}the search box is inside the title bar. It goes from {box.Top:0.#} to {box.Bottom:0.#}, the title bar from {bar.Top:0.#} to {bar.Bottom:0.#}.");
                if (Environment.GetEnvironmentVariable("TITLE_TABS_OUT") is { Length: > 0 } folder) Save(window, System.IO.Path.Combine(folder, $"grows-{theme}-{size * 100:0}.png"));
            }
        }
        // On a screen as small as the smallest window, the largest size still has all its buttons.
        foreach (var theme in new[] { Theme.SE98, Theme.Dark })
        {
            ThemeManager.Apply(theme);
            Invoke(window, "SetAppScale", 2.5);
            OnSmallScreen(window, 800, 500);
            Pump(300);
            Rect bar = Place(window, Named<FrameworkElement>(window, "CaptionBar")), buttons = Place(window, Named<FrameworkElement>(window, "CaptionButtons")), box = Place(window, Named<FrameworkElement>(window, "TitleSearchHost"));
            Expect(buttons.Right <= bar.Right + 0.5 && box.Right <= buttons.Left && box.Left >= Place(window, Named<FrameworkElement>(window, "TitleMark")).Right - 0.5, $"{theme} at 250% in the smallest window: the search box goes from {box.Left:0} to {box.Right:0} and the buttons from {buttons.Left:0} to {buttons.Right:0}, and the title bar ends at {bar.Right:0}.");
            if (Environment.GetEnvironmentVariable("TITLE_TABS_OUT") is { Length: > 0 } folder) Save(window, System.IO.Path.Combine(folder, $"small-{theme}.png"));
            // Somebody who types there can read it, and the name is back afterward.
            var words = Named<TextBox>(window, "TitleSearchBox");
            words.Text = "disk";
            Pump(500);
            box = Place(window, words);
            double text = (words.ViewportWidth) * 2.5;
            Expect(text > 150 && box.Right <= Place(window, Named<FrameworkElement>(window, "CaptionButtons")).Left + 0.5, $"{theme} at 250% in the smallest window: {text:0} px for what is typed, and the box goes from {box.Left:0} to {box.Right:0}.");
            if (Environment.GetEnvironmentVariable("TITLE_TABS_OUT") is { Length: > 0 } typed) Save(window, System.IO.Path.Combine(typed, $"typed-{theme}.png"));
            if (Environment.GetEnvironmentVariable("TITLE_TABS_OUT") is { Length: > 0 } list && Named<System.Windows.Controls.Primitives.Popup>(window, "TitleSearchPopup") is { IsOpen: true, Child: { } card } && PresentationSource.FromVisual(card)?.RootVisual is FrameworkElement whole) Save(whole,System.IO.Path.Combine(list, $"found-{theme}.png"));
            words.Clear();
            Pump(300);
            Expect(Named<Panel>(window, "LogoBar").Children.Cast<UIElement>().All(part => part.Opacity == 1) && Named<KillerBench.Controls.AppMark>(window, "TitleMark").Shows == KillerBench.Controls.AppMarkPart.Whole &&Place(window, Named<FrameworkElement>(window, "TitleSearchHost")).Left >= Place(window, Named<FrameworkElement>(window, "TitleMark")).Right - 0.5, $"{theme}: the name is back after a search.");
        }
        Invoke(window, "SetAppScale", 1.0);
        window.Width = wide;
        window.Height = high;
        Pump(200);
    }

    /// <summary>The smallest window grows with the app and stops at the screen. This is what is left on a screen of this size.</summary>
    internal static void OnSmallScreen(Window window, double width, double height) =>
        (window.MinWidth, window.MinHeight, window.Width, window.Height) = (Math.Min(window.MinWidth, width), Math.Min(window.MinHeight, height), width, height);

    // Off 100% the page can end up to a pixel and a half under the footer's top, whatever the window's height. The footer's grain stays off its bottom line.
    private static void EndsOverFooter(MainWindow window)
    {
        double wide = window.Width, high = window.Height;
        window.Width = 1900;
        foreach (var theme in new[] { Theme.SE98, Theme.Light, Theme.TrashPolka, Theme.Dark })
        {
            ThemeManager.Apply(theme);
            foreach (double size in new[] { 1, 0.85, 1.25, 1.5, 1.75, 2.5 })
            {
                Invoke(window, "SetAppScale", size);
                double start = Math.Max(700, window.MinHeight);
                foreach (int more in new[] { 0, 1, 2, 3, 4 })
                {
                    window.Height = start + more;
                    Pump(60);
                    double page = Place(window, Named<FrameworkElement>(window, "ToolCard")).Bottom, footer = Place(window, Named<FrameworkElement>(window, "FooterParts")).Top, grain = Place(window, Named<FrameworkElement>(window, "FooterGrain")).Top;
                    Expect(grain >= page - 0.01 && grain >= footer && grain <= Math.Max(footer, page + 1), $"{theme} at {size:P0} in a window {window.ActualHeight:0.#} high: the page ends at {page:0.##}, the footer starts at {footer:0.##} and its grain at {grain:0.##}.");
                    if (size == 2.5 && more == 2 && Environment.GetEnvironmentVariable("TITLE_TABS_OUT") is { Length: > 0 } folder) Save(window, System.IO.Path.Combine(folder, $"foot-{theme}.png"));
                }
            }
        }
        Invoke(window, "SetAppScale", 1.0);
        window.Width = wide;
        window.Height = high;
        Pump(200);
    }

    // Where the areas need a scrollbar, it stays off the page and the open area still runs into it.
    private static void AreasScroll(MainWindow window)
    {
        double wide = window.Width, high = window.Height;
        var list = Named<ListBox>(window, "CategoryList");
        foreach (var theme in new[] { Theme.SE98, Theme.Dark, Theme.Light })
            foreach (var (width, height, size) in new[] { (1000, 520, 1.0), (1900, 700, 1.25), (1900, 1000, 1.8), (1900, 1000, 2.0), (1900, 1000, 2.1), (1900, 1000, 1.0) })
            {
                ThemeManager.Apply(theme);
                window.Width = width;
                window.Height = height;
                Invoke(window, "SetAppScale", size);
                list.ScrollIntoView(list.SelectedItem);
                Pump(300);
                string when = $"{theme} in {width}x{height} at {size:P0}: ";
                var bar = Descendants(list).OfType<System.Windows.Controls.Primitives.ScrollBar>().FirstOrDefault(part => part.IsVisible && part.Orientation == Orientation.Vertical);
                Expect(bar is null == (height == 1000 && size == 1), $"{when}the areas {(bar is null ? "have no" : "have a")} scrollbar.");
                double page = Place(window, Named<FrameworkElement>(window, "ToolCard")).Left;
                var open = (ListBoxItem)list.ItemContainerGenerator.ContainerFromItem(list.SelectedItem);
                Expect(Place(window, open).Right >= page, $"{when}the open area ends at {Place(window, open).Right:0.#} and its page starts at {page:0.#}.");
                if (Environment.GetEnvironmentVariable("TITLE_TABS_OUT") is { Length: > 0 } folder) Save(window, System.IO.Path.Combine(folder, $"areas-{theme}-{height}-{size * 100:0}.png"));
                if (bar is null) continue;
                Rect track = Place(window, bar);
                Expect(track.Right <= page, $"{when}the scrollbar ends at {track.Right:0.#} and the page starts at {page:0.#}.");
                foreach (var dot in Descendants(open).OfType<System.Windows.Shapes.Ellipse>().Where(part => part.Name == "CategoryDot"))
                {
                    var before = dot.Visibility;
                    dot.Visibility = Visibility.Visible;
                    window.UpdateLayout();
                    Expect(Place(window, dot).Right <= track.Left, $"{when}the state's dot ends at {Place(window, dot).Right:0.#} and the scrollbar starts at {track.Left:0.#}.");
                    dot.Visibility = before;
                }
            }
        Invoke(window, "SetAppScale", 1.0);
        window.Width = wide;
        window.Height = high;
        Pump(200);
    }

    // Both of 98SE's top corners are cut at every app size, on whole pixels. Half a pixel off, the right one's black line fills its cut, and it looks square.
    private static void Corners(MainWindow window)
    {
        ThemeManager.Apply(Theme.SE98);
        Invoke(window, "OpenCheck", WorkflowKind.WindowsUpdate);
        var tabs = Named<ListBox>(window, "CheckTabs");
        double usual = window.Width;
        foreach (double size in new[] { 0.7, 0.71, 0.72, 0.73, 0.75, 0.77, 0.8, 0.83, 0.85, 0.9, 0.95, 1.05, 1.1, 1.25, 1.4, 1.5, 1.0 })
        {
            Invoke(window, "SetAppScale", size);
            window.Width = usual + size * 100 % 7;
            Pump(300);
            var at = Pixels(window);
            var place = Place(window, Tab(tabs, 1));
            int line = (int)Math.Max(1, Math.Round(size)), left = (int)Math.Round(place.Left) - 2 * line, right = (int)Math.Round(place.Right) + 2 * line, top = (int)Math.Round(place.Top);
            string bar = at(right + 3, top + 1), when = $"98SE at {size:P0}, the open tab at {place.Top:0.##}: ";
            string Row(int from, int count, int y) => string.Join(" ", Enumerable.Range(0, count).Select(i => at(from + i, y)).Select(color => Near(color, bar) ? "bar" : color));
            if (Environment.GetEnvironmentVariable("TITLE_TABS_OUT") is { Length: > 0 } folder) Save(window, System.IO.Path.Combine(folder, $"corners-{size * 100:0}.png"));
            Same(when + "over it", "bar bar bar", Row(right - 3 * line, 3, top - 1));
            Same(when + "the right corner's first row", "ffffff bar bar", Row(right - 3 * line, 3 * line, top).Replace("bar bar bar bar", "bar bar").Replace("ffffff ffffff", "ffffff"));
            Same(when + "the right corner's second row", "000000 bar", string.Join(" ", new[] { right - 2 * line, right - line }.Select(x => Row(x, 1, top + line))));
            Same(when + "its right edge", "808080 000000 bar", string.Join(" ", new[] { right - 2 * line, right - line, right }.Select(x => Row(x, 1, top + 5 * line))));
            string[] down = [.. Enumerable.Range(-2, 6).Select(y => at(left + 8 * line, Math.Round(Page(window).Top) + y))];
            Expect(down.All(color => color == "c0c0c0"), $"{when}nothing crosses between it and its page. The rows there: {string.Join(" ", down)}");
            Same(when + "its left edge", "ffffff dfdfdf", string.Join(" ", new[] { left, left + line }.Select(x => Row(x, 1, top + 5 * line))));
        }
        // How many pixels below the top of the title bar KillerScan's open tab starts at each display scaling. It starts there in KillerBench too.
        foreach (var (display, right) in new[] { (1.25, 2), (1.5, 4), (2, 4), (1.0, 2) })
        {
            VisualTreeHelper.SetRootDpi(window, new DpiScale(display, display));
            Again(window);
            Pump(300);
            double under = (Place(window, Tab(tabs, 1)).Top - Place(window, Named<FrameworkElement>(window, "CaptionBar")).Top) * display;
            Expect(Math.Abs(under - right) < 0.6, $"98SE at {display:P0} display scaling: the open tab starts {under:0.##} pixels below the top of the title bar, and {right} is right.");
            // The open area in the sidebar runs into its page as well.
            var list = Named<ListBox>(window, "CategoryList");
            Rect area = Place(window, (ListBoxItem)list.ItemContainerGenerator.ContainerFromItem(list.SelectedItem));
            var drawn = Pixels(window, display);
            string[] across = [.. Enumerable.Range(-6, 13).Select(x => drawn(Math.Round(area.Right * display) + x, (area.Top + area.Height / 2) * display))];
            Expect(across.All(color => color == "c0c0c0"), $"98SE at {display:P0} display scaling: nothing crosses between the open area and its page. The pixels there: {string.Join(" ", across)}");
        }
        Invoke(window, "OnCheckTabClose", Find<Button>(Tab(tabs, 1)).Single(button => button.Name == "CheckTabClose"), new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        window.Width = usual;
        Pump(200);

        static void Again(DependencyObject at)
        {
            if (at is UIElement element) { element.InvalidateMeasure(); element.InvalidateArrange(); }
            for (int index = 0; index < VisualTreeHelper.GetChildrenCount(at); index++) Again(VisualTreeHelper.GetChild(at, index));
        }

        // The title bar's color runs from dark to light, a shade or two over these few pixels.
        static bool Near(string a, string b) => Enumerable.Range(0, 3).All(i => Math.Abs(Convert.ToInt32(a.Substring(i * 2, 2), 16) - Convert.ToInt32(b.Substring(i * 2, 2), 16)) <= 3);
    }

    internal static void Save(FrameworkElement window, string file)
    {
        var picture = new System.Windows.Media.Imaging.RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        picture.Render(window);
        var png = new System.Windows.Media.Imaging.PngBitmapEncoder { Frames = { System.Windows.Media.Imaging.BitmapFrame.Create(picture) } };
        using var stream = System.IO.File.Create(file);
        png.Save(stream);
    }

    /// <summary>The window as it is drawn, one color for each place.</summary>
    private static Func<double, double, string> Pixels(MainWindow window, double display = 1)
    {
        var picture = new System.Windows.Media.Imaging.RenderTargetBitmap((int)(window.ActualWidth * display), (int)(window.ActualHeight * display), 96 * display, 96 * display, PixelFormats.Pbgra32);
        picture.Render(window);
        var pixels = new byte[picture.PixelWidth * picture.PixelHeight * 4];
        picture.CopyPixels(pixels, picture.PixelWidth * 4, 0);
        int across = picture.PixelWidth;
        return (x, y) => { int i = ((int)y * across + (int)x) * 4; return $"{pixels[i + 2]:x2}{pixels[i + 1]:x2}{pixels[i]:x2}"; };
    }

    // In the title bar, clear of the name and the search box, and the open tab reaches the page's top line.
    private static void Stands(MainWindow window, string when)
    {
        var bar = Place(window, Named<FrameworkElement>(window, "CaptionBar"));
        var strip = Named<ListBox>(window, "CheckTabs");
        var tabs = Place(window, strip);
        Rect logo = Place(window, Named<FrameworkElement>(window, "TitleMark")), search = Place(window, Named<FrameworkElement>(window, "TitleSearchHost")), page = Page(window);
        bool mirrored = window.FlowDirection == FlowDirection.RightToLeft;
        // Below 100% the row is lower than the title bar and stands at its foot.
        Expect(tabs.Top >= bar.Top && tabs.Top < bar.Top + bar.Height / 2, $"{when}: the tabs stand in the title bar. They start at {tabs.Top:0.#}, the title bar goes from {bar.Top:0.#} to {bar.Bottom:0.#}.");
        double foot = Place(window, Tab(strip, strip.SelectedIndex)).Bottom;
        Expect(foot >= page.Top && foot <= page.Top + 3, $"{when}: the open tab reaches its page. It ends at {foot:0.#}, the page starts at {page.Top:0.#}.");
        Expect(mirrored ? tabs.Right <= logo.Left && tabs.Left >= search.Right : tabs.Left >= logo.Right && tabs.Right <= search.Left,
            $"{when}: the tabs stand between the name and the search box. The name {logo.Left:0} to {logo.Right:0}, the tabs {tabs.Left:0} to {tabs.Right:0}, the search box {search.Left:0} to {search.Right:0}.");
        Expect(strip.ActualWidth > 40, when + ": there is room for a tab.");
        for (int index = 0; index < strip.Items.Count; index++) Glyph(Tab(strip, index), $"{when}, tab {index + 1}: ");
        // The hint can be read to its end, or the box shows only its magnifier.
        var hint = Named<TextBlock>(window, "TitleSearchHint");
        if (hint.Opacity > 0 && hint.IsVisible)
        {
            var whole = new TextBlock { Text = hint.Text, FontFamily = hint.FontFamily, FontSize = hint.FontSize, FontWeight = hint.FontWeight };
            whole.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Expect(hint.ActualWidth >= whole.DesiredSize.Width - 0.5, $"{when}: the search box shows its whole hint. It has {hint.ActualWidth:0} for {whole.DesiredSize.Width:0}.");
        }
    }

    // The sidebar's glyphs. A tool has the one of the area that it stands in.
    private static readonly Dictionary<string, string> Glyphs = new()
    {
        ["Diagnostics"] = "\uE9D9", ["Windows Update"] = "\uE895", ["Network"] = "\uE968", ["Printing"] = "\uE772", ["BitLocker"] = "\uE72E", ["Privacy"] = "\uED1A",
    };

    private static readonly Dictionary<string, string> Pictures = new()
    {
        ["Diagnostics"] = "diagnose", ["Windows Update"] = "sync", ["Network"] = "network-server", ["Printing"] = "devices-print", ["BitLocker"] = "lock", ["Privacy"] = "eye-off",
    };

    /// <summary>A glyph stands before the tab's name, in the same color. In the open tab both are written on the stroke.</summary>
    private static void Glyph(FrameworkElement tab, string which)
    {
        var parts = Descendants(tab).ToArray();
        var name = parts.OfType<TextBlock>().Single(part => part.Name == "TabTitle");
        var icon = parts.OfType<TextBlock>().Single(part => part.Name == "TabIcon");
        // In every theme but 98SE the Killer icon stands there instead, in its own colors.
        var cut = parts.OfType<KillerFamily.Controls.CutIcon>().Single();
        if (ThemeManager.Current != Theme.SE98)
        {
            Expect(cut.IsVisible && cut.ActualWidth == 20 && cut.ActualHeight == 20, $"{which}{name.Text} has an icon of 20. It is {cut.ActualWidth} by {cut.ActualHeight}.");
            if (Pictures.TryGetValue(name.Text, out var picked)) Same(which + name.Text + "'s icon", picked, cut.Drawn ?? "none"); else Expect(cut.Drawn is not null, $"{which}{name.Text} has a Killer icon.");
            Expect(cut.TranslatePoint(new Point(20, 0), tab).X <= name.TranslatePoint(new Point(0, 0), tab).X - 4 || tab.FlowDirection == FlowDirection.RightToLeft, $"{which}the icon stands before the name.");
            return;
        }
        Expect(cut.Drawn is null, which + "98SE keeps its own glyphs.");
        Expect(icon.IsVisible && icon.Text.Length == 1 && icon.ActualWidth > 8, $"{which}{name.Text} has a glyph.");
        if (Glyphs.TryGetValue(name.Text, out var glyph)) Same(which + name.Text + "'s glyph", ((int)glyph[0]).ToString("X4"), ((int)icon.Text[0]).ToString("X4"));
        Same(which + "the glyph's color", ((SolidColorBrush)name.Foreground).Color.ToString(), ((SolidColorBrush)icon.Foreground).Color.ToString());
        // Privacy's crossed-out eye is drawn, because Windows 10's icon font may not have it.
        var drawn = parts.OfType<KillerFamily.Controls.DrawnIcon>().ToArray();
        Same(which + name.Text + "'s drawn picture", name.Text == "Privacy" ? "1, 14 wide, the glyph is hidden" : "0, 0 wide, the glyph shows",
            $"{drawn.Length}, {drawn.Sum(picture => picture.ActualWidth):0} wide, the glyph {(((UIElement)VisualTreeHelper.GetParent(icon)).Opacity == 0 ? "is hidden" : "shows")}");
        foreach (var picture in drawn) Same(which + "the picture's color", ((SolidColorBrush)name.Foreground).Color.ToString(), ((SolidColorBrush)picture.BorderBrush).Color.ToString());
        double end = icon.TranslatePoint(new Point(icon.ActualWidth, 0), tab).X, start = name.TranslatePoint(new Point(0, 0), tab).X;
        Expect(end <= start + 0.5, $"{which}the glyph stands before the name. It ends at {end:0.#}, the name starts at {start:0.#}.");
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject part)
    {
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(part); index++)
        {
            var child = VisualTreeHelper.GetChild(part, index);
            yield return child;
            foreach (var below in Descendants(child)) yield return below;
        }
    }

    private static Rect Page(MainWindow window) => new[] { "ToolCard", "TerminalPanel" }.Select(name => Named<FrameworkElement>(window, name)).Where(page => page.IsVisible).Select(page => Place(window, page)).First();
    private static FrameworkElement Tab(ListBox tabs, int index) => tabs.ItemContainerGenerator.ContainerFromIndex(index) as FrameworkElement ?? throw new InvalidOperationException("There is no tab " + index + ".");
    private static bool Inside(DependencyObject? part, DependencyObject whole)
    {
        for (; part is Visual; part = VisualTreeHelper.GetParent(part)) if (ReferenceEquals(part, whole)) return true;
        return false;
    }
    private static Rect Place(MainWindow window, FrameworkElement part) => part.TransformToAncestor(window).TransformBounds(new Rect(part.RenderSize));
}
