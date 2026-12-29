using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KillerBench.Services;
using KillerBench.Shell;
using static BenchWindow;

/// <summary>After a key press, no frame lies around a whole page or list. A button still has its ring.</summary>
internal static class PaneFrameChecks
{
    internal static int Run()
    {
        KillerFamily.Accessibility.AccessibleControls.Initialize();   // as App.xaml.cs does, or WPF's own frames are drawn
        using var desk = new FakeDesk();
        return BenchWindow.Run(desk, window =>
        {
            window.Activate();
            Open(window, "wi-fi keeps dropping", First(window, "wi-fi keeps dropping"));
            Finish(window);
            foreach (var theme in new[] { Theme.Dark, Theme.Light, Theme.TrashPolka, Theme.SE98 })
            {
                Show(window, "ConsoleBank");
                ThemeManager.Apply(theme);
                // Trash Polka's ink and the change of theme are drawn a little later.
                Pump(theme == Theme.TrashPolka ? 6000 : 1500);
                int seen = 0;
                foreach (string page in new[] { "ConsoleBank", "OverviewPage", "HistoryPage" })
                {
                    Show(window, page);
                    foreach (var pane in Find<Control>(window).Where(pane => pane is ScrollViewer or ItemsControl && pane is not ComboBox && pane.Focusable && pane.IsVisible && pane.ActualHeight > 20 && pane.ActualWidth > 20).ToArray())
                    {
                        string name = (pane.Name.Length > 0 ? pane.Name : pane.GetType().Name) + " on " + page;
                        if (Changed(window, theme, name, pane) is not { } changed) { if (theme == Theme.Dark) Console.WriteLine("Hands the keyboard on: " + name); continue; }
                        if (theme == Theme.Dark) Console.WriteLine("Looked at: " + name);
                        seen++;
                        Expect(changed == 0, $"{theme}: a key press draws {changed} pixels around {name}.");
                    }
                }
                Expect(seen >= 3, $"{theme}: only {seen} panes took the keyboard, so little was looked at.");
                var button = Find<Button>(Named<FrameworkElement>(window, "HistoryPage")).First(button => button.IsVisible && button.IsEnabled && button.ActualWidth > 60);
                Expect((Changed(window, theme, "a button", button) ?? 0) > 20, $"{theme}: a button has no ring, so nobody sees where the keyboard is.");
            }
        }, "no key puts a frame around a whole page or list, and a button keeps its ring.");
    }

    private static string First(MainWindow window, string words)
    {
        Search(window, words);
        return Text(Named<ListBox>(window, "TitleSearchResults").Items[0]!, "Title");
    }

    private static void Show(MainWindow window, string page)
    {
        foreach (string name in new[] { "ConsoleBank", "OverviewPage", "HistoryPage" }) Named<FrameworkElement>(window, name).Visibility = name == page ? Visibility.Visible : Visibility.Collapsed;
        Pump(600);
    }

    /// <summary>How many pixels along the edge of a control change when a key press puts the keyboard there. Null when it goes somewhere else.</summary>
    private static int? Changed(MainWindow window, Theme theme, string name, Control on)
    {
        Keyboard.ClearFocus();
        Pump(80);
        // Trash Polka's ink follows the page for a moment, so the first picture is taken once nothing moves anymore.
        var before = Picture(window);
        for (int i = 0; i < 20; i++)
        {
            Pump(150);
            var next = Picture(window);
            bool still = Pixels(before).AsSpan().SequenceEqual(Pixels(next));
            before = next;
            if (still) break;
        }
        // WPF draws a ring only after a real key press, and a made one doesn't count. This is its own word for one.
        (typeof(KeyboardNavigation).GetProperty("AlwaysShowFocusVisual", Any) ?? throw new InvalidOperationException("FAILED: WPF has no switch for focus rings anymore.")).SetValue(null, true);
        Keyboard.Focus(on);
        Pump(80);
        if (Keyboard.FocusedElement != on) return null;
        var after = Picture(window);
        if (Environment.GetEnvironmentVariable("TITLE_TABS_OUT") is { Length: > 0 } folder)
        {
            using var file = File.Create(Path.Combine(folder, $"pane-{theme}-{name.Replace(' ', '-')}.png"));
            new PngBitmapEncoder { Frames = { BitmapFrame.Create(after) } }.Save(file);
        }
        var place = on.TransformToAncestor(window).TransformBounds(new Rect(on.RenderSize));
        int changed = 0, width = after.PixelWidth, height = after.PixelHeight;
        int[] old = Pixels(before), now = Pixels(after);
        for (int y = Math.Max(0, (int)place.Top - 4); y < Math.Min(height, place.Bottom + 4); y++)
            for (int x = Math.Max(0, (int)place.Left - 4); x < Math.Min(width, place.Right + 4); x++)
                if ((x < place.Left + 6 || x > place.Right - 6 || y < place.Top + 6 || y > place.Bottom - 6) && old[y * width + x] != now[y * width + x]) changed++;
        return changed;
    }

    private static int[] Pixels(RenderTargetBitmap picture)
    {
        int[] pixels = new int[picture.PixelWidth * picture.PixelHeight];
        picture.CopyPixels(pixels, picture.PixelWidth * 4, 0);
        return pixels;
    }

    private static RenderTargetBitmap Picture(MainWindow window)
    {
        var picture = new RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        picture.Render(window);
        return picture;
    }
}
