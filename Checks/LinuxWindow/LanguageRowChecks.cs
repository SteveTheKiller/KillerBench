using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.VisualTree;
using KillerBench.Services;
using static ScanChecks;

/// <summary>The language menu's rows have no circle, the picked one is filled, and a pick moves the fill. 98SE keeps the circles.
/// Checks/LanguageRowChecks.cs asks the same of the Windows window.</summary>
internal static class LanguageRowChecks
{
    internal static async Task RunAsync(RealWindow real)
    {
        var (theme, locale) = (ThemeManager.Current, LocaleManager.Current);
        var menu = real.Named<Button>("LangButton").ContextMenu!;
        try
        {
            foreach (var one in new[] { Theme.Dark, Theme.Light, Theme.SE98 })
            {
                ThemeManager.Apply(one);
                LocaleManager.Apply(Locale.EnUS);
                real.Settle();
                real.Press(Key.J, RawInputModifiers.Alt | RawInputModifiers.Shift);
                await real.Until(() => menu.IsOpen && menu.Bounds.Height > 50, one + ": the menu opens");
                await Task.Delay(500);
                real.Settle();
                var rows = menu.GetVisualDescendants().OfType<RadioButton>().ToArray();
                True(rows.Length == 30, $"{one}: the menu has 30 languages. It has {rows.Length}");
                Look(rows, one, "en-US");
                rows.Single(row => Code(row).Text == "de-DE").IsChecked = true;
                await Task.Delay(300);
                real.Settle();
                Look(rows, one, "de-DE");
                real.Shoot("language-row-" + one, menu);
                menu.Close();
                real.Settle();
            }
        }
        finally { menu.Close(); ThemeManager.Apply(theme); LocaleManager.Apply(locale); real.Settle(); }
    }

    private static TextBlock Code(RadioButton row) => ((Grid)row.Content!).Children.OfType<TextBlock>().Last();

    private static void Look(RadioButton[] rows, Theme theme, string picked)
    {
        bool classic = theme == Theme.SE98;
        var quiet = Code(rows.First(row => Code(row).Text != picked)).Foreground?.ToString();
        foreach (var row in rows)
        {
            string name = $"{theme} {Code(row).Text} with {picked} picked";
            bool used = Code(row).Text == picked;
            True(row.IsChecked == used, name + ": only the picked row is checked");
            True(row.GetVisualDescendants().OfType<Ellipse>().Any(circle => circle.IsEffectivelyVisible) == classic, name + (classic ? ": 98SE keeps the circle" : ": there is no circle"));
            True(row.GetVisualDescendants().OfType<KillerBench.Controls.CutFace>().Any(face => face.CutFill is not null) == used, name + ": only the picked row is filled");
            if (!classic) True(Code(row).Foreground?.ToString() == quiet != used, name + ": the picked row's code has a color of its own");
        }
    }
}
