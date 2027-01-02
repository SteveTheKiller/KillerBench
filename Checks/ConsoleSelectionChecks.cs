using System.Windows.Controls;
using System.Windows.Media;
using KillerBench.Services;
using static BenchWindow;

/// <summary>Selected words in the raw output can be read in every theme and color, on the smoke they stand on.</summary>
internal static class ConsoleSelectionChecks
{
    internal static int Run()
    {
        using var desk = new FakeDesk();
        return BenchWindow.Run(desk, window =>
        {
            var output = Named<TextBox>(window, "EvidenceBox");
            var surface = Named<Border>(window, "ConsolePane");
            var wrong = new List<string>();
            foreach (var theme in Enum.GetValues<Theme>())
                foreach (var accent in ThemeManager.SupportsAccents(theme) ? Enum.GetValues<Accent>() : [Accent.Green])
                {
                    ThemeManager.LoadDict(theme, accent);
                    window.UpdateLayout();
                    Color smoke = ((SolidColorBrush)surface.Background).Color, fill = ((SolidColorBrush)output.SelectionBrush).Color, words = ((SolidColorBrush)output.SelectionTextBrush).Color;
                    double strength = fill.A / 255.0 * output.SelectionOpacity;
                    byte Over(byte top, byte below) => (byte)Math.Round(top * strength + below * (1 - strength));
                    double contrast = ColorContrast.Contrast(words, Color.FromRgb(Over(fill.R, smoke.R), Over(fill.G, smoke.G), Over(fill.B, smoke.B)));
                    if (contrast < 4.5) wrong.Add($"{theme} {accent} {contrast:0.00}");
                }
            Expect(wrong.Count == 0, "Selected words in the raw output can't be read: " + string.Join(", ", wrong));
        }, "Selected words in the raw output can be read in every theme and color.");
    }
}
