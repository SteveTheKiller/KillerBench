using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KillerBench.Controls;
using KillerBench.Engine.Workflows;
using KillerBench.Services;
using KillerBench.Shell;
using static BenchWindow;

/// <summary>A tab in the title bar that would stand over the sidebar leans, so its foot is on the page, and it goes by where the tab is right now.
/// The row keeps its place, and a tab that leans keeps its slot, so the scrolling doesn't change. With LEAN_OUT set, pictures go there.</summary>
internal static class LeaningTabsChecks
{
    internal static int Run()
    {
        using var desk = new FakeDesk { Elevated = true };
        return BenchWindow.Run(desk, window =>
        {
            Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 1;
            RailSizes.Choose(RailSize.Large);
            window.Width = 905;
            foreach (var kind in new[] { WorkflowKind.WindowsUpdate, WorkflowKind.DeviceProblems }) Open(window, kind);
            foreach (var theme in new[] { Theme.Dark, Theme.Light })
            {
                ThemeManager.Apply(theme);
                foreach (int open in new[] { 2, 0 })
                {
                    Tabs(window).SelectedIndex = open;
                    Pump(300);
                    string when = $"{theme}, three tabs, tab {open + 1} open";
                    Stands(window, when, 1);
                    Picture(window, $"{theme}-3-open{open + 1}");
                }
            }

            ThemeManager.Apply(Theme.Dark);
            foreach (var kind in new[] { WorkflowKind.Network, WorkflowKind.Printing, WorkflowKind.BitLocker, WorkflowKind.Services, WorkflowKind.Privacy }) Open(window, kind);
            foreach (int open in new[] { 7, 2 })
            {
                Tabs(window).SelectedIndex = open;
                Pump(300);
                var row = Scroller(window);
                double whole = row.ExtentWidth;
                Expect(row.ScrollableWidth > 200, $"Eight tabs scroll. There are {row.ScrollableWidth:0} to scroll.");
                // The open one comes back whole when something else had been scrolled to, so it isn't over the sidebar.
                if (open == 2) Expect(CutTab.GetLean(Tab(window, 2)) is null, "The open tab is scrolled until it is clear of the sidebar.");
                for (double to = 0; to <= row.ScrollableWidth; to += 7)
                {
                    row.ScrollToHorizontalOffset(to);
                    Pump(15);
                    string when = $"Eight tabs, tab {open + 1} open, scrolled by {to:0}";
                    Same(when + ": nothing moves the row back", to.ToString("0"), row.HorizontalOffset.ToString("0"));
                    Same(when + ": the row is as long as before", whole.ToString("0.0"), row.ExtentWidth.ToString("0.0"));
                    Stands(window, when, null);
                }
                // Half of the open tab, or of the last one that gets there, is before the page's edge.
                double half = Slot(window, Math.Min(open, 3)) + Tab(window, 7).ActualWidth / 2 - Edge(window) + row.HorizontalOffset;
                foreach (var theme in new[] { Theme.Dark, Theme.Light })
                {
                    ThemeManager.Apply(theme);
                    Pump(300);
                    row.ScrollToHorizontalOffset(Math.Min(half, row.ScrollableWidth));
                    Pump(300);
                    Stands(window, $"{theme}, tab {open + 1} open, half a tab before the page", null);
                    Picture(window, $"{theme}-8-open{open + 1}-half");
                }
                ThemeManager.Apply(Theme.Dark);
            }

            foreach (double scale in new[] { 0.7, 1.5 })
            {
                Invoke(window, "SetAppScale", scale);
                window.Width = 905 * scale;
                Pump(300);
                Stands(window, $"At {scale:P0}", null);
            }
            Invoke(window, "SetAppScale", 1.0);
            window.Width = 905;
            window.FlowDirection = FlowDirection.RightToLeft;
            Pump(300);
            Scroller(window).ScrollToHorizontalOffset(60);
            Pump(200);
            Stands(window, "From the right", null);
            Picture(window, "Dark-right");
            window.FlowDirection = FlowDirection.LeftToRight;

            ThemeManager.Apply(Theme.SE98);
            Pump(300);
            None(window, "98SE");
            ThemeManager.Apply(Theme.Dark);
            window.Width = 890;   // icons only
            Pump(300);
            None(window, "The sidebar with icons only");
        }, "a tab over the sidebar leans with its foot on the page, scrolled or not, and keeps its slot; 98SE and the narrow sidebar have none.");
    }

    private static void Open(MainWindow window, WorkflowKind kind) { Invoke(window, "OpenCheck", kind); Pump(200); }
    private static ListBox Tabs(MainWindow window) => Named<ListBox>(window, "CheckTabs");
    private static ListBoxItem Tab(MainWindow window, int index) => (ListBoxItem)Tabs(window).ItemContainerGenerator.ContainerFromIndex(index);
    private static bool Shows(ListBoxItem tab) => ((FrameworkElement)tab.Template.FindName("TabSpot", tab)).IsVisible;
    private static ScrollViewer Scroller(MainWindow window) => (ScrollViewer)Tabs(window).Template.FindName("CheckTabScroll", Tabs(window));

    // In the units of the row, where the page begins and where a tab's own place in the row does.
    private static double Edge(MainWindow window) => Named<FrameworkElement>(window, "PageEdge").TranslatePoint(new Point(0, 0), Tabs(window)).X;
    private static double Slot(MainWindow window, int index) => Tab(window, index).TranslatePoint(new Point(0, 0), Tabs(window)).X - Tab(window, index).Margin.Left;

    private static void None(MainWindow window, string when)
    {
        for (int i = 0; i < Tabs(window).Items.Count; i++)
            Expect(CutTab.GetLean(Tab(window, i)) is null && Shows(Tab(window, i)) &&Tab(window, i).Margin.Left == 0, $"{when}: tab {i + 1} stands upright in its own place.");
    }

    private static void Stands(MainWindow window, string when, int? leaning)
    {
        double edge = Edge(window), line = 1 / VisualTreeHelper.GetDpi(window).DpiScaleX + 0.01;
        int found = 0;
        for (int i = 0; i < Tabs(window).Items.Count; i++)
        {
            var tab = Tab(window, i);
            double slot = Slot(window, i), next = i + 1 < Tabs(window).Items.Count ? Slot(window, i + 1) : double.NaN;
            var lean = CutTab.GetLean(tab);
            string one = $"{when}: tab {i + 1}";
            if (slot >= edge - 0.01) { Expect(lean is null && tab.Margin.Left == 0 && Shows(tab), one + " is over the page and upright."); continue; }
            if (!double.IsNaN(next) && next <= edge + 0.01) { found++; Expect(!Shows(tab), one + " is all the way over the sidebar and hidden."); continue; }
            if (lean is null) { Expect(false, $"{one} starts at {slot:0.0} over the sidebar and doesn't lean. The page starts at {edge:0.0}."); continue; }
            found++;
            double left = tab.TranslatePoint(new Point(0, 0), Tabs(window)).X;
            // The open tab's face is drawn for this lean, also when the tab was hidden just before.
            if (tab.IsSelected && tab.Template.FindName("TabFace", tab) is IOpenTab { Face: { } face })
                Expect(Math.Abs(face.Start.X - (lean.Start[0].X - lean.Left)) < 0.1 && Math.Abs(face.End.X - face.Start.X - (lean.End[0].X - lean.Start[0].X)) < 0.1, $"{one} is drawn for its lean. Its foot goes from {face.Start.X:0.0} to {face.End.X:0.0}.");
            double foot = left + lean.Start[0].X - lean.Left, top = left + lean.Start[^1].X - lean.Left;
            Expect(Shows(tab) && Math.Abs(foot - edge) <= line, $"{one} has its foot on the page's edge. It is at {foot:0.0}, the edge at {edge:0.0}.");
            Expect(top <= foot + 0.01, one + " leans out over the sidebar.");
            if (!double.IsNaN(next)) Expect(Math.Abs(left + tab.ActualWidth - next) <= line, $"{one} ends where the next one begins. It ends at {left + tab.ActualWidth:0.0}, and that is at {next:0.0}.");
            // The icon shows for as long as all of it fits, clear of the slanted edge. The name and the X go before it.
            FrameworkElement icon = (FrameworkElement)tab.Template.FindName("TabPicture", tab), close = (FrameworkElement)tab.Template.FindName("CheckTabClose", tab);
            double right = left + tab.ActualWidth, at = icon.TranslatePoint(new Point(0, 0), Tabs(window)).X, x = close.TranslatePoint(new Point(0, 0), Tabs(window)).X;
            Expect(icon.Opacity == 0 || Math.Abs(icon.ActualWidth - 20) < 0.01 && at >= edge, $"{one} has its whole icon over the page. It is {icon.ActualWidth:0.0} wide and starts at {at:0.0}.");
            if (at + 20 <= right - 6) Expect(icon.Opacity == 1, $"{one} shows its icon while it fits. It ends at {at + 20:0.0}, the tab at {right:0.0}, and its opacity is {icon.Opacity:0.00}.");
            if (at + 20 > right) Expect(icon.Opacity == 0, one + " shows no icon that sticks out of it.");
            if (close.IsVisible) Expect(close.Opacity == 0 || x >= at + 20 && x + close.ActualWidth <= right, one + " shows its X only beside the icon and inside the tab.");
            if (close.IsVisible) Expect(close.IsHitTestVisible == close.Opacity > 0, one + " takes a click on its X only while it shows.");
            if (when.Contains("half a tab") && tab.IsSelected) Expect(icon.Opacity == 1 && close.Opacity == 0, one + " still has its icon, and its X is gone.");
        }
        if (leaning is { } count) Same(when + ": the tabs that lean", count.ToString(), found.ToString());
    }

    private static void Picture(MainWindow window, string name)
    {
        if (Environment.GetEnvironmentVariable("LEAN_OUT") is not { Length: > 0 } folder) return;
        Pump(700);
        var page = (FrameworkElement)window.Content;
        var picture = new RenderTargetBitmap((int)(page.ActualWidth * 2), 360, 192, 192, PixelFormats.Pbgra32);
        var under = new DrawingVisual();
        using (var draw = under.RenderOpen()) draw.DrawRectangle((Brush)window.FindResource("BackgroundBrush"), null, new Rect(0, 0, page.ActualWidth, page.ActualHeight));
        picture.Render(under);
        picture.Render(page);
        using var to = File.Create(Path.Combine(folder, name + ".png"));
        new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } }.Save(to);
    }
}
