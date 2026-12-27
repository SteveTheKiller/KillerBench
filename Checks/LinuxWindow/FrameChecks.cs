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
                    // Beside the curves too, no piece of that line stands between the curve and the page. Home has no curve above.
                    double height = tab.Bounds.Height / 2;
                    foreach (int row in name == "Home" ? new[] { (int)((end.Y + height) * 1.25) + 1 } : [(int)((end.Y - height) * 1.25) - 3, (int)((end.Y + height) * 1.25) + 1])
                    {
                        double stub = Enumerable.Range(-2, 8).Min(over => Enumerable.Range(0, 3).Average(down => picture.GetPixel(x + over, row + down).Green));
                        True(stub > 195, $"the curve of the open tab {name} runs into its page at 125%, without a piece of the page's line beside it. The darkest column in row {row} is {stub:0}");
                    }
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

    /// <summary>The tabs stand in the title bar beside the name, the open one runs into its page without a line between them, and the search box
    /// makes room for many. Checks/TitleTabsChecks.cs asks the same of the Windows window.</summary>
    private static void TitleTabs(RealWindow real)
    {
        var tabs = real.Named<ListBox>("CheckTabs");
        var open = typeof(KillerBench.Shell.MainWindow).GetMethod("OpenCheck", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic) ?? throw new Exception("The window opens no checks.");
        var tools = real.Named<ListBox>("CategoryList").Items.OfType<KillerBench.Shell.ToolCategory>().SelectMany(area => area.Tools).Take(8).ToArray();
        double full = Place(real, "TitleSearchHost").Width;
        foreach (int count in new[] { 1, 4, 9 })
        {
            foreach (var tool in tools.Take(count - 1)) { open.Invoke(real.Window, [tool]); real.Settle(); }
            Same(count, tabs.ItemCount, "the open tabs");
            foreach (var (theme, scaling) in new[] { (Theme.Dark, 1.0), (Theme.Light, 1.0), (Theme.Light, 1.25), (Theme.SE98, 1.0), (Theme.SE98, 1.25) })
            {
                ThemeManager.Apply(theme);
                real.Window.SetRenderScaling(scaling);
                real.Settle();
                string when = $"{theme} at {scaling:P0} with {count} tabs";
                Rect bar = Place(real, "CaptionBar"), row = Place(real, "CheckTabs"), name = Place(real, "LogoBar"), search = Place(real, "TitleSearchHost"), page = Place(real, "ToolCard");
                True(row.Top >= bar.Top && row.Top < bar.Center.Y && row.Bottom >= page.Top && row.Bottom < page.Top + 3, $"{when}: the tabs go from the title bar to the page. They stand at {row}, the bar at {bar}, the page at {page}");
                True(row.Left >= name.Right && row.Right <= search.Left, $"{when}: the tabs stand between the name and the search box. They stand at {row}, the name at {name}, the search box at {search}");
                real.Shoot($"title-{count}-{theme}-{scaling * 100:0}");
                // Straight down from the open tab into its page nothing crosses, least of all the page's own line.
                var tab = tabs.ContainerFromIndex(tabs.SelectedIndex) ?? throw new Exception("The open tab isn't there.");
                var foot = tab.TranslatePoint(new Point(6, tab.Bounds.Height), real.Window) ?? throw new Exception("The open tab has no place.");
                using var picture = Picture(real);
                double[] rows = [.. Enumerable.Range(-5, 11).Select(down => Enumerable.Range(0, 5).Average(x => picture.GetPixel((int)(foot.X * scaling) + x, (int)(page.Top * scaling) + down).Green))];
                True(rows.Max() - rows.Min() < 14, $"{when}: the open tab and its page are one sheet. The rows there: {string.Join(" ", rows.Select(row => row.ToString("0")))}");
                if (scaling == 1 && theme == Theme.SE98)
                {
                    // Windows 98's tabs are plain gray and one piece with the raised edge over the page, with a little of the title bar above.
                    for (int index = 0; index < count; index++)
                    {
                        if (tabs.ContainerFromIndex(index) is not { } one || one.TranslatePoint(new Point(6, 0), real.Window) is not { } at || at.X < row.Left + 12 || at.X > row.Right - 24) continue;
                        SKColor[] column = [.. Enumerable.Range((int)bar.Top, (int)(page.Top - bar.Top) + 1).Select(y => picture.GetPixel((int)at.X, y))];
                        bool isOpen = one == tab;
                        int light = isOpen ? 1 : 2;
                        string shown = $"{when}, tab {index + 1}: " + string.Join(" ", column.Select(color => color.ToString()));
                        True(Math.Abs(column[0].Green - column[0].Red) > 20, "a little of the title bar shows above. " + shown);
                        // The film grain is on in this window, so a color is the plain one give or take that.
                        static bool Like(SKColor color, int gray) => Math.Abs(color.Green - gray) <= 20 && Math.Abs(color.Green - color.Red) <= 8;
                        True(Like(column[light], 255), "its top has a light edge. " + shown);
                        True(column[(light + 1)..^1].All(color => Like(color, isOpen ? 255 : 0xC0)), "it is one plain color down to the page. " + shown);
                        True(Like(column[^1], isOpen ? 255 : 0x80), "only the open one runs into the page. " + shown);
                    }
                }
                if (scaling != 1 || theme != Theme.Light) continue;
                // It casts a soft shadow to both sides, compared with the bar a little further out. A neighbor's name could stand there on the left.
                double Beside(double x) => Enumerable.Range(0, 3 * 11).Average(i => picture.GetPixel((int)x + i % 3, (int)(foot.Y - tab.Bounds.Height) + 10 + i / 3).Green);
                double end = foot.X - 6 + tab.Bounds.Width;
                True(Beside(end) < Beside(end + 14) * 0.75, $"{when}: the open tab casts a plain shadow to its right. It is {Beside(end):0} there and {Beside(end + 14):0} further out");
                if (count == 1) True(Beside(foot.X - 9) < Beside(foot.X - 23) * 0.75, $"{when}: the open tab casts a plain shadow to its left. It is {Beside(foot.X - 9):0} there and {Beside(foot.X - 23):0} further out");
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
        Rect left = Place(real, "CheckTabs"), box = Place(real, "TitleSearchHost");
        var hit = real.Window.InputHitTest(new Point((left.Right + box.Left) / 2, 14)) as Visual;
        True(hit is not null && hit != tabs && !tabs.IsVisualAncestorOf(hit), "the empty part of the title bar isn't the tabs'");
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
