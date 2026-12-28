using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using KillerBench.Services;
using KillerBench.Shell;
using static BenchWindow;

/// <summary>The window opens as it was closed: its size, its place and maximized. It never opens off the screen or below its smallest size.
/// Checks/LinuxWindow/PlaceChecks.cs asks the same of the Linux window.</summary>
internal static class WindowPlaceChecks
{
    internal static int Run()
    {
        using var desk = new FakeDesk();
        return BenchWindow.Run(desk, first =>
        {
            var kept = new Dictionary<string, string>();
            var before = (ThemeManager.GetSetting, ThemeManager.SetSetting);
            ThemeManager.GetSetting = kept.GetValueOrDefault;
            ThemeManager.SetSetting = (key, value) => kept[key] = value;
            try
            {
                // Windows leaves room for the taskbar, but this desktop may have none.
                Rect area = SystemParameters.WorkArea;
                Size smallest = new(first.MinWidth, first.MinHeight);
                var wanted = new Rect(area.Left + 60, area.Top + 40, smallest.Width + 37, smallest.Height + 23);

                Reopen("Closed at a place of its own", window => (window.Left, window.Top, window.Width, window.Height) = (wanted.Left, wanted.Top, wanted.Width, wanted.Height), wanted, false);
                Reopen("Closed maximized", window => window.WindowState = WindowState.Maximized, wanted, true);
                Reopen("Closed after it was maximized", window => window.WindowState = WindowState.Normal, wanted, false);
                Reopen("Closed minimized", window => window.WindowState = WindowState.Minimized, wanted, false);

                foreach (var (name, saved) in new[]
                {
                    ("A screen that is gone", $"{area.Right + 5000},{area.Top + 40},{wanted.Width},{wanted.Height},0"),
                    ("Half off the screen", $"{area.Right - 200},{area.Bottom - 200},{wanted.Width},{wanted.Height},0"),
                    ("Smaller than it may be", $"{area.Left + 60},{area.Top + 40},120,90,0"),
                    ("Larger than the screen", $"{area.Left},{area.Top},{area.Width + 900},{area.Height + 900},0"),
                })
                {
                    kept["WindowPlacement"] = saved;
                    var window = Open();
                    Rect now = Place(window);
                    Expect(area.Contains(new Rect(now.Left + 1, now.Top + 1, now.Width - 2, now.Height - 2)), $"{name}: the window opens inside the work area {area}. It opens at {now}.");
                    Expect(now.Width >= smallest.Width - 0.5 && now.Height >= smallest.Height - 0.5, $"{name}: the window isn't below its smallest size {smallest}. It is {now.Size}.");
                    Close(window);
                }

                // The smallest size grows with the app, up to the screen's, so the sidebar and the page keep their room.
                kept["WindowPlacement"] = $"{area.Left + 60},{area.Top + 40},{wanted.Width},{wanted.Height},0";
                var sized = Open();
                foreach (double size in new[] { 1.0, 1.25, 2.5, 0.7 })
                {
                    typeof(MainWindow).GetMethod("ApplyAppScale", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(sized, [size]);
                    Pump(300);
                    Size least = new(Math.Min(800 * Math.Max(1, size), area.Width), Math.Min(500 * Math.Max(1, size), area.Height));
                    Rect now = Place(sized);
                    Expect((sized.MinWidth, sized.MinHeight) == (Math.Floor(least.Width), Math.Floor(least.Height)), $"At {size:P0} the smallest window is {least}. It is {sized.MinWidth} x {sized.MinHeight}.");
                    Expect(now.Width >= least.Width - 1 && now.Height >= least.Height - 1 && area.Contains(new Rect(now.Left + 1, now.Top + 1, now.Width - 2, now.Height - 2)), $"At {size:P0} the window grew to {least} on the screen {area}. It is {now}.");
                }
                Close(sized);

                kept["WindowPlacement"] = "not a place";
                var plain = Open();
                Expect(area.Contains(Place(plain).TopLeft), "A setting that can't be read opens the window as usual.");
                Close(plain);
            }
            finally { (ThemeManager.GetSetting, ThemeManager.SetSetting) = before; }

            void Reopen(string name, Action<MainWindow> leave, Rect expected, bool maximized)
            {
                var window = Open();
                leave(window);
                Pump(200);
                Close(window);
                window = Open();
                Same(name + ": maximized", maximized.ToString(), (window.WindowState == WindowState.Maximized).ToString());
                Same(name + ": the place", Round(expected), Round(maximized ? window.RestoreBounds : Place(window)));
                Close(window);
            }
        }, "the window opens at the size and place it was closed at, maximized if it was, and always on a screen and at least at its smallest size.");
    }

    private static MainWindow Open()
    {
        var window = new MainWindow { ShowInTaskbar = false };
        window.Show();
        Pump(400);
        return window;
    }

    private static void Close(MainWindow window) { window.Close(); Pump(300); }

    private static string Round(Rect place) => $"{place.Left:0},{place.Top:0} {place.Width:0}x{place.Height:0}";

    /// <summary>Where Windows has the window, not where it believes to be.</summary>
    private static Rect Place(Window window)
    {
        if (!GetWindowRect(new WindowInteropHelper(window).Handle, out var at)) throw new System.ComponentModel.Win32Exception();
        double scale = System.Windows.Media.VisualTreeHelper.GetDpi(window).DpiScaleX;
        return new(at.Left / scale, at.Top / scale, (at.Right - at.Left) / scale, (at.Bottom - at.Top) / scale);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Edges { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr window, out Edges at);
}
