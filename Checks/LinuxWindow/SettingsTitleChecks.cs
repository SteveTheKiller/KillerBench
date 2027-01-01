using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.VisualTree;
using KillerBench.Services;
using static ScanChecks;

/// <summary>App Settings says its name in the title bar, beside the app's name, and the whole of it is there in every language. In 98SE the line above the
/// settings stays. Checks/SettingsTitleChecks.cs asks the same of the Windows window.</summary>
internal static class SettingsTitleChecks
{
    internal static async Task RunAsync(RealWindow real)
    {
        var (theme, locale) = (ThemeManager.Current, LocaleManager.Current);
        try
        {
            foreach (var one in new[] { Theme.Dark, Theme.SE98 })
                foreach (var language in Enum.GetValues<Locale>())
                {
                    ThemeManager.Apply(one);
                    LocaleManager.Apply(language);
                    real.Settle();
                    await ShellChecks.InDialog(real, real.Window.ShowAppSettings, dialog => { Look(real, dialog, one, language); return Task.CompletedTask; });
                }
        }
        finally { ThemeManager.Apply(theme); LocaleManager.Apply(locale); real.Settle(); }
    }

    private static void Look(RealWindow real, Window dialog, Theme theme, Locale language)
    {
        string name = $"{theme} {language}", words = (string)Application.Current!.FindResource("Str_Settings_Title")!;
        real.Settle();
        real.Shoot($"settings-{theme}-{language}", dialog);
        var body = dialog.GetVisualDescendants().OfType<Control>().First(control => control.Name == "SettingsBody");
        bool below = body.GetVisualDescendants().OfType<TextBlock>().Any(text => text.IsEffectivelyVisible && text.Text == words);
        var title = dialog.GetVisualDescendants().OfType<TextBlock>().LastOrDefault(text => text.IsEffectivelyVisible && !body.IsVisualAncestorOf(text) && (text.Text == words || text.Inlines?.OfType<Run>().Any(run => run.Text?.Contains(words) == true) == true));
        var close = dialog.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => button.IsEffectivelyVisible && !body.IsVisualAncestorOf(button));
        // A box stands at its label's first line: two lines have it where one line does.
        var boxes = body.GetVisualDescendants().OfType<CheckBox>().Where(box => box.IsEffectivelyVisible).Select(box =>
        {
            var label = box.GetVisualDescendants().OfType<TextBlock>().Last(text => text.IsEffectivelyVisible && text.Text?.Length > 1);
            var ring = box.GetVisualDescendants().OfType<Grid>().First(grid => grid.Width is 15 or 16);
            var lines = label.TextLayout.TextLines;
            double Y(Visual part, double y) => part.TranslatePoint(new Point(0, y), dialog)!.Value.Y;
            return (label.Text, Off: Y(ring, ring.Bounds.Height / 2) - Y(label, lines[0].Height / 2), Wraps: lines.Count > 1);
        }).ToArray();
        foreach (var box in boxes.Where(box => box.Wraps))
            True(Math.Abs(box.Off - boxes.Where(one => !one.Wraps).Select(one => one.Off).DefaultIfEmpty(0).Average()) <= 1.01, $"{name}: the box stands at the first line of \"{box.Text}\", not {box.Off:0.#} below it");
        dialog.Close();
        if (theme == Theme.SE98) { True(below, name + ": 98SE keeps the line above its settings"); return; }
        True(!below, name + ": the window's name isn't a line above the settings");
        True(title is not null && close is not null, name + ": the title bar has the window's name and an X");
        Rect at = Across(title!, dialog), x = Across(close!, dialog);
        // Right to left the X is on the left.
        double room = at.Left > x.Left ? at.Left - x.Right : x.Left - at.Right;
        True(room >= 4, $"{name}: the window's name ends before the X. The room between them is {room:0.#}");
    }

    private static Rect Across(Control part, Window dialog) => new Rect(part.Bounds.Size).TransformToAABB(part.TransformToVisual(dialog)!.Value);
}
