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
        Contains(Texts(real), "These are almost full: /.", "the part's report");
        real.Shoot("3-part-report");

        // The full scan, with the problems at the top.
        real.Click(real.Named<Button>("SidebarHome"));
        real.Click(real.Named<Button>("OverviewCheckButton"));
        await Report(real);
        var rows = Texts(real);
        Contains(rows, "3 problems found", "the headline");
        Same("Diagnostics", (real.Named<ListBox>("CategoryList").SelectedItem as ToolCategory)?.Id, "the area that the full scan stands in, as on Windows");
        True(rows.IndexOf("Package lists") < rows.IndexOf("Clock"), "problems come first");
        real.Shoot("4-full-scan");
        real.Click(real.Named<Button>("SidebarHome"));
        real.Shoot("5-home-after");

        // An area's summary shows how full every disk is, and says it to a screen reader in words.
        var found = Part<ListBox>(real, "TitleSearchResults");
        await SearchChecks.Open(real, found, "disks", "Storage");
        var bars = real.Named<StackPanel>("AreaMetricChart");
        True(bars.IsEffectivelyVisible, "the bars of the disks");
        Same("Storage", (real.Named<ListBox>("CategoryList").SelectedItem as ToolCategory)?.Id, "the area that the sidebar marks while its summary is open");
        Same("/: 485 GB used of 500 GB,/home: 319 GB used of 931 GB", string.Join(",", bars.Children.Select(Avalonia.Automation.AutomationProperties.GetName)), "what the bars say");
        real.Shoot("5b-disks");
        await SearchChecks.Open(real, found, "memory, crashes", "Diagnostics");
        True(!bars.IsVisible, "an area without disks has no bars");

        // One check has a page of its own, with a sentence about it.
        real.Click(Row(real.Named<ListBox>("CategoryList"), "Storage"));
        var tab = RowAt(real.Named<ListBox>("CheckTabs"), 0);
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
        // A click on the area it belongs to leads to the area's list, and the check's tab still has its report afterward.
        int health = real.Named<ListBox>("CheckTabs").SelectedIndex;
        real.Click(Row(real.Named<ListBox>("CategoryList"), "Storage"));
        True(!real.Named<StackPanel>("ReportContent").IsEffectivelyVisible, "a click on the area shows its list");
        real.Click(RowAt(real.Named<ListBox>("CheckTabs"), health));
        True(real.Named<StackPanel>("ReportContent").IsEffectivelyVisible, "a check's tab brings its report back after a click on its own area");

        // A run that is stopped halfway keeps what it read, and never says that all is well.
        var held = new HeldDesk(after: 5);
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
            // The package lists have a problem, and that count alone would read as if everything was looked at.
            Contains(stopped, "1 problem found", "the headline of a stopped run");
            Contains(stopped, "Stopped before the end. What isn't listed here was not checked.", "the page of a stopped run");
            real.Shoot("10-stopped");
            Same("Incomplete", Area(Row(map, "Storage")).Tone, "a part that the stopped run didn't get to");
            // The full scan leaves out the one slow check of the 48.
            Contains(real.Named<TextBlock>("OverviewDetail").Text ?? "", "5 of 47 checks ran", "what Home counts after a stopped run");
            real.Click(real.Named<Button>("SidebarHome"));
            real.Shoot("10b-home-stopped");
        }
        finally { Desk.Current = before; }

        // History has every run, the newest at the end.
        real.Click(real.Named<Button>("SidebarHistory"));
        var history = real.Named<ListBox>("SessionHistory");
        Same(4, history.ItemCount, "runs in History");
        real.Click(RowAt(history, 1));
        real.Shoot("11-history");

        // A check that only tells something hasn't passed anything, so there is nothing to count.
        real.Click(Row(real.Named<ListBox>("CategoryList"), "Diagnostics"));
        real.Click(Button(real, "Program crashes"));
        real.Click(real.Named<Button>("MainGo"));
        await Report(real);
        string told = Texts(real);
        Contains(told, "Crashed in the last 7 days: gimp.", "what the check tells");
        True(told.Contains("Everything checked out\nNothing needs fixing.\n", StringComparison.Ordinal), "nothing is counted: " + told);
        real.Shoot("12-information");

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
    internal sealed class HeldDesk(int after) : DemoDesk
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
    private static ToolCategory Area(Control row) => row.DataContext as ToolCategory ?? throw new Exception("The row isn't an area.");
    /// <summary>A part by its name. The search's list and the menus are in windows of their own, so they are found like this.</summary>
    internal static T Part<T>(RealWindow real, string name) where T : Control => real.Window.FindControl<T>(name) ?? throw new Exception("There is no " + name + ".");
    /// <summary>A row by its place. A list only has the rows that can be seen.</summary>
    internal static Control RowAt(ListBox list, int index) => list.ContainerFromIndex(index) ?? throw new Exception(list.Name + " doesn't show row " + index + ".");
    internal static Control Row(ListBox list, string id) => list.ContainerFromItem(list.Items.OfType<ToolCategory>().Single(area => area.Id == id)) ?? throw new Exception("No row for " + id + ".");
    /// <summary>A check in the open area's own list.</summary>
    internal static Button Button(RealWindow real, string title) => real.Named<StackPanel>("AreaMore").GetVisualDescendants().OfType<Button>()
        .FirstOrDefault(button => button.IsEffectivelyVisible && Avalonia.Automation.AutomationProperties.GetName(button) == title) ?? throw new Exception("No button for " + title + ".");

    internal static void True(bool so, string what) { if (!so) throw new Exception("Not so: " + what); }
    internal static void Same<T>(T wanted, T found, string what) { if (!Equals(wanted, found)) throw new Exception($"{what}: wanted {wanted}, found {found}"); }
    internal static void Contains(string text, string part, string what) { if (!text.Contains(part, StringComparison.Ordinal)) throw new Exception($"{what}: \"{part}\" isn't in: {text}"); }
}
