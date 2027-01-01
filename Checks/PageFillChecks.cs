using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using KillerBench.Controls;
using KillerBench.Engine.Core.Symptoms;
using KillerBench.Engine.Evidence;
using KillerBench.Engine.Workflows;
using KillerBench.Services;
using KillerBench.Shell;
using static BenchWindow;

/// <summary>Pages say what they lead on to in the room that is left, at every size of the window, and those cards open what they name.</summary>
internal static class PageFillChecks
{
    private static readonly (double Width, double Height)[] Sizes = [(940, 793), (800, 500), (1600, 1000)];

    internal static int Run()
    {
        using var desk = WindowsProblemChecks.NoInternet();
        string saved = Path.Combine(Path.GetTempPath(), "KillerBench-page-fill-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(saved);
        try
        {
            return BenchWindow.Run(desk, window =>
            {
                History(window);
                Settles(window);
                Problem(window);
                Repair(window);
                Check(window);
                Edges(window);
                Areas(window, desk);
                Details(window);
                Pages(window, desk);
                Locks(window);
                Opens(window);
                Runs(window, desk);
                Saved(window, saved);
                Checked(window, desk);
                Expect(desk.Changed.Count == 0, "Nothing was changed by any of it.");
            }, "every page fills its pane with what a person may want next, shows no half rows, and its cards open what they name.");
        }
        finally
        {
            MainWindow.SavedResults = null;
            Directory.Delete(saved, true);
        }
    }

    private static void History(MainWindow window)
    {
        Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 2;
        Pump(150);
        Fills(window, "An empty History", "HistoryScroll", "HistoryMore");
        Same("what stands in an empty History", "What is getting in your way?, Problems", string.Join(", ", Groups(window, "HistoryMore").Select(group => group.Title)));
    }

    // A scroll bar takes width from the page, and that must not take the row away again for which it came. With these texts it happens at
    // heights that a person can't reach, and with other texts it happens at others.
    private static void Settles(MainWindow window)
    {
        int passes = 0;
        void Count(object? sender, EventArgs e) => passes++;
        double lowest = window.MinHeight;
        window.MinHeight = 300;
        foreach (double width in new[] { 800d, 940 })
            for (double height = 364; height <= 520 && passes < 10; height += 4)
            {
                (window.Width, window.Height) = (width, height);
                Pump(60);
                window.LayoutUpdated += Count;
                passes = 0;
                Pump(40);
                window.LayoutUpdated -= Count;
                Expect(passes < 10, "History comes to rest at " + width + " x " + height + ", and was laid out " + passes + " more times.");
            }
        window.MinHeight = lowest;
        Size(window, Sizes[0]);
    }

    private static void Problem(MainWindow window)
    {
        Open(window, "clock is wrong", "Clock is wrong");
        Fills(window, "A problem with nothing but advice", "PageScroll", "PageMore");
        // Its check has a card with a sentence, so there is no button for the same check above it, and problems of the same area aren't called similar.
        Same("the groups of a problem with nothing but advice", "Checks that go further, Other problems in Repair", string.Join(", ", Groups(window, "PageMore").Select(group => group.Title).Take(2)));
        Expect(!Find<Button>(Named<Panel>(window, "PageBody")).Any(), "Nothing on the page opens twice.");
        Open(window, "no internet", "No Internet access");
        Fills(window, "A problem with several steps", "PageScroll", "PageMore");
        string page = Lines(window, "PageBody");
        Expect(page.Contains("Checks whether the service DHCP Client runs.", StringComparison.Ordinal), "Each step says what it looks at: " + page);
        Expect(page.Contains("If nothing turns up\n", StringComparison.Ordinal) && page.Contains("the check Network looks at", StringComparison.Ordinal), "And the page says where it goes on if that finds nothing: " + page);
        Same("the first group of a problem", "Checks that go further", Groups(window, "PageMore")[0].Title);
        // Another theme has other letters, so it is fitted again.
        foreach (var theme in Enum.GetValues<Theme>())
        {
            ThemeManager.Apply(theme);
            Pump(150);
            Fills(window, "In the theme " + theme + ", a problem", "PageScroll", "PageMore", Sizes[0]);
        }
        ThemeManager.Apply(Theme.Dark);
        Pump(150);
    }

    private static void Repair(MainWindow window)
    {
        Open(window, "drive letter", "Assign a drive letter");
        Fills(window, "A repair", "PageScroll", "PageMore");
        string page = Lines(window, "PageBody");
        Expect(page.Contains("How it goes\nLook\n", StringComparison.Ordinal) && page.Contains("Nothing happens before you select Fix now.", StringComparison.Ordinal), "The page says how the repair goes: " + page);
        Expect(!Find<Button>(Named<Panel>(window, "PageBody")).Any(), "And there is still no way to repair before a look.");
    }

    private static void Check(MainWindow window)
    {
        // One that starts a service, one that only looks, one with many options, one that has many repairs, and the one that runs everything.
        foreach (var kind in new[] { WorkflowKind.StorageService, WorkflowKind.StorageSpaces, WorkflowKind.Privacy, WorkflowKind.WindowsUpdate, WorkflowKind.CommonProblems })
        {
            Invoke(window, "OpenCheck", kind);
            Pump(150);
            Fills(window, "The check " + kind, "ToolScroll", "ToolMore");
        }
        Invoke(window, "OpenCheck", WorkflowKind.StorageService);
        Pump(150);
        Same("the heading of a check and the area under it", "Storage Service, Storage", Heading(window));
        Same("what it looks at", "Looks at the service behind the storage settings and external drives.", Named<TextBlock>(window, "CheckAbout").Text);
        Same("what it can fix", "What KillerBench can fix\nStart Storage Service\nWork on drives that Windows has already planned can go on. No drive or file is changed by KillerBench.", Lines(window, "CheckFixes"));
        Same("the first thing it leads on to", "Problems this helps with", Groups(window, "ToolMore")[0].Title);
        Invoke(window, "OpenCheck", WorkflowKind.StorageSpaces);
        Pump(150);
        Same("the fixes of a check that only looks", "", Lines(window, "CheckFixes"));

        // Whoever allows repairs on one check has allowed them there and nowhere else.
        Invoke(window, "OpenCheck", WorkflowKind.StorageService);
        Pump(150);
        var repairs = Named<CheckBox>(window, "MainAutoRepair");
        repairs.IsChecked = true;
        Pump(50);
        Expect(repairs.IsVisible && repairs.IsChecked == true, "Repairs are allowed on this check.");
        Click(Find<Button>(Named<Panel>(window, "ToolMore")).First(card => AutomationProperties.GetName(card) == "Optimize Drives service"));
        Pump(150);
        Same("the page that the card opens", "Optimize Drives service, Storage", Heading(window));
        Expect(repairs.IsVisible && repairs.IsChecked == false, "Repairs that were allowed on one check aren't allowed on the next one.");
    }

    // What the areas with few problems of their own list. The others are only asked whether everything belongs there.
    private static readonly Dictionary<string, string> Listed = new(StringComparer.Ordinal)
    {
        ["Privacy"] = "",
        ["BitLocker"] = "",
        ["Onboarding"] = "",
        ["Maintenance"] = "Problems this helps with: Signed in with a temporary profile, Profile will not load at sign-in, Scheduled tasks do not run",
        ["Storage"] = "Problems: External drive does not appear, Storage settings will not open, Optimize Drives will not run\nProblems this helps with: Disk is at 100% and everything waits",
        ["Updates"] = "Problems: Windows Update is stuck or failing, Windows Update Medic is disabled"
    };

    private static void Areas(MainWindow window, FakeDesk desk)
    {
        var areas = Named<ListBox>(window, "CategoryList");
        var parts = Named<ListBox>(window, "SystemAreas");
        foreach (var area in WindowsBench.List.Areas)
        {
            object choice = areas.Items.Cast<object>().Single(own => Text(own, "Id") == area.Id);
            areas.SelectedItem = choice;
            Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 1;
            Named<ListBox>(window, "CheckTabs").SelectedIndex = 0;
            Pump(150);
            var sizes = area.Id is "Privacy" or "Storage" or "Repair" or "Onboarding" ? Sizes : [Sizes[0]];
            Lists("AreaCheckScroll", "AreaMore", "The area ");

            // The same from Home.
            Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 0;
            parts.SelectedItem = choice;
            Invoke(window, "ShowAreaEvidence");
            Pump(150);
            Lists("AreaEvidencePanel", "AreaSummaryMore", "From Home, the area ");

            void Lists(string scroll, string host, string page)
            {
                bool repairs = WindowsBench.Repairs(area.Id).Count > 0;
                var problems = WindowsBench.Problems(desk.Desk).In(area.Id);
                int own = (repairs ? 2 : 1) + (problems.Count > 0 ? 1 : 0);
                Fills(window, page + area.Id, scroll, host, own, sizes);
                string[] shown = [.. Groups(window, host).Take(own).SelectMany(group => Find<Button>(group.Cards)).Where(card => card.IsVisible).Select(AutomationProperties.GetName)];
                // All of its own problems too, however full the page is: a list that ends early reads as if there were no more.
                Same(page + area.Id + " lists all that it has", string.Join(", ", area.Tools.Select(tool => tool.Title).Concat(problems.Select(problem => problem.Title))), string.Join(", ", shown));
                Expect(repairs == Groups(window, host).Any(group => group.Title == "Repairs"), page + area.Id + " has a heading for its repairs when it has some.");
                Belongs(window, desk, page + area.Id, host, area.Id);
                if (Listed.TryGetValue(area.Id, out string? listed)) Same("the problems on " + page + area.Id, listed, Problems(window, desk, host));
            }
        }
    }

    // A thin area says more about its checks: what each one looks at, and what can be changed there. That is only said, so nothing in it can be clicked.
    private static void Details(MainWindow window)
    {
        var areas = Named<ListBox>(window, "CategoryList");
        foreach (var (area, groups) in new[]
        {
            ("Privacy", ", What it looks at, What you can change here"),
            ("BitLocker", ", Before you encrypt, What KillerBench can fix, What it looks at, What you can change here"),
            ("Onboarding", ", What else a new computer needs, What KillerBench can fix, Onboarding: what it looks at, Computer name: what it looks at"),
            ("Maintenance", ", Problems this helps with, What KillerBench can fix, Cleanup: what it looks at, Profiles: what it looks at")
        })
        {
            areas.SelectedItem = areas.Items.Cast<object>().Single(own => Text(own, "Id") == area);
            Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 1;
            Named<ListBox>(window, "CheckTabs").SelectedIndex = 0;
            Size(window, Sizes[2]);
            string shown = string.Join(", ", Groups(window, "AreaMore").Select(group => group.Title));
            Expect(shown.StartsWith(groups, StringComparison.Ordinal), area + " says what it has: " + shown);
            Expect(Groups(window, "AreaMore").Where(group => group.Title.Contains("looks at", StringComparison.Ordinal) || group.Title.Contains("change here", StringComparison.Ordinal))
                .All(group => !Find<Button>(group.Cards).Any() && group.Cards.Children.Cast<UIElement>().All(line => line.IsVisible)), area + " only says it, and all of it.");
        }
        areas.SelectedItem = areas.Items.Cast<object>().Single(own => Text(own, "Id") == "Privacy");
        Pump(150);
        foreach (string words in new[] { "Camera\nWhether apps may use the camera.", "Clipboard sync\nWhether what you copy also reaches your other devices.", "\nWeb search results\n" })
            Expect(Lines(window, "AreaMore").Contains(words, StringComparison.Ordinal), "Privacy says \"" + words + "\": " + Lines(window, "AreaMore"));
        // The check says the same about itself, under its options.
        Invoke(window, "OpenCheck", WorkflowKind.Privacy);
        Pump(150);
        Same("what the page of the check Privacy says", "What it looks at, What you can change here", string.Join(", ", Groups(window, "ToolMore").Select(group => group.Title)));
        // What an area leads to belongs to each of its checks too, and what the area can fix comes last.
        foreach (var (kind, groups) in new[]
        {
            (WorkflowKind.ComputerName, "What it looks at, What else a new computer needs, More in Onboarding"),
            (WorkflowKind.StorageSpaces, "What it looks at, More in Storage, Other problems in Storage, What KillerBench can fix in Storage")
        })
        {
            Invoke(window, "OpenCheck", kind);
            Size(window, Sizes[2]);
            Same("what the page of the check " + kind + " says", groups, string.Join(", ", Groups(window, "ToolMore").Select(group => group.Title)));
        }
        Size(window, Sizes[0]);
    }

    // The same for the pages of an area: its first check, its first repair and its first problem.
    private static void Pages(MainWindow window, FakeDesk desk)
    {
        foreach (var area in WindowsBench.List.Areas)
        {
            Invoke(window, "OpenCheck", WindowsBench.Workflows(area).First(check => check.Kind != WorkflowKind.CommonProblems).Kind);
            Pump(120);
            Belongs(window, desk, "The first check of " + area.Id, "ToolMore", area.Id);
            if (WindowsBench.Repairs(area.Id) is [var repair, ..])
            {
                Invoke(window, "OpenRepair", WindowsBench.List.Find(repair) ?? throw new InvalidOperationException("There is no repair " + repair + "."));
                Pump(120);
                Belongs(window, desk, "The first repair of " + area.Id, "PageMore", area.Id);
            }
            if (WindowsBench.Problems(desk.Desk).In(area.Id) is not [var problem, ..]) continue;
            Invoke(window, "OpenProblem", problem);
            Pump(120);
            // One that can have the same cause may stand in another area.
            Belongs(window, desk, "The first problem of " + area.Id, "PageMore", area.Id, [.. WindowsBench.Problems(desk.Desk).Like(problem).Select(like => like.Title)]);
        }
        // The full scan goes through the whole computer, and so do its problems.
        Invoke(window, "OpenCheck", WorkflowKind.CommonProblems);
        Pump(120);
        Expect(Problems(window, desk, "ToolMore").Contains("No Internet access", StringComparison.Ordinal), "The full scan leads to the problems of every area: " + Problems(window, desk, "ToolMore"));
    }

    // An area that was opened from Home after a scan. Runs in the demo, because a scan would look at this computer.
    private static void Checked(MainWindow window, FakeDesk desk)
    {
        var mode = typeof(KillerBench.App).GetProperty("DemoMode") ?? throw new InvalidOperationException("The app has no demo mode.");
        mode.SetValue(null, true);
        try
        {
            Size(window, Sizes[0]);
            Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 0;
            Pump(150);
            Click(Named<Button>(window, "OverviewCheckButton"));
            Finish(window);
            var parts = Named<ListBox>(window, "SystemAreas");
            foreach (object part in parts.Items.Cast<object>().ToArray())
            {
                string area = Text(part, "Id");
                Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 0;
                parts.SelectedItem = part;
                Invoke(window, "ShowAreaEvidence");
                Pump(150);
                Belongs(window, desk, "From Home, the checked area " + area, "AreaSummaryMore", area);
            }
        }
        finally { mode.SetValue(null, false); }
    }

    // A review of files or programs locks the tabs without the rest of the window, and then no card may open another page either.
    private static void Locks(MainWindow window)
    {
        Named<ComboBox>(window, "MainWorkflow").IsEnabled = false;
        Expect(!Named<UIElement>(window, "PageMore").IsEnabled && !Named<UIElement>(window, "AreaMore").IsEnabled, "The cards lock with the tabs.");
        Named<ComboBox>(window, "MainWorkflow").IsEnabled = true;
        Expect(Named<UIElement>(window, "PageMore").IsEnabled && Named<UIElement>(window, "AreaMore").IsEnabled, "And they unlock with them.");
    }

    private static void Opens(MainWindow window)
    {
        Open(window, "drive letter", "Assign a drive letter");
        foreach (var kind in new[] { "Problems this helps with", "More in Storage", "Other problems in Storage" })
        {
            Open(window, "drive letter", "Assign a drive letter");
            Size(window, (1600, 1000));
            if (Groups(window, "PageMore").SingleOrDefault(group => group.Title == kind) is not { Cards: { } cards } || Find<Button>(cards).FirstOrDefault(card => card.IsVisible) is not { } card)
            {
                Expect(false, "The page has a card under " + kind + ": " + Lines(window, "PageMore"));
                continue;
            }
            string name = AutomationProperties.GetName(card);
            Click(card);
            Pump(150);
            Expect(Heading(window).StartsWith(name + ",", StringComparison.Ordinal), "The card " + name + " opens its page: " + Heading(window));
        }
        Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 2;
        Pump(150);
        Click(Find<Button>(Groups(window, "HistoryMore")[0].Cards).First());
        Pump(150);
        Expect(Tab(window) is { Workflow.Kind: WorkflowKind.StartupPerformance }, "A card in History opens the check for what is in the way, and doesn't run it.");
    }

    private static void Runs(MainWindow window, FakeDesk desk)
    {
        Size(window, Sizes[0]);
        Open(window, "no internet", "No Internet access");
        var answer = desk.Answer;
        using var hold = new ManualResetEventSlim();
        desk.Answer = (probe, values) => { hold.Wait(TimeSpan.FromSeconds(20)); return answer(probe, values); };
        Click(Named<Button>(window, "MainGo"));
        Pump(200);
        Expect(new[] { "PageMore", "ReportMore", "HistoryMore" }.SelectMany(host => Find<Button>(Named<Panel>(window, host))).All(card => !card.IsEnabled), "While something runs, no card opens another page.");
        hold.Set();
        Finish(window);
        desk.Answer = answer;
        Expect(Named<UIElement>(window, "ReportMore").IsEnabled, "Afterward they do.");
        Fills(window, "A problem's report", "ReportScroll", "ReportMore");

        // What a card names has run now, and it says how that went.
        var like = Named<StackPanel>(window, "ReportMore");
        Expect(!Lines(window, "ReportMore").Contains("No Internet access", StringComparison.Ordinal), "A report doesn't lead to itself: " + Lines(window, "ReportMore"));
        Expect(like.IsVisible, "The report leads on.");
        Open(window, "network shares", "Network shares are unreachable");
        Size(window, (1600, 1000));
        Expect(Lines(window, "PageMore").Contains("2 problems found, checked at ", StringComparison.Ordinal), "The card of a problem that ran says how it went: " + Lines(window, "PageMore"));

        Size(window, Sizes[0]);
        Open(window, "drive letter", "Assign a drive letter");
        Click(Named<Button>(window, "MainGo"));
        Finish(window);
        Fills(window, "A repair's report", "ReportScroll", "ReportMore");
        Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 2;
        Pump(150);
        Fills(window, "History with results", "HistoryScroll", "HistoryMore");
    }

    private static void Saved(MainWindow window, string folder)
    {
        WorkflowResult Result(WorkflowKind kind, int day) => new(kind, "Fixture", new(2026, 12, day, 12, 0, 0, TimeSpan.Zero), "Needs attention", [new("Fixture check", CheckState.Information, "Kept")], [], "");
        void Write(string name, string text, int day)
        {
            string file = Path.Combine(folder, name);
            File.WriteAllText(file, text);
            File.SetLastWriteTimeUtc(file, new(2026, 12, day, 12, 0, 0, DateTimeKind.Utc));
        }
        Write("workflow-1.json", JsonSerializer.Serialize(Result(WorkflowKind.Vitals, 1), Capture.JsonOptions), 1);
        Write("workflow-2.json", JsonSerializer.Serialize(Result(WorkflowKind.Storage, 2), Capture.JsonOptions), 2);
        Write("workflow-3.json", "{", 3);
        Write("notes.json", "{}", 4);
        MainWindow.SavedResults = folder;
        Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 1;
        Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 2;
        Size(window, (1600, 1000));
        for (int i = 0; i < 40 && !Groups(window, "HistoryMore").Any(group => group.Title == "Results from before"); i++) Pump(50);
        var cards = Groups(window, "HistoryMore").Where(group => group.Title == "Results from before").SelectMany(group => Find<Button>(group.Cards)).ToArray();
        Expect(cards.Length == 2 && AutomationProperties.GetName(cards[0]).StartsWith("Storage", StringComparison.Ordinal), "The newest result of an earlier day comes first, and a file that can't be read is left out: " + string.Join("; ", cards.Select(AutomationProperties.GetName)));
        if (cards.Length == 0) return;
        Click(cards[0]);
        Finish(window);
        Expect(Named<UIElement>(window, "TerminalPanel").IsVisible && Report(window).ElementAtOrDefault(0) is { Length: > 0 }, "It opens as a saved result.");
        Expect(!Lines(window, "ReportMore").Contains("Needs attention", StringComparison.Ordinal), "A result from an earlier day is never shown as how something is today.");
    }

    // ---- What is listed ----

    /// <summary>The problems a page leads to, by group, also those that only show in a larger window.</summary>
    private static string Problems(MainWindow window, FakeDesk desk, string hostName)
    {
        var parts = Named<StackPanel>(window, hostName).Children;
        return string.Join("\n", parts.OfType<ColumnsPanel>()
            .Select(cards => (((TextBlock)parts[parts.IndexOf(cards) - 1]).Text, Names: ProblemsIn(cards, desk).ToArray())).Where(group => group.Names.Length > 0)
            .Select(group => group.Text + ": " + string.Join(", ", group.Names.Select(problem => problem.Title))));
    }

    private static IEnumerable<Symptom> ProblemsIn(ColumnsPanel cards, FakeDesk desk) =>
        cards.Children.Cast<UIElement>().SelectMany(Find<Button>).Select(AutomationProperties.GetName).SelectMany(name => desk.Desk.Problems.Symptoms.Where(problem => problem.Title == name));

    /// <summary>A problem belongs to an area when its page stands there, or when a check or a repair of the area helps with it.</summary>
    private static void Belongs(MainWindow window, FakeDesk desk, string page, string hostName, string area, params string[] alike)
    {
        var index = WindowsBench.Problems(desk.Desk);
        var tools = WindowsBench.List.Areas.Single(own => own.Id == area).Tools;
        Same(page + " leads to problems of other areas", "", string.Join(", ", Named<StackPanel>(window, hostName).Children.OfType<ColumnsPanel>().SelectMany(cards => ProblemsIn(cards, desk))
            .Where(problem => WindowsBench.AreaOf(problem) != area && !tools.Any(tool => index.ToolsOf(problem).Contains(tool.Id)) && !alike.Contains(problem.Title)).Select(problem => problem.Title)));
    }

    // A page with more below fades out at the pane's own edge, not somewhere inside it, and it has one scrollbar.
    private static void Edges(MainWindow window)
    {
        Size(window, (940, 500));
        foreach (var theme in new[] { Theme.Dark, Theme.Light, Theme.SE98 })
        {
            ThemeManager.Apply(theme);
            foreach (var (open, name) in new (Action, string)[]
            {
                (() => Invoke(window, "OpenCheck", WorkflowKind.Privacy), "ToolScroll"),
                (() => Open(window, "no internet", "No Internet access"), "PageScroll"),
                (() =>
                {
                    var areas = Named<ListBox>(window, "CategoryList");
                    areas.SelectedItem = areas.Items.Cast<object>().Single(own => Text(own, "Id") == "Storage");
                    Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 1;
                    Named<ListBox>(window, "CheckTabs").SelectedIndex = 0;
                }, "AreaCheckScroll")
            })
            {
                open();
                Pump(200);
                var scroll = Named<ScrollViewer>(window, name);
                scroll.ScrollToTop();
                Pump(100);
                string at = name + " in " + theme + ": ";
                var pane = Named<Border>(window, "ToolCard");
                Rect inside = new(pane.BorderThickness.Left, 0, pane.ActualWidth - pane.BorderThickness.Left - pane.BorderThickness.Right, pane.ActualHeight - pane.BorderThickness.Bottom);
                var shown = Find<ScrollContentPresenter>(scroll).First(part => ReferenceEquals(part.TemplatedParent, scroll));
                // How much is left of the page at the very foot.
                int Left() => shown.OpacityMask is System.Windows.Media.LinearGradientBrush fade ? fade.GradientStops[^1].Color.A : 255;
                Expect(Left() == (theme == Theme.SE98 ? 255 : 0), at + "a page with more below fades out at its foot, and not in 98SE. Left of it is " + Left() + ".");
                Rect faded = shown.TransformToAncestor(pane).TransformBounds(new Rect(shown.RenderSize));
                Expect(Math.Abs(faded.Bottom - inside.Bottom) < 1.1, at + "the fade is " + faded + " and the pane is " + inside + ".");
                var bars = Find<System.Windows.Controls.Primitives.ScrollBar>(scroll).Where(bar => bar.IsVisible && bar.Orientation == Orientation.Vertical).ToArray();
                Expect(bars.Length == 1, at + "the page has " + bars.Length + " scrollbars.");
                scroll.ScrollToBottom();
                Pump(100);
                Expect(Left() == 255, at + "at the end nothing fades at the foot.");
                double foot = ((UIElement)scroll.Content).TransformToAncestor(pane).TransformBounds(new Rect(((UIElement)scroll.Content).RenderSize)).Bottom;
                Expect(inside.Bottom - foot is > 13 and < 16, at + "the page ends " + (inside.Bottom - foot).ToString("0.#") + " above the pane's edge.");
            }
        }
        ThemeManager.Apply(Theme.Dark);
        // The shortcut list scrolls to its card's edge as well.
        double lowest = window.MinHeight;
        TitleTabsChecks.OnSmallScreen(window, 800, 400);   // In a longer language it scrolls in a higher window too.
        Invoke(window, "ToggleShortcutsOverlay");
        Pump(400);
        var list = Named<ScrollViewer>(window, "KsListHostScroll");
        var card = (FrameworkElement)Named<Grid>(window, "ShortcutCardGrid").Children[^1];
        Rect area = list.TransformToAncestor(card).TransformBounds(new Rect(list.RenderSize));
        Expect(list.IsVisible && list.ScrollableHeight > 0, "The shortcut list scrolls in a small window.");
        Expect(area.Left < 1.6 && area.Right > card.ActualWidth - 1.6 && area.Bottom > card.ActualHeight - 1.6, "The shortcut list's scroll area is " + area + " in a card of " + card.RenderSize + ".");
        if (Environment.GetEnvironmentVariable("TITLE_TABS_OUT") is { Length: > 0 } folder) TitleTabsChecks.Save(window, Path.Combine(folder, "keys-low.png"));
        Invoke(window, "ToggleShortcutsOverlay");
        window.MinHeight = lowest;
        Size(window, Sizes[0]);
    }

    // ---- What is measured ----

    private static void Fills(MainWindow window, string page, string scrollName, string hostName, params (double Width, double Height)[] sizes) =>
        Fills(window, page, scrollName, hostName, 1, sizes);

    /// <param name="own">How many of the first groups belong to the page itself, so that they may reach below the pane.</param>
    private static void Fills(MainWindow window, string page, string scrollName, string hostName, int own, (double Width, double Height)[] sizes)
    {
        foreach (var size in sizes.Length > 0 ? sizes : Sizes)
        {
            Size(window, size);
            string at = page + " at " + size.Width + " x " + size.Height + ": ";
            var scroll = Named<ScrollViewer>(window, scrollName);
            var host = Named<StackPanel>(window, hostName);
            Expect(scroll.IsVisible && scroll.ViewportHeight > 0, at + "the page shows.");
            var groups = Groups(window, hostName);
            Expect(groups.Count > 0, at + "it leads on to something.");
            if (groups.Count == 0) continue;
            double free = scroll.ViewportHeight - ((UIElement)scroll.Content).DesiredSize.Height;
            var cards = host.Children.OfType<ColumnsPanel>().SelectMany(panel => panel.Children.Cast<UIElement>()).ToArray();
            int hidden = cards.Count(card => card.Visibility != Visibility.Visible);
            Expect(free <= scroll.ViewportHeight / 6 + 1 || hidden == 0, at + free.ToString("0") + " of " + scroll.ViewportHeight.ToString("0") + " are empty while " + hidden + " cards are left out.");
            // A page that says everything there is to say about it may leave a little more in a large window. Unrelated rows would be worse.
            Expect(free < scroll.ViewportHeight * (hidden == 0 && size.Height >= 1000 ? 0.36 : 1 / 3.0), at + "too much is empty, " + free.ToString("0") + " of " + scroll.ViewportHeight.ToString("0") + ".");
            // Only what fits best may stand below the pane. Of the rest, the last row may reach over its edge where a gap would be left otherwise.
            // What a check looks at is said as a whole or not at all.
            foreach (var card in cards.Where(card => card.IsVisible && Find<Button>(card).Any() && !groups.Take(own).Any(group => group.Cards.Children.Contains(card))))
                Expect(card.TranslatePoint(new(), scroll).Y < scroll.ActualHeight, at + "a card of a later group is out of sight.");
            foreach (var (title, panel) in groups)
                foreach (var row in panel.Children.Cast<UIElement>().Where(card => card.IsVisible).GroupBy(card => Math.Round(card.TranslatePoint(new(), panel).Y)))
                    Expect(Math.Abs(row.Max(card => card.TranslatePoint(new(card.RenderSize.Width, 0), panel).X) - panel.ActualWidth) <= 1, at + "a row under " + title + " ends before the pane does.");
            string[] names = [.. cards.SelectMany(Find<Button>).Select(AutomationProperties.GetName)];
            Expect(names.Distinct(StringComparer.Ordinal).Count() == names.Length, at + "it leads to the same thing twice: " + string.Join("; ", names));
        }
        Size(window, Sizes[0]);
    }

    private static IReadOnlyList<(string Title, ColumnsPanel Cards)> Groups(MainWindow window, string hostName)
    {
        var parts = Named<StackPanel>(window, hostName).Children;
        return [.. parts.OfType<ColumnsPanel>().Where(cards => cards.Children.Cast<UIElement>().Any(card => card.Visibility == Visibility.Visible)).Select(cards => (((TextBlock)parts[parts.IndexOf(cards) - 1]).Text, cards))];
    }

    private static void Size(MainWindow window, (double Width, double Height) size)
    {
        (window.Width, window.Height) = size;
        Pump(150);
    }
}
