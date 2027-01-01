using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using KillerBench.Services;
using KillerBench.Shell;
using static BenchWindow;

/// <summary>The language menu's rows have no circle. The picked one is a piece in the selection's color, with its code in the color that goes with
/// it, and a pick moves both. 98SE keeps the circles. With LANGUAGE_ROW_OUT set, a picture of each menu goes there.</summary>
internal static class LanguageRowChecks
{
    internal static int Run()
    {
        using var desk = new FakeDesk();
        return BenchWindow.Run(desk, window =>
        {
            try
            {
                foreach (var theme in new[] { Theme.Dark, Theme.Light, Theme.SE98 })
                {
                    ThemeManager.Apply(theme);
                    LocaleManager.Apply(Locale.EnUS);
                    Pump(300);
                    Invoke(window, "LanguageMenuKey");
                    Pump(500);
                    var menu = Named<Button>(window, "LangButton").ContextMenu;
                    var rows = Find<RadioButton>(menu).ToArray();
                    Expect(rows.Length == 30 && Find<KillerBench.Controls.LanguageColumns>(menu).Single().Columns == 3, $"{theme}: 30 languages stand in three columns.");
                    Look(window, rows, theme, "en-US");
                    rows.Single(row => Code(row).Text == "de-DE").IsChecked = true;
                    Pump(300);
                    Expect(menu.IsOpen, $"{theme}: the menu stays open after a pick.");
                    Look(window, rows, theme, "de-DE");
                    if (Environment.GetEnvironmentVariable("LANGUAGE_ROW_OUT") is { Length: > 0 } folder) Save(menu, System.IO.Path.Combine(folder, theme + ".png"));
                    menu.IsOpen = false;
                    Pump(150);
                }
            }
            finally { ThemeManager.Apply(Theme.Dark); LocaleManager.Apply(Locale.EnUS); }
        }, "The language menu fills the picked row and has no circles, except in 98SE.");
    }

    private static TextBlock Code(RadioButton row) => ((Grid)row.Content).Children.OfType<TextBlock>().Last();

    private static void Look(MainWindow window, RadioButton[] rows, Theme theme, string picked)
    {
        bool classic = theme == Theme.SE98;
        foreach (var row in rows)
        {
            string name = $"{theme} {Code(row).Text} with {picked} picked";
            bool used = Code(row).Text == picked;
            Expect(row.IsChecked == used, name + ": only the picked row is checked.");
            Expect(Find<Ellipse>(row).Any(circle => circle.IsVisible) == classic, name + (classic ? ": 98SE keeps the circle." : ": there is no circle."));
            Expect(Code(row).Foreground == window.FindResource(used ? "LanguagePickedCodeBrush" : "MutedTextBrush"), name + ": the code has the row's color.");
            Expect(Find<KillerBench.Controls.CutFace>(row).Any(face => face.CutFill is not null && face.CutFill == window.FindResource("SelectionBg")) == used, name + ": only the picked row is filled.");
        }
    }

    private static void Save(FrameworkElement menu, string file)
    {
        var all = (FrameworkElement)PresentationSource.FromVisual(menu)!.RootVisual;
        var picture = new RenderTargetBitmap((int)Math.Ceiling(all.ActualWidth * 2), (int)Math.Ceiling(all.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32);
        picture.Render(all);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)!);
        using var stream = File.Create(file);
        new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } }.Save(stream);
    }
}
