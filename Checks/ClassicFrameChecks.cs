using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KillerBench.Services;
using KillerBench.Shell;
using static BenchWindow;

/// <summary>98SE's window has the sizing frame of Windows 98 on all four sides, two lines of bevel and two of plain gray, with the title bar and the
/// page inside it. In every other theme they begin at the window's edge. Checks/LinuxWindow/FrameChecks.cs asks the same of the Linux window.</summary>
internal static class ClassicFrameChecks
{
    private const int HitTest = 0x84, Client = 1;

    internal static int Run()
    {
        using var desk = new FakeDesk { Elevated = true };
        return BenchWindow.Run(desk, window =>
        {
            foreach (var theme in Enum.GetValues<Theme>())
            {
                ThemeManager.Apply(theme);
                Pump(150);
                double inside = theme == Theme.SE98 ? 4 : ((Thickness)window.FindResource("WindowEdgeThickness")).Left;
                var bar = Place(window, "CaptionBar");
                Same(theme + ": how far the title bar stands from the window's edges", $"{inside} {inside} {inside}", $"{bar.Left:0.##} {bar.Top:0.##} {window.ActualWidth - bar.Right:0.##}");
                // The strip that drags the window ends where the title bar does, so a click on the first line of the page is the page's.
                Same(theme + ": what Windows takes the first line under the title bar for", Client.ToString(), Hit(window, new Point(window.ActualWidth / 2, bar.Bottom + 1)).ToString());
            }

            foreach (var theme in new[] { Theme.Dark, Theme.Light })
            {
                ThemeManager.Apply(theme);
                Pump(200);
                var (under, foot) = (Light(window, 22), Light(window, 4));
                Same($"{theme}: the page's shadow falls on the footer. It is {under:0.#} right under the page and {foot:0.#} at the window's foot", "True", (under < foot * 0.92).ToString());
                // The open tab in the sidebar and its page are one sheet, so the tab casts the page's shadow too. Home is open.
                var tab = Place(window, "SidebarHome");
                int below = (int)(window.ActualHeight - tab.Bottom);
                double near = Light(window, below - 2, 20, 120), far = Light(window, below - 42, 20, 120);
                Same($"{theme}: the open sidebar tab casts a shadow under it. It is {near:0.#} there and {far:0.#} further down", "True", (near < far * 0.92).ToString());
            }

            ThemeManager.Apply(Theme.SE98);
            Pump(200);
            Frame(window, "", 1);
            foreach (string overlay in new[] { "AboutOverlay", "ShortcutsOverlay", "WhatsNewOverlay" })
            {
                var card = Named<FrameworkElement>(window, overlay);
                card.Visibility = Visibility.Visible;
                Pump(50);
                var covered = Place(window, overlay);
                Same(overlay + " covers the frame too", $"0 0 {window.ActualWidth:0.##} {window.ActualHeight:0.##}", $"{covered.Left:0.##} {covered.Top:0.##} {covered.Width:0.##} {covered.Height:0.##}");
                card.Visibility = Visibility.Collapsed;
            }
            Named<FrameworkElement>(window, "AboutOverlay").Visibility = Visibility.Visible;
            Pump(200);
            Frame(window, " behind the About card", 1 - 0x88 / 255.0);
        }, "98SE's window has Windows 98's frame on all four sides, dimmed with the page behind a card, and every theme's title bar ends where the page begins.");
    }

    private static void Frame(MainWindow window, string where, double light)
    {
        var picture = new RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        picture.Render((Visual)window.Content);
        int right = picture.PixelWidth - 1, bottom = picture.PixelHeight - 1, x = picture.PixelWidth / 2, y = picture.PixelHeight / 2;
        // Windows 98's colors, from the outside in.
        int[] lit = [0xDF, 0xFF, 0xC0, 0xC0], dark = [0x00, 0x80, 0xC0, 0xC0];
        foreach (var (side, colors, at) in new (string, int[], Func<int, (int X, int Y)>)[]
        {
            ("left", lit, i => (i, y)), ("top", lit, i => (x, i)), ("right", dark, i => (right - i, y)), ("bottom", dark, i => (x, bottom - i))
        })
            Same($"The frame on the {side}{where}", string.Join(" ", colors.Select(color => Gray(color * light))), string.Join(" ", Enumerable.Range(0, 4).Select(i => Color(picture, at(i)))));
    }

    /// <summary>How light a strip is on average, over the grain: three lines, the first of them this far above the window's foot.</summary>
    private static double Light(MainWindow window, int above, int left = 350, int width = 400)
    {
        var picture = new RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        picture.Render(window);   // the sidebar's background is the window's own
        var pixels = new byte[width * 3 * 4];
        picture.CopyPixels(new Int32Rect(left, picture.PixelHeight - above - 1, width, 3), pixels, width * 4, 0);
        return Enumerable.Range(0, width * 3).Average(i => pixels[i * 4 + 1]);
    }

    private static string Gray(double level) => string.Concat(Enumerable.Repeat(((int)Math.Round(level)).ToString("X2"), 3));

    private static string Color(BitmapSource picture, (int X, int Y) at)
    {
        var pixel = new byte[4];
        picture.CopyPixels(new Int32Rect(at.X, at.Y, 1, 1), pixel, 4, 0);
        return $"{pixel[2]:X2}{pixel[1]:X2}{pixel[0]:X2}";
    }

    private static Rect Place(MainWindow window, string name)
    {
        var part = Named<FrameworkElement>(window, name);
        return part.TransformToAncestor((Visual)window.Content).TransformBounds(new Rect(part.RenderSize));
    }

    private static int Hit(MainWindow window, Point at)
    {
        var screen = window.PointToScreen(at);
        return (int)SendMessage(new WindowInteropHelper(window).Handle, HitTest, 0, ((int)screen.Y << 16) | ((int)screen.X & 0xFFFF));
    }

    [DllImport("user32.dll")]
    private static extern nint SendMessage(nint window, int message, nint wide, nint @long);
}
