using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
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
