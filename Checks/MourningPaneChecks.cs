using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KillerBench.Engine;
using KillerBench.Services;
using static BenchWindow;

/// <summary>Seven of Mourning's colors have a light window with dark words and dark panes with white ones. Every pane of the window has to know
/// that it is one. With MOURNING_OUT set, pictures of the window go there.</summary>
internal static class MourningPaneChecks
{
    internal static int Run()
    {
        using var desk = new FakeDesk();
        return BenchWindow.Run(desk, window =>
        {
            ThemeManager.Apply(Theme.Mourning);
            foreach (var color in Enum.GetValues<Accent>())
            {
                ThemeManager.ApplyAccent(Theme.Mourning, color);
                Pump(200);
                Same($"Words on the window in {color}", color == Accent.Purple ? "light" : "dark", Words(window, "CategoryList"));
                foreach (string pane in new[] { "ReportContent", "ActivityLog", "DetailsPanel", "AboutInfoGrid", "WhatsNewNotes", "HistoryPage", "OverviewPage" })
                {
                    Same($"Words in {pane} in {color}", "light", Words(window, pane));
                    Same($"{pane} in {color}", Panes[color], ((SolidColorBrush)Named<FrameworkElement>(window, pane).FindResource("PaneBrush")).Color.ToString());
                }
            }
            ThemeManager.ApplyAccent(Theme.Mourning, Accent.Teal);
            Picture(window, "home");
            ((Task)Invoke(window, "RunDemoWorkflowAsync", WorkflowKind.Printing, false, true)!).GetAwaiter().GetResult();
            Pump(500);
            Picture(window, "report");
            Open(window, "cleanup", "Cleanup");
            Picture(window, "cleanup");
            ThemeManager.ApplyAccent(Theme.Mourning, Accent.Red);
            Invoke(window, "ShowAboutOverlay");
            Pump(1200);
            Picture(window, "about");
        }, "Mourning's panes have white words in all eight colors, and its light windows have dark ones.");
    }

    private static readonly Dictionary<Accent, string> Panes = new()
    {
        [Accent.Purple] = "#FF5F5C66", [Accent.Red] = "#FF5E5455", [Accent.Orange] = "#FF5D544F", [Accent.Yellow] = "#FF58564E",
        [Accent.Green] = "#FF525851", [Accent.Teal] = "#FF4E5856", [Accent.Blue] = "#FF50575D", [Accent.Magenta] = "#FF5C545B"
    };

    private static string Words(KillerBench.Shell.MainWindow window, string name) =>
        ((SolidColorBrush)Named<FrameworkElement>(window, name).FindResource("TextBrush")).Color is { R: > 200, G: > 200, B: > 200 } ? "light" : "dark";

    private static void Picture(KillerBench.Shell.MainWindow window, string name)
    {
        if (Environment.GetEnvironmentVariable("MOURNING_OUT") is not { Length: > 0 } folder) return;
        Pump(700);
        var page = (FrameworkElement)window.Content;
        var picture = new RenderTargetBitmap((int)(page.ActualWidth * 1.25), (int)(page.ActualHeight * 1.25), 120, 120, PixelFormats.Pbgra32);
        // The window draws its own background under the page.
        var under = new DrawingVisual();
        using (var draw = under.RenderOpen()) draw.DrawRectangle((Brush)window.FindResource("BackgroundBrush"), null, new Rect(0, 0, page.ActualWidth, page.ActualHeight));
        picture.Render(under);
        picture.Render(page);
        using var to = File.Create(Path.Combine(folder, "windows-" + name + ".png"));
        new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } }.Save(to);
    }
}
