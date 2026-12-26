using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using KillerBench.Services;
using SkiaSharp;
using static ScanChecks;

/// <summary>98SE's window has the sizing frame of Windows 98 on all four sides, two lines of bevel and two of plain gray, with the title bar and the
/// page inside it. In every other theme they begin at the window's edge. Checks/ClassicFrameChecks.cs asks the same of the Windows window.</summary>
internal static class FrameChecks
{
    internal static Task RunAsync(RealWindow real)
    {
        // As on Windows, a window that opens keeps a tenth of a small screen free. On Wayland that room is where the desktop's own bar is.
        foreach (var (screen, wanted, least, opens) in new[] { (1080.0, 793.0, 500.0, 793.0), (800, 793, 500, 720), (500, 793, 500, 500), (1280, 940, 800, 940), (1000, 940, 800, 900) })
            Same(opens, Math.Round(KillerBench.Shell.MainWindow.OpeningLength(wanted, least, screen), 3), $"a side of {wanted} on a screen of {screen}");
        var before = ThemeManager.Current;
        try
        {
            foreach (var theme in Enum.GetValues<Theme>())
            {
                ThemeManager.Apply(theme);
                real.Settle();
                double inside = theme == Theme.SE98 ? 4 : 1;
                var bar = Place(real, "CaptionBar");
                Same((inside, inside, inside), (bar.Left, bar.Top, real.Window.Bounds.Width - bar.Right), theme + ": how far the title bar stands from the window's edges");
            }

            ThemeManager.Apply(Theme.SE98);
            real.Settle();
            Frame(real, "", 1);
            real.Shoot("frame");
            foreach (string overlay in new[] { "AboutOverlay", "ShortcutsOverlay", "WhatsNewOverlay" })
            {
                var card = real.Named<Control>(overlay);
                card.IsVisible = true;
                real.Settle();
                Same(new Rect(real.Window.Bounds.Size), Place(real, overlay), overlay + " covers the frame too");
                card.IsVisible = false;
            }
            var about = real.Named<Control>("AboutOverlay");
            about.IsVisible = true;
            real.Settle();
            Frame(real, " behind the About card", 1 - 0x88 / 255.0);
            real.Shoot("frame-about");
            about.IsVisible = false;
        }
        finally
        {
            ThemeManager.Apply(before);
            real.Settle();
        }
        return Task.CompletedTask;
    }

    private static void Frame(RealWindow real, string where, double light)
    {
        using var stream = new MemoryStream();
        (real.Window.CaptureRenderedFrame() ?? throw new Exception("The window wasn't drawn.")).Save(stream, PngBitmapEncoderOptions.Default);
        stream.Position = 0;
        using var picture = SKBitmap.Decode(stream);
        int right = picture.Width - 1, bottom = picture.Height - 1, x = picture.Width / 2, y = picture.Height / 2;
        // Windows 98's colors, from the outside in.
        int[] lit = [0xDF, 0xFF, 0xC0, 0xC0], dark = [0x00, 0x80, 0xC0, 0xC0];
        foreach (var (side, colors, at) in new (string, int[], Func<int, SKColor>)[]
        {
            ("left", lit, i => picture.GetPixel(i, y)), ("top", lit, i => picture.GetPixel(x, i)),
            ("right", dark, i => picture.GetPixel(right - i, y)), ("bottom", dark, i => picture.GetPixel(x, bottom - i))
        })
            for (int i = 0; i < 4; i++)
            {
                var shown = at(i);
                int want = (int)Math.Round(colors[i] * light);
                // The two systems round a half-dimmed gray one step apart.
                True(new[] { shown.Red, shown.Green, shown.Blue }.All(part => Math.Abs(part - want) <= 1), $"line {i + 1} of the frame on the {side}{where} is gray {want}, and is {shown}");
            }
    }

    private static Rect Place(RealWindow real, string name)
    {
        var part = real.Named<Control>(name);
        return new Rect(part.TranslatePoint(default, real.Window) ?? throw new Exception(name + " has no place in its window."), part.Bounds.Size);
    }
}
