using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KillerBench.Controls;
using KillerBench.Services;
using KillerBench.Shell;
using static BenchWindow;

/// <summary>The window with animations on, as people have it. Every other check runs with them off.</summary>
internal static class AnimationChecks
{
    internal static int Run()
    {
        Anim.Enabled = true;
        using var desk = new FakeDesk();
        var closed = false;
        var opening = new List<double>();
        void Opening(object? sender, EventArgs e)
        {
            if (Application.Current?.Windows.OfType<MainWindow>().FirstOrDefault() is { } window) opening.Add(Named<Grid>(window, "RootGrid").Opacity);
        }
        CompositionTarget.Rendering += Opening;
        try
        {
            return BenchWindow.Run(desk, window =>
            {
                CompositionTarget.Rendering -= Opening;
                Expect(opening.Count > 0 && opening[0] < 0.5, "The window isn't there in full before it fades in. It began at " + string.Join(", ", opening.Take(5)));
                Expect(opening.Any(opacity => opacity is > 0 and < 1), "The window fades in.");
                Expect(Named<Grid>(window, "RootGrid").Opacity == 1, "The window is there in full after it faded in.");
                Log(window);
                Look(window);
                window.Closed += (_, _) => closed = true;
                window.Close();
                Expect(!closed, "The window fades before it closes.");
                for (int i = 0; i < 40 && !closed; i++) Pump(50);
                Expect(closed, "The window closes after it faded.");
            }, "With animations on, the window, the activity log and a new look move and end where they belong.");
        }
        finally { Anim.Enabled = false; }
    }

    private static void Log(MainWindow window)
    {
        var log = Named<Border>(window, "ActivityPanel");
        var button = Named<Button>(window, "ActivityButton");
        var (history, rail) = (Named<FrameworkElement>(window, "SidebarHistory"), Named<FrameworkElement>(window, "SidebarRail"));
        // The fourth turn clicks twice, so the second click comes while the log is still on its way out.
        foreach (var (clicks, open) in new[] { (1, true), (1, false), (1, true), (2, true), (1, false) })
        {
            var heights = new List<double>();
            double over = double.MinValue;
            void Note(object? sender, EventArgs e)
            {
                over = Math.Max(over, history.TranslatePoint(new Point(0, history.ActualHeight), window).Y - rail.TranslatePoint(new Point(), window).Y);
                if (log.Visibility == Visibility.Visible) heights.Add(log.ActualHeight);
            }
            CompositionTarget.Rendering += Note;
            string turn = "The log after " + clicks + " clicks, " + (open ? "open: " : "closed: ");
            for (int i = 0; i < clicks; i++)
            {
                if (i > 0) Expect(log.Visibility == Visibility.Visible && button.Tag is null, turn + "it is still on its way out at the next click.");
                Click(button);
                Pump(120);
            }
            if (open && clicks == 1) Draw(window, "log-moving");
            Pump(600);
            CompositionTarget.Rendering -= Note;
            // This desktop only draws five times a second, so a turn that changes its mind can end between two pictures.
            if (clicks == 1) Expect(heights.Any(height => height is > 0 and < 124), turn + "it moves. Heights " + string.Join(", ", heights.Select(height => height.ToString("0"))));
            Expect(over <= 0, turn + "History's tab stays clear of the app buttons. It reached " + over + " into them.");
            Expect(log.Visibility == (open ? Visibility.Visible : Visibility.Collapsed), turn + "it is " + log.Visibility);
            if (open) Expect(log.ActualHeight == 124 && !log.ClipToBounds, turn + "its height is " + log.ActualHeight + ", clipped " + log.ClipToBounds);
            if (open) Draw(window, "log-open");
        }
    }

    private static void Look(MainWindow window)
    {
        var page = (FrameworkElement)window.Content;
        var layer = AdornerLayer.GetAdornerLayer(page) ?? throw new InvalidOperationException("FAILED: nothing can lie over the page, so a new look can't fade in.");
        int Pictures() => layer.GetAdorners(page)?.Length ?? 0;
        int before = Pictures();
        Fades("the Light theme", () => Invoke(window, "OnThemeSelected", new RadioButton { Tag = nameof(Theme.Light) }, new RoutedEventArgs()));
        Expect(ThemeManager.Current == Theme.Light, "The theme is " + ThemeManager.Current);
        Fades("the blue accent", () => Invoke(window, "OnAccentSelected", new Border { Tag = Accent.Blue },
            new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent }));
        Expect(ThemeManager.AccentChoiceFor(Theme.Light) == Accent.Blue, "The accent is " + ThemeManager.AccentChoiceFor(Theme.Light));
        Draw(window, "look-new");

        void Fades(string what, Action pick)
        {
            pick();
            Expect(Pictures() == before + 1, "The old look fades into " + what + ".");
            Pump(900);
            Expect(Pictures() == before, "Nothing of the old look is left over " + what + ".");
        }
    }

    private static void Draw(MainWindow window, string name)
    {
        if (Environment.GetEnvironmentVariable("KILLERBENCH_SCREENSHOT_OUTPUT") is not { Length: > 0 } folder) return;
        var picture = new RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        picture.Render(window);
        var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } };
        using var file = File.Create(Path.Combine(folder, "anim-" + name + ".png"));
        png.Save(file);
    }
}
