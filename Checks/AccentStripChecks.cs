using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KillerBench.Controls;
using KillerBench.Services;
using KillerBench.Shell;
using KillerFamily.Accessibility;
using static BenchWindow;

/// <summary>The accents beside the themes have the raised edges of every other piece, light above and dark below, and the picked one has its ring.
/// 98SE and a Windows contrast theme draw them flat. ACCENT_STRIP_OUT names a folder for pictures.</summary>
internal static class AccentStripChecks
{
    internal static int Run()
    {
        using var desk = new FakeDesk();
        AccessibleControls.Initialize();   // as App.xaml.cs does, so a contrast theme reaches the menu
        return BenchWindow.Run(desk, window =>
        {
            foreach (var theme in new[] { Theme.Dark, Theme.Light, Theme.Black, Theme.TrashPolka, Theme.SE98 })
            {
                ThemeManager.Apply(theme);
                Look(window, theme.ToString(), raised: theme != Theme.SE98);
            }
            ThemeManager.Apply(Theme.Dark);
            HighContrastResources.Refresh(true, Brushes.Black, Brushes.White, Brushes.Navy, Brushes.White);
            try { Look(window, "Contrast", raised: false); }
            finally { HighContrastResources.Refresh(false, Brushes.Black, Brushes.White, Brushes.Navy, Brushes.White); }
        }, "the accents to pick have raised edges and the picked one its ring, and in 98SE and under a contrast theme they are flat.");
    }

    private static void Look(MainWindow window, string name, bool raised)
    {
        Invoke(window, "OnThemes", window, new RoutedEventArgs());
        Pump(500);
        var strip = Named<Grid>(window, "AccentStrip");
        var pieces = strip.Children.OfType<CutFace>().ToArray();
        Same(name + ": accents to pick", "8", pieces.Length.ToString());
        if (Environment.GetEnvironmentVariable("ACCENT_STRIP_OUT") is { Length: > 0 } folder && VisualTreeHelper.GetParent(strip) is Visual)
        {
            var all = Draw(Named<ContextMenu>(window, "ThemeFlyout"), 2);
            using var stream = File.Create(Path.Combine(folder, name + ".png"));
            new PngBitmapEncoder { Frames = { BitmapFrame.Create(all) } }.Save(stream);
        }
        int rings = 0;
        foreach (var piece in pieces)
        {
            if (piece.BorderBrush is SolidColorBrush { Color.A: > 0 }) { rings++; continue; }
            var (above, below) = Edges(piece);
            string what = $"{name}, {piece.Tag}: lighter by {above} at the top edge and darker by {below} at the bottom edge";
            // The fill itself runs from light to dark by up to about 30 over that distance.
            Expect(raised ? above > 45 && below > 45 : above < 40 && below < 40, what + (raised ? ". It has no raised edges." : ". It isn't flat."));
            if (!raised) continue;
            piece.Stands = false;
            Pump(30);
            var (still, under) = Edges(piece);
            Expect(still < above && under < below, what + $", and {still} and {under} without them. The check sees no difference.");
            piece.Stands = true;
        }
        Same(name + ": accents with the ring", "1", rings.ToString());
        Invoke(window, "OnThemes", window, new RoutedEventArgs());
        Pump(300);
        // The flags beside the languages have the same edges (the kit's PickFace), so they are in the pictures too.
        if (Environment.GetEnvironmentVariable("ACCENT_STRIP_OUT") is not { Length: > 0 } pictures) return;
        Invoke(window, "OnLanguages", window, new RoutedEventArgs());
        Pump(500);
        using (var stream = File.Create(Path.Combine(pictures, name + "-languages.png")))
            new PngBitmapEncoder { Frames = { BitmapFrame.Create(Draw(Named<Button>(window, "LangButton").ContextMenu, 2)) } }.Save(stream);
        Invoke(window, "OnLanguages", window, new RoutedEventArgs());
        Pump(300);
    }

    /// <summary>How much lighter the first pixels in the middle column are than the fill a little below them, and how much darker the last ones.</summary>
    private static (int Above, int Below) Edges(FrameworkElement piece)
    {
        const int fine = 4;   // the cut edges aren't level, so the line of one pixel is mixed with what is behind the piece
        var picture = Draw(piece, fine);
        int x = picture.PixelWidth / 2, height = picture.PixelHeight;
        var pixels = new byte[height * 4];
        picture.CopyPixels(new Int32Rect(x, 0, 1, height), pixels, 4, 0);
        int[] solid = [.. Enumerable.Range(0, height).Where(y => pixels[y * 4 + 3] == 255).Select(y => pixels[y * 4] + pixels[y * 4 + 1] + pixels[y * 4 + 2])];
        return (solid.Take(3 * fine).Max() - solid[6 * fine], solid[^(6 * fine)] - solid[^(3 * fine)..].Min());
    }

    private static RenderTargetBitmap Draw(FrameworkElement what, double scale)
    {
        // With room around it: a cut piece reaches a little past its own box.
        const double room = 4;
        double width = what.ActualWidth + 2 * room, height = what.ActualHeight + 2 * room;
        var at = VisualTreeHelper.GetOffset(what);   // a brush counts from the parent
        var drawing = new DrawingVisual();
        using (var on = drawing.RenderOpen()) on.DrawRectangle(new VisualBrush(what) { Stretch = Stretch.None, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(at.X - room, at.Y - room, width, height) }, null, new Rect(0, 0, width, height));
        var picture = new RenderTargetBitmap((int)Math.Ceiling(width * scale), (int)Math.Ceiling(height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        picture.Render(drawing);
        return picture;
    }
}
