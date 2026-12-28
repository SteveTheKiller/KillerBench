using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KillerBench.Controls;
using KillerBench.Services;
using KillerBench.Shell;
using static ScanChecks;

/// <summary>Every dialog is drawn at the app's size, also at the size that was saved the last time. Checks/DialogSizeChecks.cs asks the same of the
/// Windows window.</summary>
internal static class DialogSizeChecks
{
    internal static async Task RunAsync(RealWindow real)
    {
        string? saved = Preferences.Get("AppScale");
        try
        {
            foreach (double size in new[] { 1.0, 1.5, 2.5, 0.8 })
            {
                // Nobody touched the size here. The window opens with the one it was closed with.
                Preferences.Set("AppScale", size.ToString(System.Globalization.CultureInfo.InvariantCulture));
                var window = new MainWindow();
                window.Show();
                real.Settle();
                foreach (var (name, open, part) in new (string, Action, string)[]
                {
                    ("App Settings", window.ShowAppSettings, "SettingsFooter"),
                    ("The question box", () => new ConfirmDialog("Remove the package?", "It can be installed again later.", "Remove") { Owner = window }.ShowDialog(), "RootBorder"),
                    ("The file picker", () => new FileDialog(FileDialogMode.Open).ShowDialog(window), "RootBorder"),
                })
                    await ShellChecks.InDialog(real, open, dialog =>
                    {
                        real.Settle();
                        var element = dialog.GetVisualDescendants().OfType<Control>().First(control => control.Name == part);
                        Point from = element.TranslatePoint(default, dialog)!.Value, to = element.TranslatePoint(new Point(element.Bounds.Width, element.Bounds.Height), dialog)!.Value;
                        double drawn = Math.Abs(to.X - from.X) / element.Bounds.Width;
                        real.Shoot($"dialog-{name.Replace(" ", "-")}-{size * 100:0}", dialog);
                        dialog.Close();
                        // A screen that is too low for all of it at this size may hold it back, but only at the largest.
                        True(size > 2 ? drawn > 1.2 : Math.Abs(drawn - size) < 0.01, $"{name} after a start at {size:P0} is drawn at that size. It is drawn at {drawn:P0}");
                        True(Math.Min(from.X, to.X) >= -0.5 && from.Y >= -0.5 && Math.Max(from.X, to.X) <= dialog.Bounds.Width + 0.5 && to.Y <= dialog.Bounds.Height + 0.5, $"{name} at {size:P0} fits in its window of {dialog.Bounds.Size}. It is from {from} to {to}");
                        return Task.CompletedTask;
                    }, window);
                bool closed = false;
                window.Closed += (_, _) => closed = true;
                window.Close();
                await real.Until(() => closed, "the second window to close");
            }
        }
        finally { Preferences.Set("AppScale", saved ?? "1"); }
    }
}
