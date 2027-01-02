using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KillerBench.Controls;
using KillerBench.Services;
using KillerBench.Shell;
using static BenchWindow;

/// <summary>A pick in the theme menu turns Exposure on. It draws its film behind the window and has eight accents, rust first. A language other than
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
                Same("the accents' room in Exposure", "35", strip.ActualWidth.ToString());
                Same("the accent it opens on", "Orange", ThemeManager.AccentChoiceFor(Theme.Exposure).ToString());
                string rust = window.FindResource("PrimaryBrush").ToString()!;
                foreach (var accent in Enum.GetValues<Accent>().Where(one => one != Accent.Orange))
                {
                    ThemeManager.ApplyAccent(Theme.Exposure, accent);
                    Same("the accent after the pick", accent.ToString(), ThemeManager.AccentChoiceFor(Theme.Exposure).ToString());
                    Expect(window.FindResource("PrimaryBrush").ToString() != rust, accent + ": the window has another color than in rust.");
                }
                Pump(3000);
                Shoot(window, "windows-" + ThemeManager.AccentChoiceFor(Theme.Exposure));
                ThemeManager.ApplyAccent(Theme.Exposure, Accent.Orange);
                Pump(3000);
                Same("the color is rust again", rust, window.FindResource("PrimaryBrush").ToString());
                Shoot(Named<ContextMenu>(window, "ThemeFlyout"), "windows-menu");
                Named<ContextMenu>(window, "ThemeFlyout").IsOpen = false;
                LocaleManager.Apply(Locale.EnUS);
                Pump(1500);
                Shoot(window, "windows-home");
                FooterPrintIsBesideTheWords(window);
                Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 1;
                Pump(2500);
                Shoot(window, "windows-page");
            }
            finally { ThemeManager.Apply(Theme.Dark); LocaleManager.Apply(Locale.EnUS); }
        }, "The theme menu turns Exposure on, with its film and its accents, and the footer's print is beside its words.");
    }

    // The film's print in the footer finds the words that are inside the bar it is drawn on.
    private static void FooterPrintIsBesideTheWords(MainWindow window)
    {
        var bar = All<Border>(window).Single(one => ThemeMotif.GetBaseBrush(one) == "FooterBackgroundBrush");
        var print = FilmCalm.In(bar, footer: true, null).Print(Colors.White);
        Expect(print is { Children.Count: > 0 }, "The footer has the film's print.");
        var corner = Named<KillerFamily.Controls.FooterCorner>(window, "FooterCell");
        foreach (var words in All<TextBlock>(corner).Where(one => one.IsVisible && one.ActualWidth > 0).Prepend(Named<TextBlock>(window, "StatusLabel")))
        {
            var place = words.TransformToVisual(bar).TransformBounds(new Rect(0, 0, Math.Min(words.ActualWidth, words.DesiredSize.Width), words.ActualHeight));
            foreach (var piece in print?.Children ?? [])
                Expect(piece.Bounds.Right <= place.Left || piece.Bounds.Left >= place.Right, $"No print runs through \"{words.Text}\": {piece.Bounds} and {place}.");
        }
    }

    private static IEnumerable<T> All<T>(DependencyObject under) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(under); i++)
        {
            var child = VisualTreeHelper.GetChild(under, i);
            if (child is T one) yield return one;
            foreach (var deeper in All<T>(child)) yield return deeper;
        }
    }
}
