using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KillerBench.Controls;
using KillerBench.Services;
using KillerBench.Shell;
using static BenchWindow;

/// <summary>The results table in the real window: a piece for each heading that can't be clicked, rows with slanted ends that no word touches, and
/// a report that fades out at the edge it scrolls past. 98SE keeps its header, its rows and its hard edge. With TABLE_LOOK_OUT set, pictures go there.</summary>
internal static class TableLookChecks
{
    internal static int Run()
    {
        using var desk = new FakeDesk { Elevated = true };
        return BenchWindow.Run(desk, window =>
        {
            LayoutDirection.Install();   // App.xaml.cs does it when the app starts
            var mode = typeof(KillerBench.App).GetProperty("DemoMode") ?? throw new MissingMemberException("App.DemoMode");
            mode.SetValue(null, true);
            try
            {
                Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 0;
                Pump(100);
                Click(Named<Button>(window, "OverviewCheckButton"));
                Finish(window);
                foreach (var (theme, locale) in new[] { (Theme.Dark, Locale.EnUS), (Theme.Light, Locale.EnUS), (Theme.Black, Locale.De), (Theme.TrashPolka, Locale.Ar), (Theme.SE98, Locale.EnUS), (Theme.SE98, Locale.Fr) })
                {
                    ThemeManager.Apply(theme);
                    LocaleManager.Apply(locale);
                    Pump(400);
                    Look(window, theme, $"{theme} {locale}");
                }
                // Both row colors and the headings, with every theme.
                foreach (var theme in Enum.GetValues<Theme>())
                {
                    ThemeManager.Apply(theme);
                    Pump(50);
                    var pane = Plain(window, "ContentPaneBrush");
                    foreach (var (words, faces) in new[] { (new[] { "StatusFixTextBrush", "StatusLookTextBrush", "StatusClearTextBrush", "StatusQuietTextBrush", "TextBrush" }, new[] { "TableRowBrush", "GridRowAltBrush" }), (["TableHeadTextBrush"], ["TableHeadBrush"]) })
                        foreach (string word in words)
                            foreach (string face in faces)
                            {
                                Color over = Plain(window, face), behind = Color.FromRgb(Mixed(over.R, pane.R, over.A), Mixed(over.G, pane.G, over.A), Mixed(over.B, pane.B, over.A));
                                double contrast = ColorContrast.Contrast(Plain(window, word), behind);
                                Expect(contrast >= 4.5, $"{theme}: {word} can be read on {face}. It has {contrast:0.00}.");
                            }
                }
            }
            finally { mode.SetValue(null, false); ThemeManager.Apply(Theme.Dark); LocaleManager.Apply(Locale.EnUS); }
        }, "The results table has cut headings, rows with slanted ends and a report that fades out where it scrolls on, and 98SE has none of it.");
    }

    private static byte Mixed(byte over, byte under, byte alpha) => (byte)Math.Round(under + (over - under) * alpha / 255.0);

    // A face can be a gradient. Its middle says how light it is.
    private static Color Plain(MainWindow window, string key) => window.FindResource(key) switch
    {
        SolidColorBrush solid => solid.Color,
        GradientBrush { GradientStops: var stops } => Color.FromRgb((byte)stops.Average(stop => stop.Color.R), (byte)stops.Average(stop => stop.Color.G), (byte)stops.Average(stop => stop.Color.B)),
        var other => GrainTexture.PlainColor(other as Brush) ?? throw new InvalidOperationException(key + " has no plain color.")
    };

    private static void Look(MainWindow window, Theme theme, string name)
    {
        bool cut = theme != Theme.SE98;
        var table = Find<Grid>(Named<Panel>(window, "ReportContent")).First(grid => grid.Tag is "ResultsTable");
        var words = table.Children.OfType<TextBlock>().ToArray();
        var heads = table.Children.OfType<HeadFace>().ToArray();
        Expect(heads.Length == table.ColumnDefinitions.Count && heads.All(head => !head.IsEnabled), $"{name}: every heading has a piece that can't be clicked.");
        Expect(heads.All(head => Math.Abs(head.ActualHeight - table.RowDefinitions[0].ActualHeight) < 0.6 && (cut ? head.ActualHeight >= 29 : head.ActualHeight < 29)), $"{name}: the headings are {heads[0].ActualHeight:0.#} high.");
        Same(name + ", the places of the rows", string.Join(" ", Enumerable.Range(0, table.RowDefinitions.Count - 1)), string.Join(" ", table.Children.OfType<RowStrip>().Select(strip => strip.Row)));
        // The ends of a strip stand in by up to 8.
        var near = words.Where(word => word.TranslatePoint(new Point(0, 0), table).X < (cut ? 9.9 : 7.9)).Select(word => word.Text).ToArray();
        Same(name + ", words on a slanted end", "", string.Join(", ", near));
        foreach (var head in heads)
        {
            var word = words.Single(cell => Grid.GetRow(cell) == 0 && Grid.GetColumn(cell) == Grid.GetColumn(head));
            double off = word.TranslatePoint(new Point(0, word.ActualHeight / 2), head).Y - head.ActualHeight / 2;
            Expect(!cut || Math.Abs(off) < 1.1, $"{name}: {word.Text} stands in the middle of its heading. It is off by {off:0.#}.");
        }

        var viewer = Named<ScrollViewer>(window, "ReportScroll");
        double high = window.Height;
        window.Height = window.MinHeight;
        Pump(200);
        viewer.ScrollToVerticalOffset(viewer.ScrollableHeight / 2);
        Pump(200);
        var inside = Find<ScrollContentPresenter>(viewer).First();
        Expect(viewer.ScrollableHeight > 32, $"{name}: the window is low enough to scroll the report. It scrolls by {viewer.ScrollableHeight:0}.");
        Expect(inside.OpacityMask is not null == cut, name + ": the report " + (cut ? "fades out" : "doesn't fade out") + " where it scrolls on.");
        Save(window, name + " low");
        viewer.ScrollToTop();
        window.Height = high;
        Pump(200);
        Save(window, name);
    }

    private static void Save(MainWindow window, string name)
    {
        if (Environment.GetEnvironmentVariable("TABLE_LOOK_OUT") is not { Length: > 0 } folder) return;
        var all = (FrameworkElement)PresentationSource.FromVisual(window)!.RootVisual;
        var picture = new RenderTargetBitmap((int)Math.Ceiling(all.ActualWidth), (int)Math.Ceiling(all.ActualHeight), 96, 96, PixelFormats.Pbgra32);
        picture.Render(all);
        Directory.CreateDirectory(folder);
        using var stream = File.Create(Path.Combine(folder, name.Replace(' ', '-') + ".png"));
        new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } }.Save(stream);
    }
}
