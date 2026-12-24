using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using KillerBench.Controls;
using KillerBench.Services;
using KillerBench.Shell;
using KillerFamily.Accessibility;
using static BenchWindow;

/// <summary>The repairs that no check has, in the window: where they are found, that they look first, and that only what a person confirmed is changed.</summary>
internal static class RepairPageChecks
{
    private const string Partitions = "2|1|931.5|NTFS|0A1B2C3D4E5F\n3|2|14.9|exFAT|AABBCCDDEEFF";

    internal static int Run()
    {
        using var desk = new FakeDesk { Elevated = true };
        return BenchWindow.Run(desk, window =>
        {
            InItsArea(window, desk);
            Headings(window);
            Looks(window, desk);
            Asks(window, desk);
            FixesThatOne(window, desk);
            Records(window);
            Numbers(window, desk);
            Endings(window, desk);
            Rights(window, desk);
            FromAProblem(window, desk);
            Demo(window, desk);
        }, "a repair without a check stands in its area, looks first, asks which one and what will change, changes only that, and says how it ended.");
    }

    private static void InItsArea(MainWindow window, FakeDesk desk)
    {
        Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 1;
        Area(window, "Storage");
        // Page by page, PageFillChecks looks at what an area lists and under which headings.
        Expect(Lines(window, "AreaMore").Contains("Repairs\n", StringComparison.Ordinal), "The area lists its repairs under a heading of their own: " + Lines(window, "AreaMore"));
        Click(Find<Button>(Named<Panel>(window, "AreaMore")).Single(card => AutomationProperties.GetName(card) == "Assign a drive letter"));
        Pump(150);
        Expect(Tab(window) is { Title: "Assign a drive letter", IsArea: false, Workflow: null }, "It opens in a tab of its own.");
        Same("the page's heading and the area under it", "Assign a drive letter, Storage", Heading(window));
        Named<ListBox>(window, "CheckTabs").SelectedIndex = 0;
        Pump(100);
        Expect(Heading(window).StartsWith("Storage, ", StringComparison.Ordinal) && !Heading(window).EndsWith("Storage", StringComparison.Ordinal), "The area's own tab has the area's heading and its sentence: " + Heading(window));
        Named<ListBox>(window, "CheckTabs").SelectedIndex = 1;
        Pump(100);
        Same("coming back", "Assign a drive letter, Storage", Heading(window));
        string page = Lines(window, "PageBody");
        Expect(page.Contains("it never takes a letter that is in use.\nCommand: Set-Partition", StringComparison.Ordinal) && page.Contains("Only the drive you choose is changed.", StringComparison.Ordinal), "The page says what it does and where that ends: " + page);
        Expect(Named<Button>(window, "MainGo").IsVisible && Find<Button>(Named<Panel>(window, "PageBody")).Any() is false, "It starts with a look, and there is no way to repair before that.");

        Search(window, "drive letter");
        var results = Named<ListBox>(window, "TitleSearchResults");
        Expect(results.Items.Cast<object>().Any(item => Text(item, "Title") == "Assign a drive letter" && Text(item, "Group") == "Tools" && Text(item, "Detail") == "Storage" && Text(item, "ArtId") == "Storage"), "The search lists it with the tools of its area.");
        Open(window, "drive letter", "Assign a drive letter");
        Expect(Named<ListBox>(window, "CheckTabs").Items.Cast<CheckTab>().Count(tab => tab.Title == "Assign a drive letter") == 1, "And opens the same tab.");
        Expect(desk.Seen.Count == 0 && desk.Changed.Count == 0, "Up to here nothing was read.");
    }

    // Trash Polka's own red is hard to read on its ink, so a page's title, the glyph beside it and the headings are lighter there. Every
    // other theme and accent keeps its own color for them. Under a Windows contrast theme all of them take the system's color.
    private static void Headings(MainWindow window)
    {
        string Of(Brush? brush) => (brush as SolidColorBrush)?.Color.ToString() ?? "nothing";
        string Colors()
        {
            Pump(50);
            var small = Find<TextBlock>(Named<Panel>(window, "PageBody")).Concat(Find<TextBlock>(Named<Panel>(window, "PageMore"))).Where(text => text is { FontSize: 13, IsVisible: true, Margin.Bottom: 5 or 6 } && text.FontWeight == FontWeights.SemiBold).ToArray();
            Expect(small.Length >= 5, "The page has small headings: " + string.Join(", ", small.Select(text => text.Text)));
            var titles = new[] { "OverviewHeadline", "HistoryTitle", "CategoryTitle", "AreaTitle", "EvidenceTitle" }.Select(name => Named<TextBlock>(window, name).Foreground);
            var glyphs = new[] { "HistoryArt", "ToolArt", "SelectedAreaArt" }.Select(name => Named<AreaIllustration>(window, name).Stroke);
            return string.Join(", ", titles.Concat(glyphs).Concat(small.Select(text => text.Foreground)).Select(Of).Distinct());
        }
        var (theme, accent) = (ThemeManager.Current, ThemeManager.AccentChoiceFor(Theme.TrashPolka));
        try
        {
            ThemeManager.Apply(Theme.TrashPolka);
            foreach (var one in Enum.GetValues<Accent>())
            {
                ThemeManager.ApplyAccent(Theme.TrashPolka, one);
                string own = Of(window.FindResource("PrimaryBrush") as Brush);
                if (one == Accent.Red) Same("what isn't a heading in Trash Polka", "#FFD7263D", own);
                Same("the titles, glyphs and headings of Trash Polka in " + one, one == Accent.Red ? "#FFFF5A63" : own, Colors());
            }
            ThemeManager.ApplyAccent(Theme.TrashPolka, Accent.Red);
            HighContrastResources.Refresh(true, Brushes.White, Brushes.Black, Brushes.Navy, Brushes.White);
            try { Same("all of them under a contrast theme", Of(Brushes.Navy), Colors()); }
            finally { HighContrastResources.Refresh(false, Brushes.White, Brushes.Black, Brushes.Navy, Brushes.White); }
            foreach (var other in Enum.GetValues<Theme>().Where(one => one != Theme.TrashPolka))
            {
                ThemeManager.Apply(other);
                Same("the titles, glyphs and headings of " + other, Of(window.FindResource("PrimaryBrush") as Brush), Colors());
            }
        }
        finally { ThemeManager.ApplyAccent(Theme.TrashPolka, accent); ThemeManager.Apply(theme); Pump(50); }
    }

    private static void Looks(MainWindow window, FakeDesk desk)
    {
        bool lettered = false;
        desk.Answer = (probe, _) => probe switch
        {
            "volume.unlettered" => FakeDesk.Says("2", Partitions),
            "list.free-letters" => FakeDesk.Says("2", "G\nH"),
            "volume.partition-letter" => FakeDesk.Says(lettered ? "H" : "none", ""),
            _ => null
        };
        desk.Change = (_, _) =>
        {
            Expect(Field(window, "repairRunning") is true, "While it repairs, the window can't be closed or updated.");
            lettered = true;
            return new(true, true, "Assigned");
        };
        Start(window);
        var lines = Report(window);
        Same("headline", "Repair available", lines.ElementAtOrDefault(0));
        Same("explanation", "There is more than one. Fix it asks which one you mean.", lines.ElementAtOrDefault(1));
        Same("rows", "Can fix | 931.5 GB, NTFS, no drive letter.\nCan fix | 14.9 GB, exFAT, no drive letter.", Rows(window));
        Same("buttons", "Fix it, Check again", Buttons(window));
        Expect(desk.Changed.Count == 0, "A look changes nothing.");
    }

    private static void Asks(MainWindow window, FakeDesk desk)
    {
        ClickReport(window, "Fix it");
        Same("buttons", "Fix now, Cancel", Buttons(window));
        var choices = Choices(window);
        Same("which one", "Disk 2, partition 1; Disk 3, partition 2", string.Join("; ", choices[0].Items.Cast<object>().Select(item => Text(item, "Label"))));
        Expect(Find<TextBlock>(choices[0]).Any(text => text.IsVisible && text.Text == "Disk 2, partition 1"), "The closed list shows the name: " + string.Join("|", Find<TextBlock>(choices[0]).Select(text => text.Text)));
        Same("which letter", "G H", string.Join(" ", choices[1].Items.Cast<object>()));
        Same("what is chosen first", "0 0", choices[0].SelectedIndex + " " + choices[1].SelectedIndex);
        choices[0].SelectedIndex = 1;
        Pump(50);
        string card = Lines(window, "ReportContent");
        Expect(card.Contains("14.9 GB, exFAT, no drive letter.", StringComparison.Ordinal) && card.Contains("it never takes a letter that is in use.",StringComparison.Ordinal), "It says what was picked and what will change.");
        ClickReport(window, "Cancel");
        Same("Cancel goes back", "Fix it, Check again", Buttons(window));
        Expect(desk.Changed.Count == 0, "And changes nothing.");
    }

    private static void FixesThatOne(MainWindow window, FakeDesk desk)
    {
        ClickReport(window, "Fix it");
        var choices = Choices(window);
        choices[0].SelectedIndex = 1;
        choices[1].SelectedItem = "H";
        ClickReport(window, "Fix now");
        Finish(window);
        Same("only what was picked is changed", "volume.assign-letter 3,AABBCCDDEEFF,H,2", string.Join(";", desk.Changed));
        Expect(Field(window, "repairRunning") is false, "Afterwards the window can be closed again.");
        Same("headline", "Fixed", Report(window).ElementAtOrDefault(0));
        Expect(Rows(window).StartsWith("Clear | ", StringComparison.Ordinal), "The row is proven: " + Rows(window));
        Same("nothing is left to fix", "Check again", Buttons(window));
        Expect(Named<TextBlock>(window, "CoverageLabel").Text.Contains("| 1 repairs run |", StringComparison.Ordinal), "The line below counts the repair: " + Named<TextBlock>(window, "CoverageLabel").Text);
        Expect(Tab(window) is { Title: "Assign a drive letter" }, "The report stands under its own tab.");
    }

    private static void Records(MainWindow window)
    {
        string html = Invoke(window, "PageExport", true) as string ?? "";
        Expect(html.Contains("Assign a drive letter", StringComparison.Ordinal) && !html.Contains("Nothing was changed", StringComparison.Ordinal), "A saved repair doesn't say that nothing was changed.");
        Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 2;
        Pump(200);
        var entry = Named<ListBox>(window, "SessionHistory").Items.Cast<object>().LastOrDefault();
        Expect(entry is not null && Text(entry, "Label").StartsWith("Assign a drive letter · ", StringComparison.Ordinal) && Text(entry, "Summary") == "Fixed", "History lists it with what came out: " + entry);
        foreach (object area in Named<ItemsControl>(window, "SystemAreas").Items)
            Expect(area.GetType().GetProperty("Score")?.GetValue(area) is null, Text(area, "Title") + " isn't scored by a repair.");
        Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 1;
        Pump(150);
    }

    private static void Numbers(MainWindow window, FakeDesk desk)
    {
        int before = desk.Changed.Count;
        string mtu = "1200";
        desk.Answer = (probe, _) => probe switch { "list.interfaces" => FakeDesk.Says("1", "Office VPN|IPv6|1200"), "netip.mtu" => FakeDesk.Says(mtu, mtu), _ => null };
        desk.Change = (_, values) => { mtu = "1400"; return new(true, true, ""); };
        Open(window, "interface mtu", "Set an interface MTU");
        Start(window);
        Same("a single one needs no choice", "KillerBench can fix this for you.", Report(window).ElementAtOrDefault(1));
        ClickReport(window, "Fix it");
        Expect(Choices(window).Count == 0 && Lines(window, "ReportContent").Contains("•  Office VPN, IPv6", StringComparison.Ordinal), "The only one is named.");
        var number = Find<TextBox>(Named<Panel>(window, "ReportContent")).Single();
        Same("the usual value", "1500", number.Text);
        number.Text = "99999";
        Pump(50);
        Expect(Find<Button>(Named<Panel>(window, "ReportContent")).Single(button => button.Content is "Fix now").IsEnabled is false, "A number that can't be right can't be sent.");
        number.Text = "1400";
        Pump(50);
        ClickReport(window, "Fix now");
        Finish(window);
        Same("the number arrives", "netip.mtu-set IPv6,1400,Office VPN", string.Join(";", desk.Changed.Skip(before)));
        Same("and is proven", "Fixed", Report(window).ElementAtOrDefault(0));
    }

    private static void Endings(MainWindow window, FakeDesk desk)
    {
        desk.Answer = (_, _) => FakeDesk.Says("Direct", "Direct access (no proxy server).");
        Open(window, "winhttp proxy", "Reset the WinHTTP proxy");
        Start(window);
        Same("nothing to repair", "Nothing to repair here", Report(window).ElementAtOrDefault(0));
        Same("nothing to press", "Check again", Buttons(window));

        bool cleared = false;
        desk.Answer = (_, _) => cleared ? new PrimitiveResult(true, null, "") : FakeDesk.Says("Minimal", "safeboot Minimal");
        desk.Change = (_, _) => { cleared = true; return new(true, true, "") { RestartRequired = true }; };
        Open(window, "safe mode boot", "Clear a stuck Safe Mode boot flag");
        Start(window);
        ClickReport(window, "Fix it");
        ClickReport(window, "Fix now");
        Finish(window);
        Same("a restart is needed", "Restart required", Report(window).ElementAtOrDefault(0));
        Same("nothing more to press", "Check again", Buttons(window));

        // The command cleared the queue and then said that it couldn't. Nobody knows, and the window says so.
        desk.Answer = (_, _) => FakeDesk.Says("3", "3 files");
        desk.Change = (_, _) => new(true, false, "", "The spooler did not start again.");
        Open(window, "print spool", "Clear the print spool");
        Start(window);
        ClickReport(window, "Fix it");
        ClickReport(window, "Fix now");
        Finish(window);
        Same("nobody knows how it ended", "Verification incomplete", Report(window).ElementAtOrDefault(0));
        Same("and it isn't started again", "Unfinished repairs, Check again", Buttons(window));

        desk.Answer = (_, _) => null;
        Open(window, "disabled network adapter", "Enable a disabled network adapter");
        Start(window);
        Same("what can't be read isn't fine", "Could not determine", Report(window).ElementAtOrDefault(0));
        Same("and isn't offered", "Check again", Buttons(window));
    }

    private static void Rights(MainWindow window, FakeDesk desk)
    {
        int before = desk.Changed.Count;
        desk.Elevated = false;
        desk.Answer = (_, _) => FakeDesk.Says("1", "HiberbootEnabled 1");
        Open(window, "fast startup", "Disable Fast Startup");
        Expect(Lines(window, "PageBody").Contains("Run KillerBench as administrator", StringComparison.Ordinal), "The page says that it needs an administrator.");
        Start(window);
        Same("it was found", "Repair available", Report(window).ElementAtOrDefault(0));
        Expect(Report(window).ElementAtOrDefault(1)?.StartsWith("Run KillerBench as administrator", StringComparison.Ordinal) == true, "And how to repair it: " + Report(window).ElementAtOrDefault(1));
        Same("without the rights it isn't offered", "Check again", Buttons(window));
        // Windows doesn't let this one be looked at without the rights either.
        desk.Answer = (_, _) => PrimitiveResult.Unavailable("Access is denied.");
        Open(window, "fast startup", "Disable Fast Startup");
        Start(window);
        Same("it can't be told", "Could not determine", Report(window).ElementAtOrDefault(0));
        Expect(Report(window).ElementAtOrDefault(1)?.StartsWith("Run KillerBench as administrator", StringComparison.Ordinal) == true, "And the report says what would help: " + Report(window).ElementAtOrDefault(1));

        desk.Elevated = desk.OtherAccount = true;
        int seen = desk.Seen.Count;
        Open(window, "quick access", "Reset Quick Access history");
        Expect(Lines(window, "PageBody").Contains("without administrator rights", StringComparison.Ordinal), "The page says that this belongs to the person who is signed in.");
        Start(window);
        Same("another account's things", "Start KillerBench normally for this one", Report(window).ElementAtOrDefault(0));
        Expect(desk.Seen.Count == seen && desk.Changed.Count == before, "are neither read nor changed.");
        desk.OtherAccount = false;
    }

    private static void FromAProblem(MainWindow window, FakeDesk desk)
    {
        // Nothing can be looked at here before it is said which product is meant, so the problem's page leads there.
        Open(window, "foxit", "Foxit keeps updating itself");
        Click(Find<Button>(Named<Panel>(window, "PageMore")).Single(card => System.Windows.Automation.AutomationProperties.GetName(card) == "Turn off Foxit automatic updates"));
        Pump(150);
        Expect(Tab(window) is { Title: "Turn off Foxit automatic updates" }, "A problem's page opens the repair that its advice names.");

        desk.Answer = (_, _) => FakeDesk.Says("Clear", "It runs.");
        Open(window, "code 43", "A device shows a problem code");
        Start(window);
        Expect(Buttons(window).Contains("Restart one device...", StringComparison.Ordinal), "A problem's report opens the repair that wants to be told which one: " + Buttons(window));
        ClickReport(window, "Restart one device...");
        Expect(Tab(window) is { Title: "Restart one device" } && !Named<UIElement>(window, "TerminalPanel").IsVisible, "And lands on its page.");

        desk.Answer = (_, _) => FakeDesk.Says("1", "HiberbootEnabled 1");
        int before = desk.Changed.Count;
        Open(window, "quick access broken", "Quick Access or jump lists are broken");
        Start(window);
        ClickReport(window, "Reset Quick Access history...");
        Expect(Tab(window) is { Title: "Reset Quick Access history" } && desk.Changed.Count == before, "What a problem finds is repaired from the repair's own page, never from there.");
    }

    private static void Demo(MainWindow window, FakeDesk desk)
    {
        var mode = typeof(KillerBench.App).GetProperty("DemoMode") ?? throw new MissingMemberException("App.DemoMode");
        mode.SetValue(null, true);
        desk.Elevated = false;
        try
        {
            int seen = desk.Seen.Count, changed = desk.Changed.Count;
            Open(window, "drive letter", "Assign a drive letter");
            Start(window);
            ClickReport(window, "Fix it");
            ClickReport(window, "Fix now");
            Finish(window);
            Same("the demo acts it out", "Fixed", Report(window).ElementAtOrDefault(0));
            Expect(Rows(window).Contains("Demo: ", StringComparison.Ordinal) && desk.Seen.Count == seen && desk.Changed.Count == changed, "It reads and changes nothing, and says that it is a demo.");
        }
        finally { mode.SetValue(null, false); }
    }

    private static void Area(MainWindow window, string id)
    {
        var areas = Named<ListBox>(window, "CategoryList");
        areas.SelectedItem = areas.Items.Cast<object>().Single(area => Text(area, "Id") == id);
        Pump(200);
        // The area may be the one of the page that is open, and then choosing it again changes nothing.
        Invoke(window, "SelectAreaTab");
        Pump(100);
    }

    private static List<ComboBox> Choices(MainWindow window) => [.. Find<ComboBox>(Named<Panel>(window, "ReportContent")).Where(box => box.IsVisible)];

    private static void Start(MainWindow window)
    {
        Click(Named<Button>(window, "MainGo"));
        Finish(window);
    }
}
