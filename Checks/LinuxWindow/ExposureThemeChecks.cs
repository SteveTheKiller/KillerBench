using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using KillerBench.Services;
using static ScanChecks;

/// <summary>A pick in the theme menu turns Exposure on, with its film and its accents. Checks/ExposureThemeChecks.cs asks the same of the
/// Windows window.</summary>
internal static class ExposureThemeChecks
{
    internal static async Task RunAsync(RealWindow real)
    {
        var theme = ThemeManager.Current;
        var menu = real.Named<Button>("ThemeButton").ContextMenu!;
        try
        {
            ThemeManager.Apply(Theme.Dark);
            real.Settle();
            real.Press(Key.K, RawInputModifiers.Alt | RawInputModifiers.Shift);
            await real.Until(() => menu.IsOpen && menu.Bounds.Height > 50, "the theme menu opens");
            await Task.Delay(500);
            real.Settle();
            var row = menu.GetVisualDescendants().OfType<RadioButton>().Single(one => one.Tag as string == "Exposure");
            row.IsChecked = true;
            await Task.Delay(3000);
            real.Settle();
            True(ThemeManager.Current == Theme.Exposure, "The pick turns Exposure on. The theme is " + ThemeManager.Current);
            True(real.Window.FindResource("ThemeMotif") is true, "Exposure draws its film");
            double strip = menu.GetVisualDescendants().OfType<Grid>().Single(one => one.Name == "AccentStripHost").Bounds.Width;
            True(strip == 35, "Exposure has accents to choose. Their room is " + strip);
            string rust = real.Window.FindResource("PrimaryBrush")!.ToString()!;
            foreach (var accent in Enum.GetValues<Accent>().Where(one => one != Accent.Orange))
            {
                ThemeManager.ApplyAccent(Theme.Exposure, accent);
                True(real.Window.FindResource("PrimaryBrush")!.ToString() != rust, accent + ": the window has another color than in rust");
            }
            ThemeManager.ApplyAccent(Theme.Exposure, Accent.Orange);
            await Task.Delay(3000);
            real.Settle();
            real.Shoot("exposure-menu", menu);
            menu.Close();
            await Task.Delay(1500);
            real.Shoot("exposure-home");
        }
        finally { menu.Close(); ThemeManager.Apply(theme); real.Settle(); }
    }
}
