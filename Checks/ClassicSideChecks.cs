using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KillerBench.Engine.Workflows;
using KillerBench.Services;
using KillerBench.Shell;
using static BenchWindow;

/// <summary>98SE: the app's name stands in the middle of the title bar, and the first side tab belongs to the page's left edge over its whole
/// height, wherever the page's own tabs are. Open, it runs into the page without a line. Closed, the page's edge goes on beside it. In the other
/// themes Home stays at the top of its column. With CLASSIC_SIDE_OUT set, a picture of each state goes there.</summary>
internal static class ClassicSideChecks
{
    internal static int Run()
    {
        using var desk = new FakeDesk { Elevated = true };
        return BenchWindow.Run(desk, window =>
        {
            window.Width = 1600;
            window.Height = 1000;
            var navigation = Named<ListBox>(window, "WorkspaceNavigation");
            navigation.SelectedIndex = 1;
            foreach (var kind in new[] { WorkflowKind.WindowsUpdate, WorkflowKind.Network }) { Invoke(window, "OpenCheck", kind); Pump(150); }
            var setting = ThemeManager.GetSetting;
            try
            {
                ThemeManager.Apply(Theme.SE98);
                foreach (double size in new[] { 1, 1.25, 1.5, 1.75, 2 })
                    foreach (double display in new[] { 1, 1.25, 1.5, 1.75, 2 })
                    {
                        if (size != 1 && display != 1) continue;
                        VisualTreeHelper.SetRootDpi(window, new DpiScale(display, display));
                        // The kit's icons ask for another layout after every one when the size changes in 98SE, and then the tabs don't hear where
                        // their page is. In a theme that draws them they take the new size.
                        ThemeManager.Apply(Theme.Dark);
                        Invoke(window, "SetAppScale", size);
                        Pump(200);
                        ThemeManager.Apply(Theme.SE98);
                        foreach (bool title in new[] { true, false })
                        {
                            ThemeManager.GetSetting = key => key == "TabsInTitleBar" ? title ? "1" : "0" : setting(key);
                            double? stood = null;
                            foreach (bool open in new[] { true, false })
                            {
                                navigation.SelectedIndex = open ? 0 : 1;
                                Invoke(window, "FitTitleTabs");
                                Pump(350);
                                string when = $"app size {size:P0}, display {display:P0}, tabs {(title ? "in the title bar" : "in their own row")}, Home {(open ? "open" : "closed")}";
                                var picture = Draw(window, display);
                                Title(window, picture, display, when);
                                double top = Home(window, picture, size, display, open, when);
                                // Home has no tabs over its page, so in the other arrangement its page starts higher than an area's, and the side tabs with it.
                                if (title && stood is { } before) Expect(Math.Abs(top - before) < 0.6, $"{when}: Home stays where it was. It stood at {before:0.##} and stands at {top:0.##}.");
                                stood = top;
                                Edge(window, picture, size * display, display, open, !title && !open, when);
                                if (Environment.GetEnvironmentVariable("CLASSIC_SIDE_OUT") is { Length: > 0 } folder)
                                {
                                    var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } };
                                    using var stream = File.Create(Path.Combine(folder, $"side-{size * 100:0}-{display * 100:0}-{(title ? "title" : "row")}-{(open ? "open" : "closed")}.png"));
                                    png.Save(stream);
                                }
                            }
                        }
                    }
                VisualTreeHelper.SetRootDpi(window, new DpiScale(1, 1));
                Invoke(window, "SetAppScale", 1.0);
                foreach (var theme in new[] { Theme.Dark, Theme.Light })
                    foreach (bool title in new[] { true, false })
                    {
                        ThemeManager.GetSetting = key => key == "TabsInTitleBar" ? title ? "1" : "0" : setting(key);
                        ThemeManager.Apply(theme);
                        Invoke(window, "FitTitleTabs");
                        Pump(300);
                        Same($"{theme}, tabs {(title ? "in the title bar" : "in their own row")}: how far Home stands under the top of its column", "0",
                            Named<Button>(window, "SidebarHome").TranslatePoint(new Point(), Named<FrameworkElement>(window, "LeftPanel")).Y.ToString("0.##"));
                    }
            }
            finally
            {
                VisualTreeHelper.SetRootDpi(window, new DpiScale(1, 1));
                ThemeManager.GetSetting = setting;
                ThemeManager.Apply(Theme.Dark);
            }
        }, "98SE's name stands in the middle of the title bar, and Home belongs to its page's left edge over its whole height.");
    }

    // The K is as high as a capital, and nothing else in its columns is as light as it is.
    private static void Title(MainWindow window, BitmapSource picture, double display, string when)
    {
        var name = Find<TextBlock>(Named<StackPanel>(window, "LogoBar")).Single(one => one.Text == "KillerBench");
        Rect bar = Place(window, Named<FrameworkElement>(window, "CaptionBar"), display), word = Place(window, name, display);
        int left = (int)word.Left, wide = (int)(word.Height * 0.6), first = int.MaxValue, last = -1;
        for (int y = (int)bar.Top; y < (int)bar.Bottom; y++)
            for (int x = left; x < left + wide; x++)
                if (Pixel(picture, x, y) is { R: > 200, G: > 200, B: > 200 }) { first = Math.Min(first, y); last = y; }
        Expect(last > first, when + ": the app's name can be seen.");
        double middle = (first + last + 1) / 2.0, center = (bar.Top + bar.Bottom) / 2;
        Expect(Math.Abs(middle - center) <= 1, $"{when}: the capitals stand in the middle of the title bar. Their middle is at {middle:0.#}, the bar's at {center:0.#}.");
    }

    private static double Home(MainWindow window, BitmapSource picture, double size, double display, bool open, string when)
    {
        var page = Place(window, Named<FrameworkElement>(window, open ? "OverviewPage" : "ToolCard"), display);
        var home = Place(window, Named<Button>(window, "SidebarHome"), display);
        double unit = size * display, under = home.Top - page.Top;
        Expect(Math.Abs(under - 4 * unit) <= 1.01, $"{when}: Home starts just below its page's top corner. It starts {under / unit:0.##} below it.");
        // Across the page's edge, from inside the tab to inside the page.
        int from = (int)(page.Left - 3 * unit), to = (int)(page.Left + 5 * unit), top = (int)(home.Top + 3 * unit), foot = (int)(home.Bottom - 4 * unit);
        if (open)
        {
            var seen = new HashSet<Color>();
            for (int y = top; y < foot; y++) for (int x = from; x < to; x++) seen.Add(Pixel(picture, x, y));
            Expect(seen.Count == 1, $"{when}: the open tab runs into its page without a line. {seen.Count} colors are there: {string.Join(" ", seen.Take(5))}.");
        }
        else
        {
            // The edge is lighter than the page's face, and it is there beside every row of the tab and a little over and under it.
            int missing = 0;
            for (int y = (int)(home.Top - unit); y < (int)(home.Bottom + unit); y++)
                if (!Enumerable.Range((int)page.Left - 1, (int)Math.Ceiling(2 * unit) + 2).Any(x => Pixel(picture, x, y) is { G: > 240 })) missing++;
            Expect(missing == 0, $"{when}: the page's light edge goes on beside the closed tab. {missing} rows have none.");
        }
        return home.Top;
    }

    // The page's edge is a white line and a light gray one, each in whole pixels, and there is none under the open tab. Half a pixel would mix them.
    private static void Edge(MainWindow window, BitmapSource picture, double unit, double display, bool home, bool row, string when)
    {
        var page = Place(window, Named<FrameworkElement>(window, home ? "OverviewPage" : "ToolCard"), display);
        int reach = (int)Math.Ceiling(3 * unit) + 1;
        // Without a row of tabs the title bar ends where the page begins.
        int thick = (int)Math.Max(1, Math.Round(unit)), over = (int)Math.Round(Math.Round(page.Top, 3)) - (row ? 1 : 0);
        int[] Down(double x) => [.. Enumerable.Range(over, reach).Select(y => (int)Pixel(picture, (int)x, y).G)];
        int[] Across(double y) => [.. Enumerable.Range((int)page.Left - 1, reach).Select(x => (int)Pixel(picture, x, (int)y).G)];
        void Lines(string where, int[] seen)
        {
            int[] lines = [.. seen.Where(level => level is not (0xC0 or 0x9F))], wanted = [.. Enumerable.Repeat(0xFF, thick), .. Enumerable.Repeat(0xDF, thick)];
            Expect(lines.SequenceEqual(wanted), $"{when}: {where} is a white line and a light gray one, each {thick} whole pixels. It is {string.Join(" ", seen)}.");
        }
        Lines("the page's left edge", Across(page.Top + page.Height * 0.9));
        if (!row) { if (home) Lines("the page's top edge", Down(page.Left + page.Width / 2)); return; }
        var tabs = Named<ListBox>(window, "CheckTabs");
        for (int index = 0; index < tabs.Items.Count; index++)
        {
            var tab = Place(window, (FrameworkElement)tabs.ItemContainerGenerator.ContainerFromIndex(index), display);
            int[] seen = Down(tab.Left + tab.Width / 2);
            // The first tab stands on the page's left side, so its left edge and the page's are one line.
            if (index == 0)
            {
                int White(double y) => Enumerable.Range((int)(page.Left - 3 * unit), reach * 2).FirstOrDefault(x => Pixel(picture, x, (int)y).G == 0xFF, -1);
                int on = White(tab.Top + tab.Height / 2), under = White(page.Top + page.Height * 0.9);
                Expect(on > 0 && on == under, $"{when}: the first tab's left edge is the page's. The tab's is at {on}, the page's at {under}.");
            }
            if (index == tabs.SelectedIndex) Expect(seen.All(level => level == 0xC0), $"{when}: there is no line under the open tab. There is {string.Join(" ", seen)}.");
            else Lines($"the page's top edge under closed tab {index + 1}", seen);
        }
        Lines("the page's top edge beside the tabs", Down(page.Right - 60 * unit));
    }

    private static BitmapSource Draw(MainWindow window, double display)
    {
        var picture = new RenderTargetBitmap((int)(window.ActualWidth * display), (int)(window.ActualHeight * display), 96 * display, 96 * display, PixelFormats.Pbgra32);
        picture.Render(window);
        return picture;
    }

    private static Rect Place(MainWindow window, FrameworkElement part, double display)
    {
        var at = part.TransformToAncestor(window).TransformBounds(new Rect(part.RenderSize));
        at.Scale(display, display);
        return at;
    }

    private static Color Pixel(BitmapSource picture, int x, int y)
    {
        var pixel = new byte[4];
        picture.CopyPixels(new Int32Rect(x, y, 1, 1), pixel, 4, 0);
        return Color.FromRgb(pixel[2], pixel[1], pixel[0]);
    }
}
