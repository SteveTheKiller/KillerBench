using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KillerBench.Engine.Workflows;
using KillerBench.Services;
using KillerBench.Shell;
using static BenchWindow;

/// <summary>The tabs stand in the title bar, between the app's name and the search box, and the open one runs into its page. In 98SE they have
/// a row of their own under the title bar.</summary>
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
            double free = (Place(window, Tab(tabs, 0)).Right + Place(window, search).Left) / 2;
            Expect(window.InputHitTest(new Point(free, bar.Top + bar.Height / 2)) is DependencyObject hit && !Inside(hit, tabs), "The empty part of the title bar isn't the tabs'.");

            double full = search.ActualWidth;
            foreach (var kind in new[] { WorkflowKind.WindowsUpdate, WorkflowKind.Network, WorkflowKind.Printing }) { Invoke(window, "OpenCheck", kind); Pump(150); }
            Stands(window, "Four tabs");
            Expect(Place(window, Tab(tabs, 3)).Right <= Place(window, search).Left, "Four tabs fit beside the search box.");
            ThemeManager.Apply(Theme.SE98);
            Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 0;
            Pump(300);
            string[] homeBar = Bar(window, out _, out _);
            Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 1;
            foreach (int open in new[] { 0, 1, 3 }) { tabs.SelectedIndex = open; Pump(300); Classic(window, tabs, open, homeBar); }
            ThemeManager.Apply(Theme.Dark);
            Pump(300);

            foreach (var kind in new[] { WorkflowKind.BitLocker, WorkflowKind.Services, WorkflowKind.Privacy, WorkflowKind.DeviceProblems }) { Invoke(window, "OpenCheck", kind); Pump(150); }
            Expect(search.ActualWidth < full && search.ActualWidth >= 30, $"The search box makes room for many tabs and keeps its icon. It went from {full:0} to {search.ActualWidth:0}.");
            Stands(window, "Eight tabs");
            var last = Place(window, Tab(tabs, 7));
            Expect(last.Right <= Place(window, tabs).Right - 11.5, $"The tab at the end of the row has room for its shadow. It ends at {last.Right:0}, the row at {Place(window, tabs).Right:0}.");
            Expect(last.Right <= Place(window, search).Left + 0.5,$"The tab that was opened last is scrolled into view. It ends at {last.Right:0}, and the search box starts at {Place(window, search).Left:0}.");
            Named<TextBox>(window, "TitleSearchBox").Focus();
            Pump(200);
            Expect(search.ActualWidth >= full - 1, "The search box is as wide as before while somebody types in it.");
            tabs.Focus();

            foreach (double scale in new[] { 0.8, 1.5, 2.5 })
            {
                Invoke(window, "SetAppScale", scale);
                Pump(300);
                Stands(window, $"At {scale:P0}");
                Rect open = Place(window, Tab(tabs, 7)), row = Place(window, tabs);
                Expect(open.Left >= row.Left - 1 && open.Right <= row.Right + 2 * scale + 1, $"At {scale:P0} the open tab is still whole. It goes from {open.Left:0} to {open.Right:0}, the row from {row.Left:0} to {row.Right:0}.");
            }
            Invoke(window, "SetAppScale", 1.0);
            window.FlowDirection = FlowDirection.RightToLeft;
            Pump(300);
            Stands(window, "From the right");
        }, "the tabs stand in the title bar beside the app's name, the open one runs into its page, the search box makes room for them, and the empty part still moves the window.");
    }

    // 98SE's title bar holds no tabs, so it looks the same with tabs open as on Home, buttons and search box included. The tabs have their
    // own row between it and the page: a gray line around the open one, which runs into the page, and the window's gray under the others.
    private static void Classic(MainWindow window, ListBox tabs, int open, string[] homeBar)
    {
        string when = $"98SE with tab {open + 1} open";
        string[] now = Bar(window, out int width, out Func<double, double, string> at);
        int other = Enumerable.Range(0, now.Length).FirstOrDefault(i => now[i] != homeBar[i], -1);
        Expect(other < 0, $"{when}: the title bar looks as it does on Home. It differs at {other % width}, {other / width}.");
        double under = Math.Round(Place(window, Named<FrameworkElement>(window, "CaptionBar")).Bottom), page = Math.Round(Page(window).Top);
        for (int index = 0; index < tabs.Items.Count; index++)
        {
            var place = Place(window, Tab(tabs, index));
            Expect(place.Top >= under && place.Height == 32, $"{when}, tab {index + 1}: it stands under the title bar, 32 high. It starts at {place.Top:0.#}, the bar ends at {under:0.#}, and it is {place.Height:0.#} high.");
            bool isOpen = index == open;
            string[] column = [.. Enumerable.Range((int)place.Top, (int)(page - place.Top) + 1).Select(y => at(Math.Round(place.Left) + 6, y))];
            string where = $"{when}, tab {index + 1}: from its top down to the page it is {string.Join(" ", column)}";
            Expect(column[0] == (isOpen ? "808080" : "c0c0c0"), where + ". Only the open one has a line around it.");
            Expect(column[1..^1].All(color => color == (isOpen ? "ffffff" : "c0c0c0")), where + ". It is one plain color.");
            Expect(column[^1] == (isOpen ? "ffffff" : "808080"), where + ". Only the open one runs into the page.");
        }
    }

    /// <summary>The title bar's pixels, all of its width and height.</summary>
    private static string[] Bar(MainWindow window, out int width, out Func<double, double, string> at)
    {
        var picture = new System.Windows.Media.Imaging.RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        picture.Render(window);
        var pixels = new byte[picture.PixelWidth * picture.PixelHeight * 4];
        picture.CopyPixels(pixels, picture.PixelWidth * 4, 0);
        int across = width = picture.PixelWidth;
        at = (x, y) => { int i = ((int)y * across + (int)x) * 4; return $"{pixels[i + 2]:x2}{pixels[i + 1]:x2}{pixels[i]:x2}"; };
        var pixel = at;
        // One row further down than the bar, where the raised edge over the page starts.
        int rows = (int)Math.Round(Place(window, Named<FrameworkElement>(window, "CaptionBar")).Bottom) + 1;
        return [.. Enumerable.Range(0, rows * across).Select(i => pixel(i % across, i / across))];
    }

    // In the title bar, clear of the name and the search box, and the open tab reaches the page's top line.
    private static void Stands(MainWindow window, string when)
    {
        var bar = Place(window, Named<FrameworkElement>(window, "CaptionBar"));
        var strip = Named<ListBox>(window, "CheckTabs");
        var tabs = Place(window, strip);
        Rect logo = Place(window, Named<FrameworkElement>(window, "LogoBar")), search = Place(window, Named<FrameworkElement>(window, "TitleSearchHost")), page = Page(window);
        bool mirrored = window.FlowDirection == FlowDirection.RightToLeft;
        // Below 100% the row is lower than the title bar and stands at its foot.
        Expect(tabs.Top >= bar.Top && tabs.Top < bar.Top + bar.Height / 2, $"{when}: the tabs stand in the title bar. They start at {tabs.Top:0.#}, the title bar goes from {bar.Top:0.#} to {bar.Bottom:0.#}.");
        Expect(tabs.Bottom >= page.Top && tabs.Bottom <= page.Top + 3, $"{when}: the open tab reaches its page. The tabs end at {tabs.Bottom:0.#}, the page starts at {page.Top:0.#}.");
        Expect(mirrored ? tabs.Right <= logo.Left && tabs.Left >= search.Right : tabs.Left >= logo.Right && tabs.Right <= search.Left,
            $"{when}: the tabs stand between the name and the search box. The name {logo.Left:0} to {logo.Right:0}, the tabs {tabs.Left:0} to {tabs.Right:0}, the search box {search.Left:0} to {search.Right:0}.");
        Expect(strip.ActualWidth > 40, when + ": there is room for a tab.");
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
