using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KillerBench.Controls;
using KillerBench.Services;
using static BenchWindow;

/// <summary>Saved settings of the themes that became Bruised and Delirium, and the eight colors of both in the theme menu. With BRUISED_OUT set,
/// pictures of the menu and of Delirium's window go there.</summary>
internal static class BruisedThemeChecks
{
    internal static int Run()
    {
        using var desk = new FakeDesk();
        return BenchWindow.Run(desk, window =>
        {
            SavedThemeSteps.Run(() => Hex(window.FindResource("BackgroundBrush") is GradientBrush across ? across.GradientStops[^1].Color : ((SolidColorBrush)window.FindResource("BackgroundBrush")).Color), Same);
            Same("The order of the theme menu", "Dark Light Black SE98 TrashPolka Exposure Bruised Mourning Delirium Sepulchre Decay",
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
            Save(menu, "bruised-menu-windows");

            // Delirium's windows go from one color to another, and a swatch shows both.
            Named<RadioButton>(window, "ThemeDeliriumRadio").IsChecked = true;
            Pump(1500);
            Same("Delirium's eight colors", SavedThemeSteps.DeliriumSwatches, string.Join(" ", Enumerable.Range(0, 8)
                .Select(i => ((GradientBrush)Named<CutFace>(window, "AccentStripDot" + i).Background).GradientStops).Select(both => Hex(both[0].Color) + "-" + Hex(both[^1].Color))));
            Save(menu, "delirium-menu-windows");
            menu.IsOpen = false;
            Pump(500);
            foreach (var color in Enum.GetValues<Accent>())
            {
                ThemeManager.ApplyAccent(Theme.Delirium, color);
                Pump(700);
                Save(window, "delirium-" + color);
            }
        }, "Every old theme name opens as its color of Bruised or Delirium, and the theme menu shows the eight colors of both.");
    }

    private static void Save(FrameworkElement what, string name)
    {
        if (Environment.GetEnvironmentVariable("BRUISED_OUT") is not { Length: > 0 } folder) return;
        var picture = new RenderTargetBitmap((int)what.ActualWidth * 2, (int)what.ActualHeight * 2, 192, 192, PixelFormats.Pbgra32);
        picture.Render(what);
        var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } };
        using var to = File.Create(Path.Combine(folder, name + ".png"));
        png.Save(to);
    }

    private static string Hex(Color color) => $"{color.R:X2}{color.G:X2}{color.B:X2}";
}
