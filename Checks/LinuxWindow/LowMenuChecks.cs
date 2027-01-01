using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using KillerBench.Services;
using static ScanChecks;

/// <summary>In a window too low for the whole theme or language menu, the menu scrolls. It opens with the row in use in sight, the arrow keys bring
/// their row into sight, and the wheel reaches the last row. Checks/LowMenuChecks.cs asks the same of the Windows window.</summary>
internal static class LowMenuChecks
{
    internal static async Task RunAsync(RealWindow real)
    {
        var (theme, locale, width, height) = (ThemeManager.Current, LocaleManager.Current, real.Window.Width, real.Window.Height);
        var last = Enum.Parse<Theme>((string)real.Named<Button>("ThemeButton").ContextMenu!.Items.OfType<Control>().SelectMany(Within).OfType<RadioButton>().Last().Tag!);
        try
        {
            foreach (var (one, language) in new[] { (Theme.Dark, Locale.EnUS), (last, Locale.EnUS), (Theme.Light, Locale.Ar), (Theme.SE98, Locale.HeIL), (Theme.Dark, Locale.ZhTW), (Theme.Dark, Locale.KkKZ) })
            {
                ThemeManager.Apply(one);
                LocaleManager.Apply(language);
                (real.Window.Width, real.Window.Height) = (real.Window.MinWidth, real.Window.MinHeight);
                real.Settle();
                await Low(real, "ThemeButton", Key.K, $"ThemeButton {one} {language}");
                await Low(real, "LangButton", Key.J, $"LangButton {one} {language}");
            }
        }
        finally
        {
            ThemeManager.Apply(theme);
            LocaleManager.Apply(locale);
            (real.Window.Width, real.Window.Height) = (width, height);
            real.Settle();
        }
    }

    private static IEnumerable<Control> Within(Control part) => part is Panel panel ? panel.Children.SelectMany(Within).Prepend(part) : part is Decorator { Child: { } child } ? Within(child).Prepend(part) : [part];

    private static async Task Low(RealWindow real, string button, Key key, string name)
    {
        var menu = real.Named<Button>(button).ContextMenu!;
        real.Press(key, RawInputModifiers.Alt | RawInputModifiers.Shift);
        await real.Until(() => menu.IsOpen && menu.Bounds.Height > 50, name);
        await Task.Delay(500);
        real.Settle();
        try
        {
            var top = TopLevel.GetTopLevel(menu)!;
            Rect On(Visual part) => new Rect(part.Bounds.Size).TransformToAABB(part.TransformToVisual(top)!.Value);
            var card = menu.GetVisualDescendants().OfType<Border>().First(border => border.Bounds.Width > 100);
            bool InSight(Visual row) => On(row).Top >= On(card).Top - 1 && On(row).Bottom <= On(card).Bottom + 1;
            string Where(Visual row) => $"It is at {On(row).Top:0} to {On(row).Bottom:0}, the menu at {On(card).Top:0} to {On(card).Bottom:0}.";
            var rows = menu.GetVisualDescendants().OfType<ToggleButton>().Where(row => row is RadioButton or CheckBox).ToArray();
            real.Shoot("low-" + name.Replace(' ', '-'), menu);
            if ((ThemeManager.Current == Theme.SE98 || button == "LangButton") && rows.All(InSight))
            {
                // 98SE's rows are lower and the languages stand in columns, so the whole menu can have room.
                True(!menu.GetVisualDescendants().OfType<ScrollBar>().Any(one => one.IsEffectivelyVisible && one.Bounds.Height > one.Bounds.Width), name + ": no bar where everything has room");
                return;
            }
            True(rows.Length > 10 && rows.Any(row => !InSight(row)), name + ": the window is low enough for the check");
            var used = rows.OfType<RadioButton>().Single(row => row.IsChecked == true);
            True(InSight(used), $"{name}: the row in use is in sight. {Where(used)}");
            var bar = menu.GetVisualDescendants().OfType<ScrollBar>().FirstOrDefault(bar => bar.IsEffectivelyVisible && bar.Bounds.Height > bar.Bounds.Width);
            True(bar is not null, name + ": the menu has a bar");
            True(On(bar!).Center.X < On(card).Center.X == LocaleManager.Current is Locale.Ar or Locale.HeIL, name + ": the bar is on the side where a line ends");

            var seen = new HashSet<Control>();
            for (int i = 0; i < 60; i++)
            {
                var arrow = i < 25 ? Key.Down : Key.Up;
                top.KeyPress(arrow, RawInputModifiers.None, PhysicalKey.None, null);
                top.KeyRelease(arrow, RawInputModifiers.None, PhysicalKey.None, null);
                real.Settle();
                await Task.Delay(20);
                if (top.FocusManager?.GetFocusedElement() is not Control row || !rows.Contains(row)) continue;
                seen.Add(row);
                True(InSight(row), $"{name}: the row the arrow keys reach is in sight. {Where(row)}");
            }
            True(seen.Count >= 14, $"{name}: the arrow keys go through the rows. They reached {seen.Count}");

            var spot = On(card).Center;
            for (int i = 0; i < 15; i++) { top.MouseWheel(spot, new Vector(0, -1)); real.Settle(); }
            await Task.Delay(400);
            real.Settle();
            True(rows.Max(row => On(row).Bottom) <= On(card).Bottom + 1, $"{name}: the wheel reaches the last row. {Where(rows.MaxBy(row => On(row).Bottom)!)}");
        }
        finally
        {
            menu.Close();
            await real.Until(() => !menu.IsOpen, name + " to close");
        }
    }
}
