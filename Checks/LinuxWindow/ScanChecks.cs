using Avalonia.Controls;
using Avalonia.VisualTree;
using KillerBench;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Linux;
using KillerBench.Shell;

/// <summary>From Home to a report: a part of the machine, the full scan, one check, a run that is stopped, and History.</summary>
internal static class ScanChecks
{
    internal static async Task RunAsync(RealWindow real)
    {
        Same(0, LinuxChecks.All.Count(check => check.About.Length == 0), "checks without a sentence");
        real.Shoot("1-home");

        // A part nobody looked at yet runs its checks, and Home stays.
        var map = real.Named<ListBox>("SystemAreas");
        var storage = Row(map, "Storage");
        real.Click(storage);
        await real.Until(() => Area(storage).Tone != "NotChecked", "the storage part's color");
        Same("Review", Area(storage).Tone, "the part with an almost full disk");
        Same("1", Area(storage).Badge, "its badge");
        True(map.IsEffectivelyVisible, "Home stays while one of its parts is checked");
        Same("NotChecked", Area(Row(map, "Network")).Tone, "a part nobody looked at");
        real.Shoot("2-part");
        // The second click shows what was found.
        real.Click(storage);
        await Report(real);
        Contains(Texts(real), "These are almost full: / (3 percent free).", "the part's report");
        real.Shoot("3-part-report");

        // The full scan, with the problems at the top.
        real.Click(real.Named<Button>("SidebarHome"));
        real.Click(real.Named<Button>("OverviewCheckButton"));
        await Report(real);
        var rows = Texts(real);
        Contains(rows, "3 problems found", "the headline");
        True(rows.IndexOf("Package lists") < rows.IndexOf("Clock"), "problems come first");
        real.Shoot("4-full-scan");
        real.Click(real.Named<Button>("SidebarHome"));
        real.Shoot("5-home-after");

        // One check has a page of its own, with a sentence about it.
        real.Click(Row(real.Named<ListBox>("CategoryList"), "Storage"));
        var tab = (Control)real.Named<ListBox>("CheckTabs").ContainerFromIndex(0)!;
        True(tab.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Name == "TabIcon").IsVisible, "the area's tab has its icon");
        True(!tab.GetVisualDescendants().OfType<Button>().Single().IsVisible, "the area's tab can't be closed");
        Same("Startup: Startup files, the boot menu, Secure Boot, and how the last shutdown went.", ToolTip.GetTip(Row(map, "Startup"))?.ToString(), "what the power supply says");
        real.Shoot("6-area");
        real.Click(Button(real, "Drive health"));
        Contains(string.Join("\n", real.Named<StackPanel>("PageBody").GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text)), "Asks every drive how healthy it is.", "the check's sentence");
        real.Shoot("7-check");
        real.Click(real.Named<Button>("MainGo"));
        await Report(real);
        real.Shoot("8-check-report");

        // A run that is stopped halfway keeps what it read, and never says that all is well.
        var held = new HeldDesk(after: 1);
        var before = Desk.Current;
        Desk.Current = held;
        try
        {
            real.Click(real.Named<Button>("SidebarHome"));
            real.Click(real.Named<Button>("OverviewCheckButton"));
            await real.Until(() => held.Waiting, "the second check");
            real.Shoot("9-running");
            real.Press(Avalonia.Input.Key.Escape);
            await Report(real);
            string stopped = Texts(real);
            True(!stopped.Contains("Nothing needs attention", StringComparison.OrdinalIgnoreCase) && !stopped.Contains("No problems", StringComparison.OrdinalIgnoreCase), "a stopped run doesn't call the computer clear: " + stopped);
            real.Shoot("10-stopped");
            Same("Incomplete", Area(Row(map, "Storage")).Tone, "a part that the stopped run didn't get to");
        }
        finally { Desk.Current = before; }

        // History has every run, the newest at the end.
        real.Click(real.Named<Button>("SidebarHistory"));
        var history = real.Named<ListBox>("SessionHistory");
        Same(4, history.ItemCount, "runs in History");
        real.Click(history.ContainerFromIndex(1)!);
        real.Shoot("11-history");

        // What a person saves is the whole file or none of it.
        string folder = Directory.CreateTempSubdirectory("kb-save-").FullName;
        try
        {
            string path = Path.Combine(folder, "report.txt");
            await ReportFile.SaveAsync(path, "one");
            await ReportFile.SaveAsync(path, "two");
            Same("two", await File.ReadAllTextAsync(path), "the saved report");
            Same(1, Directory.GetFiles(folder).Length, "files beside it");
        }
        finally { Directory.Delete(folder, true); }
    }

    /// <summary>A computer whose checks stop answering after a while, until the run is stopped.</summary>
    private sealed class HeldDesk(int after) : DemoDesk
    {
        internal bool Waiting { get; private set; }
        internal override async Task<ScanResult> ScanAsync(IReadOnlyList<LinuxCheck> checks, IProgress<CheckResult> progress, CancellationToken token)
        {
            foreach (var check in checks.Take(after)) progress.Report(Result(check));
            Waiting = true;
            await Task.Delay(Timeout.Infinite, token);
            throw new InvalidOperationException();
        }
    }

    internal static async Task Report(RealWindow real)
    {
        await real.Until(() => real.Named<Button>("OverviewCheckButton").IsEnabled && real.Named<StackPanel>("ReportContent") is { IsEffectivelyVisible: true, Children.Count: > 0 }, "a report");
        real.Settle();
    }

    internal static string Texts(RealWindow real) => string.Join("\n", real.Named<StackPanel>("ReportContent").GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text));
    private static ToolCategory Area(Control row) => (ToolCategory)row.DataContext!;
    internal static Control Row(ListBox list, string id) => list.ContainerFromItem(list.Items.OfType<ToolCategory>().Single(area => area.Id == id)) ?? throw new Exception("No row for " + id + ".");
    /// <summary>A check in the open area's own list.</summary>
    internal static Button Button(RealWindow real, string title) => real.Named<StackPanel>("AreaMore").GetVisualDescendants().OfType<Button>()
        .FirstOrDefault(button => button.IsEffectivelyVisible && Avalonia.Automation.AutomationProperties.GetName(button) == title) ?? throw new Exception("No button for " + title + ".");

    internal static void True(bool so, string what) { if (!so) throw new Exception("Not so: " + what); }
    internal static void Same<T>(T wanted, T found, string what) { if (!Equals(wanted, found)) throw new Exception($"{what}: wanted {wanted}, found {found}"); }
    internal static void Contains(string text, string part, string what) { if (!text.Contains(part, StringComparison.Ordinal)) throw new Exception($"{what}: \"{part}\" isn't in: {text}"); }
}
