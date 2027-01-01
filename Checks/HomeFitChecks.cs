using System.Windows;
using KillerBench.Shell;
using static BenchWindow;

/// <summary>Home looks the same at a size whatever size the window had before: its heading on top and the whole computer under it.</summary>
internal static class HomeFitChecks
{
    internal static int Run()
    {
        using var desk = WindowsProblemChecks.NoInternet();
        return BenchWindow.Run(desk, window =>
        {
            foreach (var (wide, high) in new[] { (1100d, 800d), (1600d, 1000d) })
            {
                Size(window, 1, wide - 10, high - 10);
                var expected = Size(window, 1, wide, high);
                foreach (var (small, low, app) in new[] { (800d, 500d, 1d), (800d, 500d, 2.5), (800d, 320d, 1d), (1900d, 500d, 1d) })
                {
                    Size(window, app, small, low);
                    string when = $"{wide:0} by {high:0}, after {small:0} by {low:0} at {app:P0}";
                    var (head, map, page) = Size(window, 1, wide, high);
                    Expect(map.Bottom <= page + 1, $"{when}: the computer ends on the page. It ends at {map.Bottom:0} of {page:0}.");
                    Expect(Math.Abs(head - expected.Head) < 2 && Math.Abs(map.Height - expected.Map.Height) < 2, $"{when}: the heading and the computer are as high as before, {expected.Head:0} and {expected.Map.Height:0}. They are {head:0} and {map.Height:0}.");
                }
            }
        }, "Home's heading and computer have the same size whatever size the window had before.");
    }

    // In one step, as maximizing does it.
    private static (double Head, Rect Map, double Page) Size(MainWindow window, double app, double wide, double high)
    {
        Invoke(window, "SetAppScale", app);
        TitleTabsChecks.OnSmallScreen(window, wide, high);
        Pump(300);
        var page = Named<FrameworkElement>(window, "OverviewScroll");
        var map = Named<FrameworkElement>(window, "SystemAreas");
        return (Named<FrameworkElement>(window, "OverviewHeroSpot").ActualHeight, map.TransformToAncestor(page).TransformBounds(new Rect(map.RenderSize)), page.ActualHeight);
    }
}
