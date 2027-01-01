using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KillerBench.Engine.Workflows;
using KillerBench.Services;
using KillerBench.Shell;
using static BenchWindow;

/// <summary>The tabs leave the title bar when the window gets too narrow and come back when it is wide enough, one time each way. A bar that needs
/// another width with the tabs in it than without them would send them back and forth at one certain width, and the window would hang.
/// Checks/LinuxWindow/TitleRowChecks.cs asks the same of the Linux window.</summary>
internal static class TitleRowChecks
{
    internal static int Run()
    {
        using var desk = new FakeDesk { Elevated = true };
        return BenchWindow.Run(desk, window =>
        {
            Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 1;
            foreach (var kind in new[] { WorkflowKind.WindowsUpdate, WorkflowKind.BitLocker, WorkflowKind.Services }) { Invoke(window, "OpenCheck", kind); Pump(150); }
            var tabs = Named<ListBox>(window, "CheckTabs");
            var host = Named<FrameworkElement>(window, "CheckTabHost");
            var bar = Named<Grid>(window, "CaptionBar");
            bool up = true;
            int moves = 0;
            window.LayoutUpdated += (_, _) =>
            {
                if (ReferenceEquals(host.Parent, bar) == up) return;
                up = !up;
                if (++moves > 20) throw new InvalidOperationException($"The tabs go back and forth between the title bar and their own row at a width of {window.Width:0.##}.");
            };
            foreach (var theme in new[] { Theme.SE98, Theme.Dark })
                foreach (var (size, display) in new[] { (1.0, 1.0), (1.25, 1.0), (1.5, 1.0), (1.0, 1.25), (1.0, 1.5) })
                    foreach (bool typing in new[] { false, true })
                    {
                        ThemeManager.Apply(theme);
                        VisualTreeHelper.SetRootDpi(window, new DpiScale(display, display));
                        Invoke(window, "SetAppScale", size);
                        // The smallest window is wider than this, except on a small screen.
                        window.MinWidth = 0;
                        var box = Named<TextBox>(window, "TitleSearchBox");
                        if (typing) box.Focus(); else tabs.Focus();
                        Expect(box.IsKeyboardFocusWithin == typing, $"The search box is {(typing ? "" : "not ")}in use.");
                        string when = $"{theme}, app {size:P0}, display {display:P0}{(typing ? ", typing in the search box" : "")}";
                        double wide = Math.Ceiling(1000 * size), at = wide;
                        To(wide);
                        Expect(up, $"{when}: the tabs are in the title bar of a wide window.");
                        while (up && at > 200) To(at -= 10);
                        Expect(!up, $"{when}: the tabs leave the bar of a narrow window.");

                        // Every pixel of the screen from above that width to below it, and back.
                        int from = (int)Math.Round((at + 20) * display), to = (int)Math.Round((at - 15) * display);
                        To(from / display);
                        Expect(up, $"{when}: the tabs are back before the way down.");
                        int down = Way(from, to, -1), back = Way(to, from, 1);
                        Same(when + ": the width at which they come back is the one after the last at which they are down", (down + 1).ToString(), back.ToString());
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
                            Same($"{when}: how often the tabs move while the window gets {(step < 0 ? "narrower" : "wider")}", "1", moves.ToString());
                            Expect(up == step > 0, $"{when}: the tabs end {(step > 0 ? "in the title bar" : "in their own row")}.");
                            return moved;
                        }
                    }

            void To(double width) { window.Width = width; window.UpdateLayout(); Pump(1); }
        }, "the tabs change between the title bar and their own row one time each way, at every pixel of width around that place, in 98SE and Dark, at 100, 125 and 150%.");
    }
}
