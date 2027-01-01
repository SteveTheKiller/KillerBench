using Avalonia.Controls;
using Avalonia.Headless;
using KillerBench.Services;
using static ScanChecks;

/// <summary>The tabs leave the title bar when the window gets too narrow and come back when it is wide enough, one time each way, at every pixel of
/// width around that place. Checks/TitleRowChecks.cs asks the same of the Windows window and says why.</summary>
internal static class TitleRowChecks
{
    internal static Task RunAsync(RealWindow real)
    {
        const System.Reflection.BindingFlags Own = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var open = typeof(KillerBench.Shell.MainWindow).GetMethod("OpenCheck", Own) ?? throw new Exception("The window opens no checks.");
        var grow = typeof(KillerBench.Shell.MainWindow).GetMethod("SetAppScale", Own) ?? throw new Exception("The window has no app size.");
        // Home has no tabs.
        real.Named<ListBox>("WorkspaceNavigation").SelectedIndex = 1;
        var areas = real.Named<ListBox>("CategoryList");
        foreach (var tool in areas.Items.OfType<KillerBench.Shell.ToolCategory>().SelectMany(area => area.Tools).Take(3)) { open.Invoke(real.Window, [tool]); real.Settle(); }
        True(real.Named<ListBox>("CheckTabs") is { IsEffectivelyVisible: true, ItemCount: > 1 }, "there are tabs to move");
        var host = real.Named<Control>("CheckTabHost");
        var bar = real.Named<Grid>("CaptionBar");
        bool up = true;
        int moves = 0;
        real.Window.LayoutUpdated += (_, _) =>
        {
            if (ReferenceEquals(host.Parent, bar) == up) return;
            up = !up;
            if (++moves > 20) throw new Exception($"The tabs go back and forth between the title bar and their own row at a width of {real.Window.Width:0.##}.");
        };
        foreach (var theme in new[] { Theme.SE98, Theme.Dark })
            foreach (var (size, display) in new[] { (1.0, 1.0), (1.25, 1.0), (1.5, 1.0), (1.0, 1.25), (1.0, 1.5) })
                foreach (bool typing in new[] { false, true })
                {
                    ThemeManager.Apply(theme);
                    real.Window.SetRenderScaling(display);
                    grow.Invoke(real.Window, [size]);
                    // The smallest window is wider than this, except on a small screen.
                    real.Window.MinWidth = 0;
                    var box = real.Named<TextBox>("TitleSearchBox");
                    real.Settle();
                    if (typing) box.Focus(); else (areas.ContainerFromIndex(0) ?? throw new Exception("The sidebar shows no area.")).Focus();
                    Same(typing, box.IsKeyboardFocusWithin, "whether the search box is in use");
                    string when = $"{theme}, app {size:P0}, display {display:P0}{(typing ? ", typing in the search box" : "")}";
                    double at = Math.Ceiling(1000 * size);
                    To(at);
                    True(up, when + ": the tabs are in the title bar of a wide window");
                    while (up && at > 200) To(at -= 10);
                    True(!up, when + ": the tabs leave the bar of a narrow window");

                    // Every pixel of the screen from above that width to below it, and back.
                    int from = (int)Math.Round((at + 20) * display), to = (int)Math.Round((at - 15) * display);
                    To(from / display);
                    True(up, when + ": the tabs are back before the way down");
                    int down = Way(from, to, -1), back = Way(to, from, 1);
                    Same(down + 1, back, when + ": the width at which they come back, one more than the last at which they are down");
                    Console.WriteLine($"{when}: down at {down} pixels, up at {back}");

                    int Way(int start, int end, int step)
                    {
                        moves = 0;
                        int moved = 0;
                        for (int pixel = start; pixel != end + step; pixel += step)
                        {
                            int before = moves;
                            To(pixel / display);
                            if (moves != before) moved = pixel;
                        }
                        Same(1, moves, $"{when}: how often the tabs move while the window gets {(step < 0 ? "narrower" : "wider")}");
                        True(up == step > 0, $"{when}: the tabs end {(step > 0 ? "in the title bar" : "in their own row")}");
                        return moved;
                    }
                }
        return Task.CompletedTask;

        void To(double width) { real.Window.Width = width; real.Settle(); }
    }
}
