using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using KillerBench.Controls;
using KillerBench.Services;
using KillerBench.Shell;
using static BenchWindow;

/// <summary>Every dialog is drawn at the app's size, also at the size that was saved the last time. Checks/LinuxWindow/DialogSizeChecks.cs asks the same
/// of the Linux window. With DIALOG_SIZE_OUT set, a picture of each one goes there.</summary>
internal static class DialogSizeChecks
{
    internal static int Run()
    {
        using var desk = new FakeDesk();
        return BenchWindow.Run(desk, first =>
        {
            string? saved = Preferences.Get("AppScale");
            try
            {
                foreach (double size in new[] { 1.0, 1.5, 2.5, 0.8 })
                {
                    // Nobody touched the size here. The window opens with the one it was closed with.
                    Preferences.Set("AppScale", size.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    var window = new MainWindow { ShowInTaskbar = false };
                    window.Show();
                    Pump(300);
                    All(window, size, "after a start at");
                    Invoke(window, "SetAppScale", 1.25);
                    if (size == 1.0) All(window, 1.25, "after the size was changed to");
                    window.Close();
                    Pump(200);
                }
            }
            finally { Preferences.Set("AppScale", saved ?? "1"); }
        }, "App Settings, the question box and the file picker are drawn at the app's size, right after a start too.");
    }

    private static void All(MainWindow window, double size, string when)
    {
        foreach (var (name, open, part) in new (string, Action, string)[]
        {
            ("App Settings", window.ShowAppSettings, "SettingsFooter"),
            ("The question box", () => new ConfirmDialog("Remove the package?", "It can be installed again later.", "Remove") { Owner = window }.ShowDialog(), "RootBorder"),
            ("The file picker", () => new FileDialog(FileDialogMode.Open).ShowDialog(window), "RootBorder"),
        })
        {
            double drawn = 0;
            Rect inside = default;
            Size whole = default;
            var look = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
            look.Tick += (_, _) =>
            {
                if (window.OwnedWindows.Count == 0) return;
                look.Stop();
                var dialog = window.OwnedWindows[0];
                if (dialog.FindName(part) is FrameworkElement element)
                {
                    inside = element.TransformToAncestor(dialog).TransformBounds(new Rect(element.RenderSize));
                    drawn = inside.Width / element.ActualWidth;
                    whole = dialog.RenderSize;
                }
                if (Environment.GetEnvironmentVariable("DIALOG_SIZE_OUT") is { Length: > 0 } folder) Save(dialog, Path.Combine(folder, $"{name.Replace(" ", "-")}-{size * 100:0}.png"));
                dialog.Close();
            };
            look.Start();
            open();
            look.Stop();
            Pump(100);
            // A screen that is too low for all of it at this size may hold it back, but only at the largest.
            Expect(size > 2 ? drawn > 1.5 : Math.Abs(drawn - size) < 0.01, $"{name} {when} {size:P0} is drawn at that size. It is drawn at {drawn:P0}.");
            Expect(inside.Left >= -0.5 && inside.Top >= -0.5 && inside.Right <= whole.Width + 0.5 && inside.Bottom <= whole.Height + 0.5, $"{name} {when} {size:P0} fits in its window of {whole}. It is at {inside}.");
        }
    }

    private static void Save(Window dialog, string file)
    {
        var picture = new RenderTargetBitmap((int)dialog.ActualWidth, (int)dialog.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        picture.Render(dialog);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(picture));
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        using var to = File.Create(file);
        png.Save(to);
    }
}
