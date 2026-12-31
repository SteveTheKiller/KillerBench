using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KillerBench.Controls;
using KillerBench.Services;
using static BenchWindow;

/// <summary>App Settings says its name in the title bar, beside the app's name, and the whole of it is there in every language. In 98SE the window is as it
/// always was. With SETTINGS_TITLE_OUT set, a picture of each one goes there.</summary>
internal static class SettingsTitleChecks
{
    internal static int Run()
    {
        using var desk = new FakeDesk();
        return BenchWindow.Run(desk, window =>
        {
            LayoutDirection.Install();   // App.xaml.cs does it when the app starts
            try
            {
                foreach (var theme in new[] { Theme.Dark, Theme.Light, Theme.SE98 })
                    foreach (var locale in Enum.GetValues<Locale>())
                    {
                        ThemeManager.Apply(theme);
                        LocaleManager.Apply(locale);
                        One(window, theme, locale);
                    }
            }
            finally { ThemeManager.Apply(Theme.Dark); LocaleManager.Apply(Locale.EnUS); }
        }, "App Settings has its name in the title bar, whole in every language.");
    }

    private static void One(Window owner, Theme theme, Locale locale)
    {
        string name = $"{theme} {locale}", words = (string)Application.Current.FindResource("Str_Settings_Title");
        var dialog = new AppSettingsDialog { Owner = owner, ShowInTaskbar = false };
        dialog.Show();
        Pump(40);
        dialog.UpdateLayout();
        if (Environment.GetEnvironmentVariable("SETTINGS_TITLE_OUT") is { Length: > 0 } folder) Save(dialog, Path.Combine(folder, $"{theme}-{locale}.png"));
        var body = (FrameworkElement)dialog.FindName("SettingsBody");
        bool below = Find<TextBlock>(body).Any(text => text.IsVisible && text.Text == words);
        if (theme == Theme.SE98) Expect(below, name + ": 98SE keeps the line above its settings");
        else
        {
            Expect(!below, name + ": the window's name isn't a line above the settings");
            var title = Find<TextBlock>(dialog).LastOrDefault(text => text.IsVisible && !body.IsAncestorOf(text) && text.Inlines.OfType<Run>().Any(run => run.Text.Contains(words)));
            var close = Find<Button>(dialog).FirstOrDefault(button => button.IsVisible && !body.IsAncestorOf(button));
            if (title is null || close is null) Expect(false, name + ": the title bar has the window's name and an X");
            else
            {
                Rect at = title.TransformToAncestor(dialog).TransformBounds(new Rect(title.RenderSize)), x = close.TransformToAncestor(dialog).TransformBounds(new Rect(close.RenderSize));
                // Right to left the X is on the left.
                double room = at.Left > x.Left ? at.Left - x.Right : x.Left - at.Right;
                Expect(room >= 4, $"{name}: the window's name ends before the X. The room between them is {room:0.#}.");
            }
        }
        dialog.Close();
        Pump(10);
    }

    private static void Save(FrameworkElement dialog, string file)
    {
        // Without the fade in, which may still be at its start.
        if (dialog is Window { Content: UIElement content }) { content.BeginAnimation(UIElement.OpacityProperty, null); content.Opacity = 1; }
        const int fine = 2;
        var picture = new RenderTargetBitmap((int)Math.Ceiling(dialog.ActualWidth * fine), (int)Math.Ceiling(dialog.ActualHeight * fine), 96 * fine, 96 * fine, PixelFormats.Pbgra32);
        picture.Render(dialog);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        using var stream = File.Create(file);
        new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } }.Save(stream);
    }
}
