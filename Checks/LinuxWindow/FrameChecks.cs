using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using KillerBench.Services;
using SkiaSharp;
using static ScanChecks;

/// <summary>98SE's window has the sizing frame of Windows 98 on all four sides, two lines of bevel and two of plain gray, with the title bar and the
/// page inside it. In every other theme they begin at the window's edge. Checks/ClassicFrameChecks.cs asks the same of the Windows window.</summary>
internal static class FrameChecks
{
    internal static Task RunAsync(RealWindow real)
    {
        // As on Windows, a window that opens keeps a tenth of a small screen free. On Wayland that room is where the desktop's own bar is.
        foreach (var (screen, wanted, least, opens) in new[] { (1080.0, 793.0, 500.0, 793.0), (800, 793, 500, 720), (500, 793, 500, 500), (1280, 940, 800, 940), (1000, 940, 800, 900) })
            Same(opens, Math.Round(KillerBench.Shell.MainWindow.OpeningLength(wanted, least, screen), 3), $"a side of {wanted} on a screen of {screen}");
        // Wayland names no screen until the window is on it. After that GNOME can still answer the first size, which brings it back.
        Size opened = Now(), wanted793 = new(940, 793);
        Size? screenNow = null;
        Resize(wanted793);
        var letGo = real.Window.HoldOpeningSize(() => screenNow);
        real.Settle();
        Same(wanted793, Now(), "the size without a screen");
        screenNow = new Size(1280, 800);
        Resize(new(940, 792));
        Same(new Size(940, 720), Now(), "the size on a screen of 1280 x 800");
        Resize(wanted793);
        Same(new Size(940, 720), Now(), "the size after the desktop brought the first one back");
        letGo();
        Resize(wanted793);
        Same(wanted793, Now(), "the size a person gives the window later");
        Resize(opened);

        Size Now() => new(real.Window.Width, real.Window.Height);
        void Resize(Size size) { (real.Window.Width, real.Window.Height) = (size.Width, size.Height); real.Settle(); }

        var before = ThemeManager.Current;
        try
        {
            foreach (var theme in Enum.GetValues<Theme>())
            {
                ThemeManager.Apply(theme);
                real.Settle();
                double inside = theme == Theme.SE98 ? 4 : 1;
                var bar = Place(real, "CaptionBar");
                Same((inside, inside, inside), (bar.Left, bar.Top, real.Window.Bounds.Width - bar.Right), theme + ": how far the title bar stands from the window's edges");
            }
            Line(real);

            // Avalonia cuts a shadow off at the edge of anything that clips, so the page with the results is looked at too. F2 opens and closes it.
            foreach (var (theme, results) in new[] { (Theme.Dark, false), (Theme.Light, false), (Theme.Light, true), (Theme.Dark, true) })
            {
                ThemeManager.Apply(theme);
                if (real.Named<Control>("TerminalPanel").IsVisible != results) real.Press(Avalonia.Input.Key.F2);
                real.Settle();
                Same(results, real.Named<Control>("TerminalPanel").IsVisible, "the page with the results is open");
                using var picture = Picture(real);
                // How light the footer is on average, over the grain, in three lines that end this far above the window's foot.
                double Light(int above) => Enumerable.Range(0, 400 * 3).Average(i => picture.GetPixel(350 + i % 400, picture.Height - above - 1 + i / 400).Green);
                True(Light(22) < Light(4) * 0.92, $"{theme}: the page's shadow falls on the footer{(results ? ", under the results" : "")}. It is {Light(22):0.#} right under the page and {Light(4):0.#} at the window's foot");
                real.Shoot((results ? "results-" : "footer-") + theme);
            }
            real.Press(Avalonia.Input.Key.F2);

            // The open tab in the sidebar and its page are one sheet, so the tab casts the page's shadow too: Home, and an area in the list.
            foreach (var theme in new[] { Theme.Dark, Theme.Light })
            {
                ThemeManager.Apply(theme);
                foreach (string name in new[] { "Home", "Storage" })
                {
                    Control tab = name == "Home" ? real.Named<Button>("SidebarHome") : Row(real.Named<ListBox>("CategoryList"), name);
                    real.Click(tab);
                    real.Settle();
                    using var picture = Picture(real);
                    var foot = tab.TranslatePoint(new Point(0, tab.Bounds.Height), real.Window) ?? throw new Exception(name + " has no place in its window.");
                    // Between the titles and the page, and once more a whole tab further down.
                    double Strip(int down) => Enumerable.Range(0, 35 * 3).Average(i => picture.GetPixel((int)foot.X + 115 + i % 35, (int)foot.Y + down + i / 35).Green);
                    True(Strip(1) < Strip(33) * 0.92, $"{theme}: the open tab {name} casts a shadow under it. It is {Strip(1):0.#} there and {Strip(33):0.#} further down");
                    real.Shoot($"tab-{name}-{theme}");
                    if (theme != Theme.Light) continue;
                    // Light's thin accents are nearly black. A tab that was clicked has the focus, and it keeps its quiet outline all the same.
                    int darkest = Enumerable.Range(0, 100 * 3).Min(i => picture.GetPixel((int)foot.X + 15 + i % 100, (int)foot.Y - 4 + i / 100).Green);
                    True(darkest > 120, $"the side tab {name} has no dark line along its foot after a click. The darkest there is {darkest}");
                }
            }
            var top = real.Named<ListBox>("CheckTabs").ContainerFromIndex(0) ?? throw new Exception("The area has no tab above its page.");
            real.Click(top);
            real.Settle();
            using (var picture = Picture(real))
            {
                var at = top.TranslatePoint(default, real.Window) ?? throw new Exception("The tab has no place in its window.");
                int edge = Enumerable.Range(10, 16).Min(y => picture.GetPixel((int)at.X, (int)at.Y + y).Green);
                True(top.IsFocused && edge > 120, $"the tab above the page keeps its outline after a click. The darkest there is {edge}");
                real.Shoot("tab-clicked");
            }
            // Somebody who comes with the keyboard sees where they are by the family's focus ring.
            foreach (Control tab in new[] { real.Named<Button>("SidebarHome"), top })
            {
                tab.Focus(Avalonia.Input.NavigationMethod.Tab);
                real.Settle();
                var layer = Avalonia.Controls.Primitives.AdornerLayer.GetAdornerLayer(tab);
                True(layer?.Children.Any(ring => ring.IsVisible && Avalonia.Controls.Primitives.AdornerLayer.GetAdornedElement(ring) == tab) == true, "the keyboard's ring is around " + (tab == top ? "the tab above the page" : "the side tab"));
                real.Shoot(tab == top ? "tab-keyboard" : "side-keyboard");
            }
            // The tab and its page stay one sheet on a screen at 125% too, where the page's line could show through between them.
            real.Window.SetRenderScaling(1.25);
            try
            {
                foreach (string name in new[] { "Home", "Storage" })
                {
                    Control tab = name == "Home" ? real.Named<Button>("SidebarHome") : Row(real.Named<ListBox>("CategoryList"), name);
                    real.Click(tab);
                    real.Settle();
                    using var picture = Picture(real);
                    var end = tab.TranslatePoint(new Point(tab.Bounds.Width, tab.Bounds.Height / 2), real.Window) ?? throw new Exception(name + " has no place in its window.");
                    int x = (int)(end.X * 1.25), y = (int)(end.Y * 1.25);
                    double line = Enumerable.Range(-6, 13).Min(over => Enumerable.Range(-6, 13).Average(down => picture.GetPixel(x + over, y + down).Green));
                    real.Shoot($"joint-{name}-125");
                    True(picture.Width > real.Window.Bounds.Width * 1.2 && line > 200, $"no line crosses from the open tab {name} into its page at 125%. The darkest column there is {line:0}");
                }
            }
            finally { real.Window.SetRenderScaling(1); real.Settle(); }
            TitleTabs(real);
            real.Click(real.Named<Button>("SidebarHome"));

            ThemeManager.Apply(Theme.SE98);
            real.Settle();
            Frame(real, "", 1);
            real.Shoot("frame");
            foreach (string overlay in new[] { "AboutOverlay", "ShortcutsOverlay", "WhatsNewOverlay" })
            {
                var card = real.Named<Control>(overlay);
                card.IsVisible = true;
                real.Settle();
                Same(new Rect(real.Window.Bounds.Size), Place(real, overlay), overlay + " covers the frame too");
                card.IsVisible = false;
            }
            var about = real.Named<Control>("AboutOverlay");
            about.IsVisible = true;
            real.Settle();
            Frame(real, " behind the About card", 1 - 0x88 / 255.0);
            real.Shoot("frame-about");
            about.IsVisible = false;
        }
        finally
        {
            ThemeManager.Apply(before);
            real.Settle();
        }
        return Task.CompletedTask;
    }

    /// <summary>A thin line in the theme's own color goes all around the window, on its outermost pixels, in every theme but 98SE, and a maximized
    /// window has none. Checks/WindowLineChecks.cs asks the same of the Windows window.</summary>
    private static void Line(RealWindow real)
    {
        try
        {
            foreach (double scaling in new[] { 1.0, 1.25, 1.5 })
            {
                real.Window.SetRenderScaling(scaling);
                foreach (var theme in Enum.GetValues<Theme>().Where(theme => theme != Theme.SE98))
                {
                    ThemeManager.Apply(theme);
                    real.Settle();
                    using var picture = Picture(real);
                    real.Shoot($"line-{theme}-{scaling * 100:0}");
                    Same(0, Wrong(picture, theme), $"{theme} at {scaling:P0}: pixels of the window's line that don't have its color");
                }
            }
            real.Window.SetRenderScaling(1);
            real.Window.WindowState = WindowState.Maximized;
            real.Settle();
            using var full = Picture(real);
            True(Wrong(full, ThemeManager.Current) > full.Width, "a maximized window has no line");
        }
        finally { real.Window.SetRenderScaling(1); real.Window.WindowState = WindowState.Normal; real.Settle(); }

        int Wrong(SKBitmap picture, Theme theme)
        {
            var wanted = (real.Window.FindResource("AppBorderBrush") as Avalonia.Media.ISolidColorBrush)?.Color ?? throw new Exception($"{theme} has no color for the window's line.");
            int right = picture.Width - 1, bottom = picture.Height - 1;
            // The soft shadow of the page and its tab ends on the line and takes a trace of its lightness.
            bool Is(int x, int y) { var at = picture.GetPixel(x, y); return Math.Abs(at.Red - wanted.R) <= 12 && Math.Abs(at.Green - wanted.G) <= 12 && Math.Abs(at.Blue - wanted.B) <= 12; }
            return Enumerable.Range(0, picture.Width).Sum(x => (Is(x, 0) ? 0 : 1) + (Is(x, bottom) ? 0 : 1)) + Enumerable.Range(0, picture.Height).Sum(y => (Is(0, y) ? 0 : 1) + (Is(right, y) ? 0 : 1));
        }
    }

    /// <summary>The tabs stand in the title bar beside the name, the open one runs into its page without a line between them, and the search box
    /// makes room for many. Checks/TitleTabsChecks.cs asks the same of the Windows window.</summary>
    private static void TitleTabs(RealWindow real)
    {
        // An area that both systems have has the same picture on both. These are the Windows window's (Shell/CategoryNavigation.cs).
        var pictures = real.Named<ListBox>("CategoryList").Items.OfType<KillerBench.Shell.ToolCategory>().ToDictionary(area => area.Id, area => ((int)area.Icon[0]).ToString("X4"));
        foreach (var (area, glyph) in new[] { ("Updates", "E895"), ("Repair", "E90F"), ("Storage", "EDA2"), ("Network", "E968"), ("Devices", "E772"), ("Diagnostics", "E9D9") })
            Same(glyph, pictures[area], $"the picture of the area {area}");
        var tabs = real.Named<ListBox>("CheckTabs");
        var open = typeof(KillerBench.Shell.MainWindow).GetMethod("OpenCheck", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic) ?? throw new Exception("The window opens no checks.");
        var tools = real.Named<ListBox>("CategoryList").Items.OfType<KillerBench.Shell.ToolCategory>().SelectMany(area => area.Tools).Take(8).ToArray();
        double full = Place(real, "TitleSearchHost").Width;
        foreach (int count in new[] { 1, 4, 9 })
        {
            foreach (var tool in tools.Take(count - 1)) { open.Invoke(real.Window, [tool]); real.Settle(); }
            Same(count, tabs.ItemCount, "the open tabs");
            foreach (var (theme, scaling) in new[] { (Theme.Dark, 1.0), (Theme.Light, 1.0), (Theme.Light, 1.25), (Theme.Light, 1.5), (Theme.SE98, 1.0), (Theme.SE98, 1.25), (Theme.SE98, 1.5), (Theme.SE98, 1.75), (Theme.SE98, 2.0) })
            {
                ThemeManager.Apply(theme);
                real.Window.SetRenderScaling(scaling);
                real.Settle();
                string when = $"{theme} at {scaling:P0} with {count} tabs";
                Rect bar = Place(real, "CaptionBar"), row = Place(real, "CheckTabs"), name = Place(real, "TitleMark"), search = Place(real, "TitleSearchHost"), page = Place(real, "ToolCard");
                var standing = tabs.ContainerFromIndex(tabs.SelectedIndex) ?? throw new Exception(when + ": the open tab isn't there.");
                double ends = standing.TranslatePoint(new Point(0, standing.Bounds.Height), real.Window)!.Value.Y;
                True(row.Top >= bar.Top && row.Top < bar.Center.Y && ends >= page.Top && ends < page.Top + 3, $"{when}: the tabs go from the title bar to the page. They stand at {row} and end at {ends:0.#}, the bar at {bar}, the page at {page}");
                True(row.Left >= name.Right && row.Right <= search.Left, $"{when}: the tabs stand between the name and the search box. They stand at {row}, the name at {name}, the search box at {search}");
                real.Shoot($"title-{count}-{theme}-{scaling * 100:0}");
                foreach (var each in tabs.GetVisualDescendants().OfType<ListBoxItem>())
                {
                    var icon = each.GetVisualDescendants().OfType<TextBlock>().Single(part => part.Name == "TabIcon");
                    var title = each.GetVisualDescendants().OfType<TextBlock>().Single(part => part.Name == "TabTitle");
                    var cut = each.GetVisualDescendants().OfType<KillerFamily.Controls.CutIcon>().Single();
                    True(cut.Drawn is null == (theme == Theme.SE98), $"{when}: {title.Text} has a Killer icon in every theme but 98SE. It shows {cut.Drawn ?? "a glyph"}");
                    True(icon.IsEffectivelyVisible && icon.Text?.Length == 1 && (cut.Drawn is null ? icon.Bounds.Width > 8 : cut.Bounds.Width == 20), $"{when}: {title.Text} has a glyph");
                    // In the open tab both are written on the stroke.
                    Same(title.Foreground?.ToString(), icon.Foreground?.ToString(), $"{when}: the color of {title.Text}'s glyph");
                }
                // The hint can be read to its end, or the box shows only its magnifier.
                var hint = real.Named<TextBlock>("TitleSearchHint");
                var whole = new TextBlock { Text = hint.Text, FontFamily = hint.FontFamily, FontSize = hint.FontSize, FontWeight = hint.FontWeight };
                whole.Measure(Size.Infinity);
                if (hint.Opacity > 0 && hint.IsEffectivelyVisible) True(hint.Bounds.Width >= whole.DesiredSize.Width - 0.5, $"{when}: the search box shows its whole hint. It has {hint.Bounds.Width:0} for {whole.DesiredSize.Width:0}");
                // Straight down from the open tab's foot, below its stroke, into its page nothing crosses, least of all the page's own line.
                var tab = tabs.ContainerFromIndex(tabs.SelectedIndex) ?? throw new Exception("The open tab isn't there.");
                var foot = tab.TranslatePoint(new Point(6, tab.Bounds.Height), real.Window) ?? throw new Exception("The open tab has no place.");
                using var picture = Picture(real);
                double[] rows = [.. Enumerable.Range(-2, 8).Select(down => Enumerable.Range(0, 5).Average(x => picture.GetPixel((int)(foot.X * scaling) + x, (int)(page.Top * scaling) + down).Green))];
                // The grain alone makes a difference of up to 18, a line one of 40 or more.
                True(rows.Max() - rows.Min() < 22,$"{when}: the open tab and its page are one sheet. The rows there: {string.Join(" ", rows.Select(row => row.ToString("0")))}");
                if (theme == Theme.SE98)
                {
                    // The right top corner is cut like the left one, and its black line is as wide as the gray one beside it, both in whole pixels.
                    int line = (int)Math.Max(1, Math.Round(scaling)), right = (int)Math.Round((foot.X - 6 + tab.Bounds.Width) * scaling) + 2 * line, top = (int)Math.Round((foot.Y - tab.Bounds.Height) * scaling);
                    string At(int x, int y) { var color = picture.GetPixel(x, y); return $"{color.Red:x2}{color.Green:x2}{color.Blue:x2}"; }
                    Same(string.Join(" ", Enumerable.Repeat("808080", line).Concat(Enumerable.Repeat("000000", line))), string.Join(" ", Enumerable.Range(right - 2 * line, 2 * line).Select(x => At(x, top + 6 * line))), $"{when}: the open tab's right edge");
                    Same("000000", At(right - 2 * line, top + line), $"{when}: the corner's black step");
                    True(new[] { At(right - 2 * line, top), At(right - line, top), At(right - line, top + line) }.All(cut => cut is not ("000000" or "808080" or "ffffff" or "dfdfdf")), $"{when}: the title bar shows in the corner's cut");
                }
                if (scaling == 1 && theme == Theme.SE98)
                {
                    Classic(real, tabs, picture, when);
                    // The film grain is on white only, so the gray open tab and its gray page stay clean.
                    bool before = FilmGrain.Enabled;
                    foreach (bool grain in new[] { false, true })
                    {
                        FilmGrain.Set(grain);
                        real.Settle();
                        using var shown = Picture(real);
                        int Colors(double left, double top) => Enumerable.Range(0, 6 * 14).Select(i => shown.GetPixel((int)left + i % 6, (int)top + i / 6)).Distinct().Count();
                        int onTab = Colors(foot.X - 3, foot.Y - tab.Bounds.Height + 6), onPage = Colors(page.Left + 4, page.Top + 6);
                        True(onTab == 1 && onPage == 1,$"{when} and film grain {(grain ? "on" : "off")}: the open tab has {onTab} shades and its page {onPage}");
                    }
                    FilmGrain.Set(before);
                    real.Settle();
                }
                if (scaling != 1 || theme != Theme.Light) continue;
                // It casts a soft shadow to both sides, which fades upward, so it is measured right above the foot's curves and compared with the bar
                // a little further out. A neighbor's name could stand there on the left.
                double Beside(double x) => Enumerable.Range(0, 3 * 8).Average(i => picture.GetPixel((int)x + i % 3, (int)foot.Y - 18 + i / 3).Green);
                double end = foot.X - 6 + tab.Bounds.Width;
                True(Beside(end) < Beside(end + 14) * 0.96, $"{when}: the open tab casts a shadow to its right. It is {Beside(end):0} there and {Beside(end + 14):0} further out");
                // Its light edge begins 8 before the foot.
                if (count == 1) True(Beside(foot.X - 12) < Beside(foot.X - 26) * 0.96, $"{when}: the open tab casts a shadow to its left. It is {Beside(foot.X - 12):0} there and {Beside(foot.X - 26):0} further out");
            }
            real.Window.SetRenderScaling(1);
            ThemeManager.Apply(Theme.Light);
            real.Settle();
        }
        True(Place(real, "TitleSearchHost").Width is >= 30 and < 60, "the search box folds to its icon beside many tabs");
        real.Named<TextBox>("TitleSearchBox").Focus();
        real.Settle();
        Same(full, Place(real, "TitleSearchHost").Width, "the search box while somebody uses it");
        tabs.Focus();
        // The empty part of the bar belongs to the window, which it moves.
        for (int last = tabs.ItemCount - 1; last > 0; last--)
        {
            var tab = tabs.ContainerFromIndex(last) ?? throw new Exception($"Tab {last} isn't there.");
            tab.BringIntoView();
            real.Settle();
            real.Click(tab.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "CheckTabClose"));
        }
        Same(1, tabs.ItemCount, "the tabs that are left once the others were closed");
        // The whole bar grows with the app, as on Windows (TitleTabsChecks.Grows).
        var resize = typeof(KillerBench.Shell.MainWindow).GetMethod("SetAppScale", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic) ?? throw new Exception("The window has no app size.");
        foreach (var (theme, zoom, tall) in new[] { (Theme.SE98, 1.25, 34), (Theme.SE98, 1.5, 41), (Theme.SE98, 2.0, 54), (Theme.SE98, 2.5, 68), (Theme.Dark, 1.25, 42), (Theme.Dark, 1.5, 51), (Theme.Dark, 2.0, 68), (Theme.Dark, 2.5, 85), (Theme.SE98, 1.0, 27), (Theme.Dark, 1.0, 34) })
        {
            ThemeManager.Apply(theme);
            resize.Invoke(real.Window, [zoom]);
            real.Settle();
            string when = $"{theme} at an app size of {zoom:P0}";
            // On the screen. Place gives an element's own size, before anything scales it.
            Rect Drawn(string part) { var each = real.Named<Control>(part); return new Rect(each.TranslatePoint(default, real.Window)!.Value, each.TranslatePoint(new Point(each.Bounds.Width, each.Bounds.Height), real.Window)!.Value); }
            Rect bar = Place(real, "CaptionBar"), icon = Drawn("TitlebarIcon"), box = Drawn("TitleSearchBox"), page = Drawn("ToolCard");
            var shut = real.Named<Panel>("CaptionButtons").Children.OfType<Button>().Last();
            Point from = shut.TranslatePoint(default, real.Window)!.Value, to = shut.TranslatePoint(new Point(shut.Bounds.Width, shut.Bounds.Height), real.Window)!.Value;
            real.Shoot($"grows-{theme}-{zoom * 100:0}");
            Same(tall, (int)Math.Round(bar.Height), $"{when}: the title bar's height");
            double edge = theme == Theme.SE98 ? Math.Floor(2 * zoom + 0.5) : 0;
            True(Math.Abs(from.Y - bar.Top - edge) < 0.6 && Math.Abs(bar.Bottom - to.Y - edge) < 0.6 && Math.Abs(bar.Right - to.X - edge) < 1.1, $"{when}: Close fills the bar. It goes from {from} to {to}, the bar is {bar}");
            True(Math.Abs(icon.Height - real.Named<Control>("TitlebarIcon").Bounds.Height * zoom) < 0.6, $"{when}: the icon is {icon.Height:0.#} high");
            True(box.Top > bar.Top && box.Bottom < bar.Bottom && page.Top >= bar.Bottom - 0.6, $"{when}: the search box is in the bar and the page under it. The box is {box}, the bar {bar}, the page {page}");
        }
        // In a low window the areas scroll. The bar stays off the page, and the open area still runs into it.
        double high = real.Window.Height;
        double least = real.Window.MinHeight;
        resize.Invoke(real.Window, [1.3]);
        // On a screen as low as this. On a higher one the smallest window grows with the app.
        real.Window.Height = real.Window.MinHeight = least;
        foreach (var theme in new[] { Theme.SE98, Theme.Dark })
        {
            ThemeManager.Apply(theme);
            real.Settle();
            real.Shoot($"low-{theme}");
            var areas = real.Named<ListBox>("CategoryList");
            var bar = areas.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ScrollBar>().FirstOrDefault(part => part.IsEffectivelyVisible && part.Orientation == Avalonia.Layout.Orientation.Vertical) ?? throw new Exception($"{theme}: the areas have no scrollbar in a low window.");
            var current = areas.ContainerFromIndex(areas.SelectedIndex) ?? throw new Exception("The open area isn't there.");
            double page = Place(real, "ToolCard").Left, end = bar.TranslatePoint(new Point(bar.Bounds.Width, 0), real.Window)!.Value.X, tab = current.TranslatePoint(new Point(current.Bounds.Width, 0), real.Window)!.Value.X;
            True(end <= page && tab >= page, $"{theme}: the areas' scrollbar ends at {end:0.#}, the open area at {tab:0.#}, and the page starts at {page:0.#}");
        }
        real.Window.Height = high;
        resize.Invoke(real.Window, [1.0]);
        ThemeManager.Apply(Theme.Light);
        real.Settle();
        Rect left = Place(real, "CheckTabs");
        var hit = real.Window.InputHitTest(new Point((Place(real, "TitleMark").Right + left.Left) / 2, 14)) as Visual;
        True(hit is not null && hit != tabs && !tabs.IsVisualAncestorOf(hit), "the empty part of the title bar isn't the tabs'");
        // The tabs keep no room free to move the window by, so the app's icon and its name do that.
        int presses = 0;
        var caption = real.Named<Control>("CaptionBar");
        EventHandler<PointerPressedEventArgs> press = (_, _) => presses++;
        caption.PointerPressed += press;
        foreach (var theme in new[] { Theme.SE98, Theme.Dark, Theme.Light })
        {
            ThemeManager.Apply(theme);
            real.Settle();
            Rect mark = Place(real, "TitleMark");
            foreach (double x in new[] { mark.Left + 12, mark.Left + mark.Width * 0.6, mark.Right - 10 })
            {
                presses = 0;
                real.Window.MouseDown(new Point(x, mark.Center.Y), MouseButton.Left);
                real.Window.MouseUp(new Point(x, mark.Center.Y), MouseButton.Left);
                Same(1, presses, $"{theme}: presses on the app's icon or name at {x:0} that move the window");
                Thread.Sleep(600);   // or the next press is a double click, which fills the screen
            }
        }
        caption.PointerPressed -= press;
        real.Settle();

        // The tab in the title bar and the page are scaled apart from each other, and the page's shadow still runs around the tab.
        var size = typeof(KillerBench.Shell.MainWindow).GetMethod("SetAppScale", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic) ?? throw new Exception("The window has no app size.");
        foreach (double app in new[] { 1.25, 1.0 })
        {
            size.Invoke(real.Window, [app]);
            real.Settle();
            using var with = Picture(real);
            real.Window.Resources["PaneShadowOpacity"] = 0.0;
            real.Settle();
            using var without = Picture(real);
            real.Window.Resources.Remove("PaneShadowOpacity");
            real.Settle();
            var tab = tabs.ContainerFromIndex(0) ?? throw new Exception("The open tab isn't there.");
            real.Shoot($"app-{app * 100:0}");
            Point from = tab.TranslatePoint(default, real.Window)!.Value, to = tab.TranslatePoint(new Point(tab.Bounds.Width, tab.Bounds.Height), real.Window)!.Value;
            double Dark(double x) => Enumerable.Range(0, 5).Average(down => without.GetPixel((int)Math.Floor(x), (int)((from.Y + to.Y) / 2) + down).Green - with.GetPixel((int)Math.Floor(x), (int)((from.Y + to.Y) / 2) + down).Green);
            // A cut tab leans past its box by a few pixels, so the shadow is measured from the edge that is drawn.
            double Beside(double inside, int way)
            {
                int edge = 0;
                while (edge < 14 && Dark(inside + way * edge) < 1) edge++;
                return Dark(inside + way * (edge + 2));
            }
            double before = Beside(from.X + 3, -1), after = Beside(to.X - 4, 1), on = Math.Max(Dark(from.X + 3), Dark(to.X - 4));
            True(Math.Abs(to.X - from.X - tab.Bounds.Width * app) < 1, $"at an app size of {app:P0} the tab is that much larger. It is {to.X - from.X:0.#} wide for {tab.Bounds.Width:0.#}");
            True(before >= 15 && Math.Abs(before - after) <= 5 && on < 1, $"at an app size of {app:P0} the shadow is right beside the tab and not on it. It is {before:0.#} on the left, {after:0.#} on the right and {on:0.#} on the tab");
        }
    }

    // Windows 98's numbers, the same as in Checks/TitleTabsChecks.cs. The open tab wears the page's grain, so only its edges are compared.
    private static void Classic(RealWindow real, ListBox tabs, SKBitmap picture, string when)
    {
        string At(double x, double y) { var color = picture.GetPixel((int)x, (int)y); return $"{color.Red:x2}{color.Green:x2}{color.Blue:x2}"; }
        Rect buttons = Place(real, "CaptionButtons"), box = Place(real, "TitleSearchBox"), row = Place(real, "CheckTabs");
        Same($"{buttons.Top:0.#} {buttons.Height:0.#}", $"{box.Top:0.#} {box.Height:0.#}", $"{when}: the search box beside the title bar's buttons");
        for (int index = 0; index < tabs.ItemCount; index++)
        {
            if (tabs.ContainerFromIndex(index) is not { } tab || tab.TranslatePoint(new Point(0, 0), real.Window) is not { } place) continue;
            if (place.X < row.Left || place.X + tab.Bounds.Width > row.Right) continue;   // scrolled out of the row
            bool isOpen = index == tabs.SelectedIndex;
            string which = $"{when}, tab {index + 1}: ";
            double left = Math.Round(place.X) - (isOpen ? 2 : 0), right = Math.Round(place.X + tab.Bounds.Width) + (isOpen ? 2 : 0), top = Math.Round(place.Y) + (isOpen ? 0 : 2), middle = Math.Round(place.Y) + 12;
            Same("ffffff dfdfdf", $"{At(left + 6, top)} {At(left + 6, top + 1)}", which + "its top");
            if (index != tabs.SelectedIndex + 1) Same("ffffff dfdfdf", $"{At(left, middle)} {At(left + 1, middle)}", which + "its left edge");
            if (index != tabs.SelectedIndex - 1) Same("808080 000000", $"{At(right - 2, middle)} {At(right - 1, middle)}", which + "its right edge");
            Same(isOpen ? "c0c0c0" : "9f9f9f", At(left + 6, top + 2), which + "its face");
        }
    }

    private static SKBitmap Picture(RealWindow real)
    {
        using var stream = new MemoryStream();
        (real.Window.CaptureRenderedFrame() ?? throw new Exception("The window wasn't drawn.")).Save(stream, PngBitmapEncoderOptions.Default);
        stream.Position = 0;
        return SKBitmap.Decode(stream);
    }

    private static void Frame(RealWindow real, string where, double light)
    {
        using var picture = Picture(real);
        int right = picture.Width - 1, bottom = picture.Height - 1, x = picture.Width / 2, y = picture.Height / 2;
        // Windows 98's colors, from the outside in.
        int[] lit = [0xDF, 0xFF, 0xC0, 0xC0], dark = [0x00, 0x80, 0xC0, 0xC0];
        foreach (var (side, colors, at) in new (string, int[], Func<int, SKColor>)[]
        {
            ("left", lit, i => picture.GetPixel(i, y)), ("top", lit, i => picture.GetPixel(x, i)),
            ("right", dark, i => picture.GetPixel(right - i, y)), ("bottom", dark, i => picture.GetPixel(x, bottom - i))
        })
            for (int i = 0; i < 4; i++)
            {
                var shown = at(i);
                int want = (int)Math.Round(colors[i] * light);
                // The two systems round a half-dimmed gray one step apart.
                True(new[] { shown.Red, shown.Green, shown.Blue }.All(part => Math.Abs(part - want) <= 1), $"line {i + 1} of the frame on the {side}{where} is gray {want}, and is {shown}");
            }
    }

    private static Rect Place(RealWindow real, string name)
    {
        var part = real.Named<Control>(name);
        return new Rect(part.TranslatePoint(default, real.Window) ?? throw new Exception(name + " has no place in its window."), part.Bounds.Size);
    }
}
