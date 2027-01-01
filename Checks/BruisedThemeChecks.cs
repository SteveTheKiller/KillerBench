using System.IO;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KillerBench.Controls;
using KillerBench.Services;
using static BenchWindow;

/// <summary>Saved settings of the three themes that became Bruised, and its eight colors in the theme menu. With BRUISED_OUT set, a picture of
/// the menu goes there.</summary>
internal static class BruisedThemeChecks
{
    internal static int Run()
    {
        using var desk = new FakeDesk();
        return BenchWindow.Run(desk, window =>
        {
            SavedThemeSteps.Run(() => Hex(window.FindResource("BackgroundBrush") is GradientBrush across ? across.GradientStops[^1].Color : ((SolidColorBrush)window.FindResource("BackgroundBrush")).Color), Same);
            Same("The order of the theme menu", "Dark Light Black SE98 TrashPolka Exposure Bruised Mourning Sepulchre Ectoplasm Decay Malaise Delirium",
                string.Join(" ", Named<StackPanel>(window, "ThemeSubmenu").Children.OfType<RadioButton>().Select(row => row.Tag)));

            ThemeManager.Apply(Theme.Dark);
            Invoke(window, "ThemeMenuKey");
            Pump(500);
            Named<RadioButton>(window, "ThemeBruisedRadio").IsChecked = true;
            Pump(1500);
            Same("The theme after the pick", "Bruised", ThemeManager.Current.ToString());
            Same("The eight colors", "CC1A2B E3701D EDD22E 138A42 1A8888 1A7DB0 991FE8 C63288", string.Join(" ", Enumerable.Range(0, 8)
                .Select(i => Hex(((GradientBrush)Named<CutFace>(window, "AccentStripDot" + i).Background).GradientStops[0].Color))));
            var menu = Named<Button>(window, "ThemeButton").ContextMenu;
            if (Environment.GetEnvironmentVariable("BRUISED_OUT") is { Length: > 0 } folder)
            {
                var picture = new RenderTargetBitmap((int)menu.ActualWidth * 2, (int)menu.ActualHeight * 2, 192, 192, PixelFormats.Pbgra32);
                picture.Render(menu);
                var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } };
                using var to = File.Create(Path.Combine(folder, "bruised-menu-windows.png"));
                png.Save(to);
            }
            menu.IsOpen = false;
        }, "Blood, Greed and Cyanotic open as Bruised in their own color, and the theme menu shows all eight.");
    }

    private static string Hex(Color color) => $"{color.R:X2}{color.G:X2}{color.B:X2}";
}
