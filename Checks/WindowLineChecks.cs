using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KillerBench.Services;
using KillerBench.Shell;
using KillerFamily.Accessibility;
using static BenchWindow;

/// <summary>A thin line in the theme's own color goes all around the window, on its outermost pixels, and nothing inside moves for it. 98SE has
/// Windows 98's frame instead, and a Windows contrast theme and a maximized window have no such line. WINDOW_LINE_OUT names a folder for pictures.
/// Checks/LinuxWindow/FrameChecks.cs asks the same of the Linux window.</summary>
internal static class WindowLineChecks
{
    internal static int Run()
    {
        using var desk = new FakeDesk { Elevated = true };
        AccessibleControls.Initialize();   // as App.xaml.cs does, so a contrast theme reaches the window
        return BenchWindow.Run(desk, window =>
        {
            // The window opens in the screen's corner, where it counts as snapped. Here it stands free.
            (window.Left, window.Top) = (window.Left + 60, window.Top + 40);
            Pump(200);
            Same("The window stands free", "False", KillerBench.Controls.DwmChrome.IsSnapped(window, out _).ToString());
            foreach (double display in new[] { 1.0, 1.25, 1.5 })
            {
                VisualTreeHelper.SetRootDpi(window, new DpiScale(display, display));
                foreach (var theme in Enum.GetValues<Theme>().Where(theme => theme != Theme.SE98))
                {
                    ThemeManager.Apply(theme);
                    Again(window);
                    Pump(200);
                    Lined(window, display, $"{theme} at {display:P0}");
                    Save(window, display, $"{theme}-{display * 100:0}");
                }
            }
            VisualTreeHelper.SetRootDpi(window, new DpiScale(1, 1));
            ThemeManager.Apply(Theme.Dark);
            Again(window);
            Pump(200);

            HighContrastResources.Refresh(true, Brushes.Black, Brushes.White, Brushes.Navy, Brushes.White);
            try
            {
                Pump(200);
                Same("The line under a Windows contrast theme", "none", Line(window));
                ThemeManager.Apply(Theme.Light);
                Pump(200);
                Same("The line after another theme was picked under a contrast theme", "none", Line(window));
                ThemeManager.Apply(Theme.Dark);
            }
            finally { HighContrastResources.Refresh(false, Brushes.Black, Brushes.White, Brushes.Navy, Brushes.White); }
            Pump(200);
            Lined(window, 1, "Dark after the contrast theme");

            window.WindowState = WindowState.Maximized;
            Pump(300);
            Same("The line of a maximized window", "none", Line(window));
            window.WindowState = WindowState.Normal;
            Pump(300);
            Lined(window, 1, "Dark after it was maximized");
        }, "a thin line in the theme's color goes all around the window at 100%, 125% and 150%, and not when it is maximized or under a contrast theme.");
    }

    private static string Line(MainWindow window) => Named<Border>(window, "WindowEdgeBorder").BorderBrush is SolidColorBrush { Color.A: > 0 } brush ? brush.Color.ToString() : "none";

    /// <summary>Every pixel of the line, on all four sides, has the theme's color. A line that isn't on whole pixels has a mixed one.</summary>
    private static void Lined(MainWindow window, double display, string when)
    {
        var picture = Picture(window, display);
        int width = picture.PixelWidth, height = picture.PixelHeight, thick = Math.Max(1, (int)Math.Round(display));
        var pixels = new byte[width * height * 4];
        picture.CopyPixels(pixels, width * 4, 0);
        var wanted = ((SolidColorBrush)window.FindResource("AppBorderBrush")).Color;
        int wrong = 0;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                if (x >= thick && x < width - thick && y >= thick && y < height - thick) { x = width - thick - 1; continue; }
                int i = (y * width + x) * 4;
                // The soft shadow of the page and its tab ends on the line and takes a trace of its lightness, 10 of 255 at most.
                if (Math.Abs(pixels[i] - wanted.B) > 12 || Math.Abs(pixels[i + 1] - wanted.G) > 12 || Math.Abs(pixels[i + 2] - wanted.R) > 12) wrong++;
            }
        Same($"{when}: pixels of the line that don't have its color, {wanted}", "0", wrong.ToString());
        var root = Named<FrameworkElement>(window, "RootGrid");
        var place = root.TransformToAncestor(window).TransformBounds(new Rect(root.RenderSize));
        double line = thick / display;
        Same($"{when}: how far the page stands from the window's edges", $"{line:0.##} {line:0.##} {line:0.##} {line:0.##}",
            $"{place.Left:0.##} {place.Top:0.##} {window.ActualWidth - place.Right:0.##} {window.ActualHeight - place.Bottom:0.##}");
    }

    private static RenderTargetBitmap Picture(MainWindow window, double display)
    {
        var picture = new RenderTargetBitmap((int)Math.Round(window.ActualWidth * display), (int)Math.Round(window.ActualHeight * display), 96 * display, 96 * display, PixelFormats.Pbgra32);
        picture.Render(window);
        return picture;
    }

    private static void Save(MainWindow window, double display, string name)
    {
        if (Environment.GetEnvironmentVariable("WINDOW_LINE_OUT") is not { Length: > 0 } folder) return;
        var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(Picture(window, display)) } };
        using var stream = File.Create(Path.Combine(folder, name + ".png"));
        png.Save(stream);
    }

    private static void Again(DependencyObject at)
    {
        if (at is UIElement element) { element.InvalidateMeasure(); element.InvalidateArrange(); }
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(at); index++) Again(VisualTreeHelper.GetChild(at, index));
    }
}
