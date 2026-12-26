using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using KillerBench;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Linux;
using KillerBench.Shell;
using static ScanChecks;

/// <summary>Log files that are picked or dropped on the window: they are read, shown with their own lines, and say nothing about this computer.</summary>
internal static class LogChecks
{
    internal static async Task RunAsync(RealWindow real)
    {
        string folder = Path.Combine(Path.GetTempPath(), "kb-openlogs-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var before = Desk.Current;
        try
        {
            var kept = new SavedReports(Path.Combine(folder, "kept"));
            Desk.Current = new RealDesk(new RecordedLinux(), reports: Path.Combine(folder, "kept"));
            string bad = Path.Combine(folder, "syslog"), good = Path.Combine(folder, "quiet.log"), picture = Path.Combine(folder, "picture.log");
            await File.WriteAllTextAsync(bad, "first line\nsystemd[1]: cups.service: Failed with result 'exit-code'.\nlast line\n");
            await File.WriteAllTextAsync(good, "all is quiet\n");
            await File.WriteAllBytesAsync(picture, [0x89, (byte)'P', (byte)'N', (byte)'G', .. new byte[400]]);

            // One file that is dropped shows its report at once.
            await DropAsync(real, bad);
            await Report(real);
            string said = Texts(real);
            Contains(said, "1 problem found", "what the log came to");
            Contains(said, "These services failed: cups.service (line 2).", "what stands in it and where");
            Contains(said, "This is only something to read. It doesn't say how the computer is doing.", "that it isn't about this computer now");
            True(!said.Contains("can't fix", StringComparison.Ordinal), "nothing is said about a repair: " + said);
            True(!real.Named<StackPanel>("ReportContent").GetVisualDescendants().OfType<Button>().Any(button => button.IsEffectivelyVisible), "a log offers no button");
            Same("syslog", real.Named<TextBlock>("EvidenceTitle").Text, "the name over it");
            real.Shoot("1-log");

            // The raw output has the log's own lines with their numbers, and the filter finds them.
            var lines = Part<TextBox>(real, "EvidenceBox");
            Contains(lines.Text ?? "", "2  systemd[1]: cups.service: Failed with result 'exit-code'.", "the log's own line");
            real.Press(Key.F, RawInputModifiers.Control);
            real.Window.KeyTextInput("last");
            real.Press(Key.Enter);
            Same("3  last line", (lines.Text ?? "").Trim(), "what the filter leaves");
            Part<TextBox>(real, "SearchBox").Text = "";

            // It colors nothing on Home, and it isn't kept a second time.
            var map = real.Named<ListBox>("SystemAreas");
            True(map.Items.OfType<ToolCategory>().All(area => area.Tone == "NotChecked"), "Home after a log was opened");
            Same(0, kept.Read().Count, "reports on the disk");

            // One without known trouble is never called fine.
            await DropAsync(real, good);
            await Report(real);
            said = Texts(real);
            Contains(said, "Nothing wrong found so far", "a log without known trouble");
            True(!said.Contains("Everything checked out", StringComparison.Ordinal), "it isn't called fine: " + said);

            // One that can't be read says why, and what was there stays.
            await DropAsync(real, picture);
            await real.Until(() => (real.Named<TextBlock>("StatusLabel").Text ?? "").Contains("This is something else.", StringComparison.Ordinal), "why it can't be read");
            Contains(Texts(real), "Nothing wrong found so far", "the report from before");

            // Several at once land in History, and what couldn't be read is still said.
            await DropAsync(real, bad, picture, good);
            await real.Until(() => real.Named<Control>("HistoryPage").IsVisible && real.Named<ListBox>("SessionHistory").ItemCount == 4, "all of them in History");
            Contains(real.Named<TextBlock>("StatusLabel").Text ?? "", "picture.log", "the one that couldn't be read");
            real.Shoot("2-history");

            // The button in History and its picker do the same.
            await ShellChecks.InDialog(real, () => real.Click(real.Named<Button>("OpenLogButton")), async dialog =>
            {
                Same("Open log files", dialog.Title, "the picker's title");
                await ShellChecks.PickAsync(real, dialog, bad);
            });
            await Report(real);
            Same("syslog", real.Named<TextBlock>("EvidenceTitle").Text, "the picked one");

            // An area that is checked afterward names the computer and not the log.
            Desk.Current = new DemoDesk { Pace = TimeSpan.Zero };
            real.Click(real.Named<Button>("SidebarHome"));
            real.Click(Row(map, "Network"));
            await real.Until(() => (Row(map, "Network").DataContext as ToolCategory)?.Tone != "NotChecked", "the network checks");
            await DropAsync(real, bad);
            await Report(real);
            real.Click(real.Named<Button>("SidebarHome"));
            real.Click(Row(map, "Network"));
            await Report(real);
            Contains(lines.Text ?? "", "1  Ubuntu 26.04 LTS", "whose computer the area's report is about");
        }
        finally
        {
            Desk.Current = before;
            Directory.Delete(folder, true);
        }
    }

    private static async Task DropAsync(RealWindow real, params string[] paths)
    {
        var parcel = new DataTransfer();
        foreach (string path in paths)
        {
            var file = await real.Window.StorageProvider.TryGetFileFromPathAsync(new Uri(path)) ?? throw new Exception("The pretend desktop has no file " + path + ".");
            parcel.Add(DataTransferItem.CreateFile(file));
        }
        var middle = new Point(real.Window.Width / 2, real.Window.Height / 2);
        foreach (var step in new[] { RawDragEventType.DragEnter, RawDragEventType.DragOver, RawDragEventType.Drop })
            real.Window.DragDrop(middle, step, parcel, DragDropEffects.Copy);
        real.Settle();
    }
}
