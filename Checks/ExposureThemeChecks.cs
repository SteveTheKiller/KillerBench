using System.IO;
using System.Windows;
using System.Windows.Controls;
using KillerBench.Services;
using static BenchWindow;

/// <summary>A pick in the theme menu turns Exposure on. It draws its film behind the window and has no accents to choose. A language other than
/// English names it in its own word. With EXPOSURE_OUT set, pictures of the window and the menu go there.</summary>
internal static class ExposureThemeChecks
{
    internal static int Run()
    {
        using var desk = new FakeDesk { Elevated = true };
        return BenchWindow.Run(desk, window =>
        {
            string? folder = Environment.GetEnvironmentVariable("EXPOSURE_OUT");
            void Shoot(FrameworkElement part, string name) { if (folder is { Length: > 0 }) TitleTabsChecks.Save(part, Path.Combine(folder, name + ".png")); }
            try
            {
                ThemeManager.Apply(Theme.Dark);
                LocaleManager.Apply(Locale.De);
                Pump(300);
                Invoke(window, "OnThemes", window, new RoutedEventArgs());
                Pump(500);
                var row = Named<RadioButton>(window, "ThemeExposureRadio");
                var strip = Named<Grid>(window, "AccentStripHost");
                Same("Exposure's name in German", "Belichtung", row.Content as string);
                Same("the accents' room in Dark", "35", strip.Width.ToString());
                row.IsChecked = true;
                Pump(3000);
                Same("the theme after the pick", "Exposure", ThemeManager.Current.ToString());
                Same("the film is drawn", "True", window.FindResource("ThemeMotif").ToString());
                Same("the accents' room in Exposure", "0", strip.ActualWidth.ToString());
                Shoot(Named<ContextMenu>(window, "ThemeFlyout"), "windows-menu");
                Named<ContextMenu>(window, "ThemeFlyout").IsOpen = false;
                LocaleManager.Apply(Locale.EnUS);
                Pump(1500);
                Shoot(window, "windows-home");
                Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 1;
                Pump(2500);
                Shoot(window, "windows-page");
            }
            finally { ThemeManager.Apply(Theme.Dark); LocaleManager.Apply(Locale.EnUS); }
        }, "The theme menu turns Exposure on, with its film and without accents.");
    }
}
