using Avalonia;
using Avalonia.Controls;
using KillerBench.Services;
using KillerBench.Shell;
using static ScanChecks;

/// <summary>The window opens as it was closed: its size, its place and maximized, and never below its smallest size. Checks/WindowPlaceChecks.cs asks the
/// same of the Windows window. Whether a real desktop puts it there, only a lab machine shows.</summary>
internal static class PlaceChecks
{
    internal static async Task RunAsync(RealWindow real)
    {
        string? before = ThemeManager.GetSetting("WindowPlacement");
        try
        {
            await Reopen("closed at a place of its own", window => { window.Position = new(70, 50); (window.Width, window.Height) = (880, 560); }, WindowState.Normal);
            await Reopen("closed maximized", window => window.WindowState = WindowState.Maximized, WindowState.Maximized);
            await Reopen("closed after it was maximized", window => window.WindowState = WindowState.Normal, WindowState.Normal);

            ThemeManager.SetSetting("WindowPlacement", "70,50,120,90,0");
            var small = Open();
            Same(new Size(small.MinWidth, small.MinHeight), new Size(small.Width, small.Height), "a saved size below the smallest one");
            await Close(small);

            // A size that a person gave it may reach from edge to edge. Only a Wayland desktop keeps the size of its bar to itself, so there a tenth stays free.
            foreach (var (wayland, wide) in new[] { (false, 1280.0), (true, 1152.0) })
            {
                ThemeManager.SetSetting("WindowPlacement", "0,0,1280,700,0");
                var window = Open();
                window.HoldOpeningSize(() => new Size(1280, 800), wayland)();
                Same(wide, window.Width, "the saved width on a screen as wide, " + (wayland ? "on Wayland" : "on X11"));
                await Close(window);
            }
        }
        finally { ThemeManager.SetSetting("WindowPlacement", before ?? ""); }

        MainWindow Open()
        {
            var window = new MainWindow();
            window.Show();
            real.Settle();
            return window;
        }

        async Task Close(MainWindow window)
        {
            bool closed = false;
            window.Closed += (_, _) => closed = true;
            window.Close();
            await real.Until(() => closed, "the second window to close");
        }

        async Task Reopen(string name, Action<MainWindow> leave, WindowState expected)
        {
            var window = Open();
            leave(window);
            real.Settle();
            await Close(window);
            window = Open();
            Same(expected, window.WindowState, name + ": how it opens");
            var place = window.RestoreBounds;
            Same("70,50 880x560", $"{place.X:0},{place.Y:0} {place.Width:0}x{place.Height:0}", name + ": where it opens");
            await Close(window);
        }
    }
}
