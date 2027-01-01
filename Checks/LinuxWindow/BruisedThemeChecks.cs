using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using KillerBench.Services;
using static ScanChecks;

/// <summary>Saved settings of the themes that became Bruised and Delirium, and the eight colors of both in the theme menu. Checks/BruisedThemeChecks.cs asks the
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
        menu.GetVisualDescendants().OfType<RadioButton>().Single(one => one.Tag as string == "Delirium").IsChecked = true;
        await Task.Delay(3000);
        real.Settle();
        string both = string.Join(" ", Enumerable.Range(0, 8).Select(i => ((IGradientBrush)menu.GetVisualDescendants()
            .OfType<KillerBench.Controls.CutFace>().Single(dot => dot.Name == "AccentStripDot" + i).Background!).GradientStops).Select(stops => Hex(stops[0].Color) + "-" + Hex(stops[^1].Color)));
        True(both == SavedThemeSteps.DeliriumSwatches, "Delirium's eight colors are " + both);
        real.Shoot("delirium-menu", menu);
        foreach (var color in new[] { Accent.Teal, Accent.Purple, Accent.Blue })
        {
            ThemeManager.ApplyAccent(Theme.Delirium, color);
            await Task.Delay(1000);
            real.Shoot("delirium-" + color);
        }
        ThemeManager.Apply(Theme.Bruised);
        menu.Close();
        await Task.Delay(1000);
        real.Shoot("bruised-home");
        ThemeManager.Apply(Theme.Sepulchre);
        ThemeManager.ApplyAccent(Theme.Sepulchre, Accent.Yellow);
        await Task.Delay(1000);
        real.Shoot("sepulchre-yellow-home");
        // Seven of Mourning's colors have a light window with dark words and dark panes with white ones, and every pane has to know that it is one.
        ThemeManager.Apply(Theme.Mourning);
        foreach (var color in Enum.GetValues<Accent>())
        {
            ThemeManager.ApplyAccent(Theme.Mourning, color);
            real.Settle();
            True(Words(real.Named<Control>("CategoryList")) == (color == Accent.Purple ? "light" : "dark"), $"The sidebar's words in Mourning {color} are {Words(real.Named<Control>("CategoryList"))}");
            foreach (string pane in new[] { "ReportContent", "ActivityLog", "AboutInfoGrid", "WhatsNewNotes", "HistoryPage", "OverviewPage" })
            {
                var on = real.Window.FindControl<Control>(pane)!;
                True(Words(on) == "light", $"{pane} has white words in Mourning {color}");
                string own = Hex(((ISolidColorBrush)on.FindResource("PaneBrush")!).Color);
                True(own == Panes[color], $"{pane} in Mourning {color} is {Panes[color]}, and not {own}");
            }
        }
        ThemeManager.ApplyAccent(Theme.Mourning, Accent.Teal);
        await Task.Delay(1000);
        real.Shoot("mourning-teal-home");
        real.Click(real.Named<ListBox>("CategoryList").ContainerFromIndex(1)!);
        await Task.Delay(1000);
        real.Shoot("mourning-teal-area");
    }

    private static readonly Dictionary<Accent, string> Panes = new()
    {
        [Accent.Purple] = "5F5C66", [Accent.Red] = "5E5455", [Accent.Orange] = "5D544F", [Accent.Yellow] = "58564E",
        [Accent.Green] = "525851", [Accent.Teal] = "4E5856", [Accent.Blue] = "50575D", [Accent.Magenta] = "5C545B"
    };
    private static string Words(Control on) => on.FindResource("TextBrush") is ISolidColorBrush { Color: { R: > 200, G: > 200, B: > 200 } } ? "light" : "dark";

    private static string Hex(Color color) => $"{color.R:X2}{color.G:X2}{color.B:X2}";
}
