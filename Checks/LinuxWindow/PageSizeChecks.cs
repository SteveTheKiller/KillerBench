using Avalonia.Controls;
using KillerBench.Services;
using static ScanChecks;

/// <summary>Every kind of page comes to rest at every size of the window. A scroll bar takes some of the page's width, and a page that fits itself to the
/// room it has can bring the bar with one answer and send it away with the next. Avalonia ends such a round with an exception, and the app with it.</summary>
internal static class PageSizeChecks
{
    internal static Task RunAsync(RealWindow real)
    {
        const System.Reflection.BindingFlags Own = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var grow = typeof(KillerBench.Shell.MainWindow).GetMethod("SetAppScale", Own) ?? throw new Exception("The window has no app size.");
        var open = typeof(KillerBench.Shell.MainWindow).GetMethod("OpenCheck", Own) ?? throw new Exception("The window opens no checks.");
        var navigation = real.Named<ListBox>("WorkspaceNavigation");
        var areas = real.Named<ListBox>("CategoryList");
        var all = areas.Items.OfType<KillerBench.Shell.ToolCategory>().ToArray();
        var failures = new List<string>();
        // Home, History, three areas and a check.
        (string Name, Action Go)[] pages =
        [
            ("Home", () => navigation.SelectedIndex = 0),
            ("History", () => real.Click(real.Named<Button>("SidebarHistory"))),
            .. all.Take(3).Select(area => (area.Id, (Action)(() => { navigation.SelectedIndex = 1; areas.SelectedItem = area; }))),
            ("a check", () => { navigation.SelectedIndex = 1; open.Invoke(real.Window, [all[0].Tools[0]]); }),
        ];
        foreach (var theme in new[] { Theme.Dark, Theme.SE98 })
            foreach (double size in new[] { 1, 0.9, 1.1, 2.5 })
                foreach (var (name, go) in pages)
                {
                    ThemeManager.Apply(theme);
                    grow.Invoke(real.Window, [size]);
                    // The smallest window grows with the app and stops at the screen. 1024 x 768 is the smallest one here.
                    double least = Math.Min(1024, 800 * size), low = Math.Min(700, 500 * size);
                    (real.Window.MinWidth, real.Window.MinHeight) = (least, low);
                    Step(1600, 900);
                    go();
                    // Both sides of the window change at once, as when somebody drags its corner.
                    for (double width = 1600; width >= least; width -= 15) Step(width, width % 2 == 0 ? 793 : 800);
                    for (double height = 1000; height >= low; height -= 15) Step(1100, height);

                    void Step(double width, double height)
                    {
                        (real.Window.Width, real.Window.Height) = (Math.Max(width, least), height);
                        try { real.Settle(); }
                        catch (Exception error) when (error.Message.Contains("layout loop")) { failures.Add($"{name} at {real.Window.Width} x {height}, {theme}, {size:P0}"); }
                    }
                }
        True(failures.Count == 0, $"every page comes to rest. These {failures.Count} don't: {string.Join("; ", failures.Take(40))}");
        return Task.CompletedTask;
    }
}
