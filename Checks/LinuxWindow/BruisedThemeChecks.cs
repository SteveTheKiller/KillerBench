using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using KillerBench.Services;
using static ScanChecks;

/// <summary>Saved settings of the three themes that became Bruised, and its eight colors in the theme menu. Checks/BruisedThemeChecks.cs asks the
/// same of the Windows window.</summary>
internal static class BruisedThemeChecks
{
    internal static async Task RunAsync(RealWindow real)
    {
        SavedThemeSteps.Run(() => Hex(real.Window.FindResource("BackgroundBrush") is IGradientBrush across ? across.GradientStops[^1].Color : ((ISolidColorBrush)real.Window.FindResource("BackgroundBrush")!).Color),
            (what, expected, actual) => True(expected == actual, $"{what}: {expected}, and not {actual}"));

        ThemeManager.Apply(Theme.Dark);
        real.Settle();
        var menu = real.Named<Button>("ThemeButton").ContextMenu!;
        real.Press(Key.K, RawInputModifiers.Alt | RawInputModifiers.Shift);
        await real.Until(() => menu.IsOpen && menu.Bounds.Height > 50, "the theme menu opens");
        await Task.Delay(500);
        real.Settle();
        menu.GetVisualDescendants().OfType<RadioButton>().Single(one => one.Tag as string == "Bruised").IsChecked = true;
        await Task.Delay(3000);
        real.Settle();
        True(ThemeManager.Current == Theme.Bruised, "The pick turns Bruised on. The theme is " + ThemeManager.Current);
        string colors = string.Join(" ", Enumerable.Range(0, 8).Select(i => Hex(((IGradientBrush)menu.GetVisualDescendants()
            .OfType<KillerBench.Controls.CutFace>().Single(dot => dot.Name == "AccentStripDot" + i).Background!).GradientStops[0].Color)));
        True(colors == "CC1A2B E3701D EDD22E 138A42 1A8888 1A7DB0 991FE8 C63288", "The eight colors are " + colors);
        real.Shoot("bruised-menu", menu);
        menu.Close();
        await Task.Delay(1000);
        real.Shoot("bruised-home");
        ThemeManager.Apply(Theme.Sepulchre);
        ThemeManager.ApplyAccent(Theme.Sepulchre, Accent.Yellow);
        await Task.Delay(1000);
        real.Shoot("sepulchre-yellow-home");
    }

    private static string Hex(Color color) => $"{color.R:X2}{color.G:X2}{color.B:X2}";
}
