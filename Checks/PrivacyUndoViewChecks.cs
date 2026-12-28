using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using KillerBench.Controls;
using KillerBench.Engine;
using KillerBench.Shell;
using static BenchWindow;

/// <summary>A privacy setting that KillerBench changed can be put back from the same page. The settings and the folder of the records are pretend
/// ones from before the window opens, so nothing here can reach this computer's own.</summary>
internal static class PrivacyUndoViewChecks
{
    private const string OldValue = "Before: On. After: Off.";

    internal static int Run()
    {
        using var desk = new FakeDesk();
        var camera = new PrivacyUndoOfferChecks.Setting { User = 1 };
        var others = new PrivacyUndoOfferChecks.Setting { User = 1 };
        var clipboard = new PrivacyUndoOfferChecks.Clipboard { User = 1 };
        string folder = Path.Combine(desk.Folder, "Privacy");
        MainWindow.OpenPrivacy = () => new PrivacyDesk(folder, clipboard, setting => setting == PrivacyBooleanSettingCatalog.CameraAccess ? camera : others);
        return BenchWindow.Run(desk, window =>
        {
            Page(window);
            Expect(!Shows(window, "PrivacyClipboardUndo") && !Shows(window, "PrivacySettingUndo"), "Nothing is offered while nothing is on record.");

            Choose(window, "PrivacyBooleanActionChoice", "PrivacyBooleanApply");
            Expect(camera.User == 0, "The pretend camera setting is turned off, or the rest of this check proves nothing.");
            Page(window);
            Expect(Shows(window, "PrivacySettingUndo") && Said(window, "PrivacySettingUndoText").EndsWith(OldValue, StringComparison.Ordinal) && Shows(window, "PrivacySettingUndoButton"),
                "The page says what KillerBench changed and offers to put it back: " + Said(window, "PrivacySettingUndoText"));
            Expect(!Shows(window, "PrivacyClipboardUndo"), "The clipboard history has no change on record.");

            var list = Named<ComboBox>(window, "PrivacyBooleanSettingChoice");
            list.SelectedItem = PrivacyBooleanSettingCatalog.MicrophoneAccess;
            Pump(200);
            Expect(!Shows(window, "PrivacySettingUndo"), "Another setting doesn't offer the camera's change.");
            list.SelectedItem = PrivacyBooleanSettingCatalog.CameraAccess;
            Pump(200);

            string asked = Press(window, "PrivacySettingUndoButton", yes: false);
            Expect(asked.Contains("Camera", StringComparison.Ordinal) && asked.Contains("On", StringComparison.Ordinal), "The question names the setting and what it goes back to: " + asked);
            Expect(camera.User == 0 && camera.Writes == 1, "Cancel changes nothing.");
            Press(window, "PrivacySettingUndoButton", yes: true);
            Finish(window);
            Expect(camera.User == 1 && camera.Writes == 2, "A yes puts the old value back.");
            Expect(Report(window).Length > 0, "Putting it back ends in a report.");
            Expect(!Report(window).Any(text => text.Contains("command.", StringComparison.Ordinal)), "The report has no internal names: " + string.Join(" | ", Report(window)));
            Page(window);
            Expect(!Shows(window, "PrivacySettingUndo"), "What was put back isn't offered again.");

            Choose(window, "PrivacyBooleanActionChoice", "PrivacyBooleanApply");
            Picture(window, "1-offered");
            // Changed in Windows' own settings while the page is open.
            camera.User = 1;
            Expect(Press(window, "PrivacySettingUndoButton", yes: true, asks: false).Length == 0, "Nobody is asked about a change that can't be put back anymore.");
            Expect(camera.Writes == 3, "The later value stays.");
            Expect(Shows(window, "PrivacySettingUndo") && !Shows(window, "PrivacySettingUndoButton") && Said(window, "PrivacySettingUndoText").Contains("changed again", StringComparison.Ordinal),
                "A setting that was changed since says why it can't be put back: " + Said(window, "PrivacySettingUndoText"));
            Picture(window, "2-refused");

            Choose(window, "PrivacyClipboardHistoryChoice", "PrivacyClipboardHistoryApply");
            Page(window);
            Expect(clipboard.User == 0 && Shows(window, "PrivacyClipboardUndoButton"), "The clipboard history is offered in its own place.");
            Press(window, "PrivacyClipboardUndoButton", yes: true);
            Finish(window);
            Expect(clipboard.User == 1 && camera.Writes == 3, "The clipboard history goes back, and nothing else does.");
            Expect(others.Writes == 0, "No other setting was touched.");
        }, "A privacy setting that KillerBench changed is put back after a yes, and says why when it can't be.");
    }

    private static void Page(MainWindow window)
    {
        Invoke(window, "OpenCheck", WorkflowKind.Privacy);
        Invoke(window, "ShowToolsWorkspace");
        Pump(300);
    }

    private static void Choose(MainWindow window, string action, string apply)
    {
        Page(window);
        Named<ComboBox>(window, "PrivacyBooleanSettingChoice").SelectedItem = PrivacyBooleanSettingCatalog.CameraAccess;
        var choice = Named<ComboBox>(window, action);
        choice.SelectedIndex = 0;
        choice.SelectedItem = choice.Items.OfType<ComboBoxItem>().Single(item => item.Tag is "Off");
        Named<CheckBox>(window, apply).IsChecked = true;
        Click(Named<Button>(window, "MainGo"));
        Finish(window);
        choice.SelectedIndex = 0;
        Page(window);
    }

    private static string Press(MainWindow window, string button, bool yes, bool asks = true)
    {
        string said = "";
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
        timer.Tick += (_, _) =>
        {
            if (window.OwnedWindows.OfType<ConfirmDialog>().SingleOrDefault() is not { IsVisible: true } dialog) return;
            timer.Stop();
            said = ((TextBlock)dialog.FindName("HeadingText")).Text + "\n" + ((TextBlock)dialog.FindName("DetailText")).Text;
            Click((Button)dialog.FindName(yes ? "OkButton" : "CancelButton"));
        };
        timer.Start();
        // The button looks at the setting again before it asks.
        try
        {
            Click(Named<Button>(window, button));
            for (int i = 0; i < 20 && said.Length == 0; i++) Pump(50);
        }
        finally { timer.Stop(); }
        Pump(50);
        Expect(!asks || said.Length > 0, "Undo asks first.");
        return said;
    }

    private static bool Shows(MainWindow window, string name) => Named<UIElement>(window, name).IsVisible;
    private static string Said(MainWindow window, string name) => Named<TextBlock>(window, name).Text;

    // Only for looking at it: the folder comes from the person who runs the check.
    private static void Picture(MainWindow window, string name)
    {
        if (Environment.GetEnvironmentVariable("KILLERBENCH_WINDOW_SHOTS") is not { Length: > 0 } folder) return;
        foreach (var theme in new[] { KillerBench.Services.Theme.Dark, KillerBench.Services.Theme.Light, KillerBench.Services.Theme.SE98 })
        {
            KillerBench.Services.ThemeManager.Apply(theme);
            Pump(300);
            var picture = new System.Windows.Media.Imaging.RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            picture.Render(window);
            var file = new System.Windows.Media.Imaging.PngBitmapEncoder();
            file.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(picture));
            Directory.CreateDirectory(folder);
            using var stream = File.Create(Path.Combine(folder, name + "-" + theme + ".png"));
            file.Save(stream);
        }
        KillerBench.Services.ThemeManager.Apply(KillerBench.Services.Theme.Dark);
        Pump(200);
    }
}
