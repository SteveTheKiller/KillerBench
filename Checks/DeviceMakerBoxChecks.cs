using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KillerBench.Services;
using KillerBench.Shell;
using static BenchWindow;

/// <summary>The code box under Devices also names who made a device, from its hardware ID or its MAC address, without a file.</summary>
internal static class DeviceMakerBoxChecks
{
    internal static int Run()
    {
        using var desk = new FakeDesk { Elevated = true };
        return BenchWindow.Run(desk, window =>
        {
            BenchWindow.Open(window, "Bluetooth support", "Bluetooth support");
            var tools = Named<Expander>(window, "KnowledgeTools");
            tools.IsExpanded = true;
            Pump(300);
            Picture(window, "box");

            Same("A card", "Intel Corporation, I210 Gigabit Network Connection", Look(window, @"PCI\VEN_8086&DEV_1533&SUBSYS_00000001"));
            Expect(Named<TextBox>(window, "EvidenceBox").Text.Contains("https://pci-ids.ucw.cz/", StringComparison.Ordinal), "The answer says where it comes from.");
            Same("A USB device", "Logitech, Inc., Unifying Receiver", Look(window, @"USB\VID_046D&PID_C52B"));
            Same("A network adapter", "Xerox Corporation", Look(window, "00:00:01:22:33:44"));
            Picture(window, "adapter");
            Same("A number that nobody knows", (string)window.FindResource("Str_Search_NoMatches"), Look(window, @"PCI\VEN_0009&DEV_0001"));
            Same("Half a number", (string)window.FindResource("Str_Search_NoMatches"), Look(window, @"PCI\VEN_8086"));
            Picture(window, "answer");
            Look(window, "43");
            Expect(Named<TextBox>(window, "EvidenceBox").Text.Contains("DEVICE MANAGER PROBLEM CODE", StringComparison.Ordinal), "A code is still a code.");
            Same("The heading of an answer", "Device Manager code 43", Named<TextBlock>(window, "EvidenceTitle").Text);
            Invoke(window, "SetOutputOpen", false);
            Pump(400);

            // The label is longer now. It wraps, and every word of it stays in the pane.
            var label = Named<TextBlock>(window, "CodeLookupLabel");
            foreach (var locale in Enum.GetValues<Locale>())
            {
                LocaleManager.Apply(locale);
                Pump(60);
                Expect(label.IsVisible && label.Text.Contains("MAC", StringComparison.Ordinal) && label.Text.Contains("43", StringComparison.Ordinal), "The label names all three in " + locale + ": " + label.Text);
                Expect(label.ActualWidth <= ((FrameworkElement)label.Parent).ActualWidth + 0.5 && label.TextWrapping == TextWrapping.Wrap, "The label fits in " + locale);
                if (locale is Locale.De or Locale.Ar) Picture(window, "box-" + locale);
            }
            LocaleManager.Apply(Locale.EnUS);
        }, "the code box under Devices names who made a device, in every language.");
    }

    private static string? Look(MainWindow window, string number)
    {
        Named<TextBox>(window, "KnowledgeCode").Text = number;
        Click(Named<Button>(window, "KnowledgeRunButton"));
        Finish(window);
        // The answer itself, not the report about a log, which has nothing to say about it.
        if (Named<TextBlock>(window, "StatusLabel").Text != (string)window.FindResource("Str_Search_NoMatches"))
            Expect(Named<TextBox>(window, "EvidenceBox").IsVisible, "The answer for " + number + " is on the screen.");
        return Named<TextBlock>(window, "StatusLabel").Text;
    }

    private static void Picture(MainWindow window, string name)
    {
        if (Environment.GetEnvironmentVariable("KILLERBENCH_SCREENSHOT_OUTPUT") is not { Length: > 0 } folder) return;
        Named<Button>(window, "KnowledgeRunButton").BringIntoView();
        Pump(200);
        var bitmap = new RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(window);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        png.Save(file);
    }
}
