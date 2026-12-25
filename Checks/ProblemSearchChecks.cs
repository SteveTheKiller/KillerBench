using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KillerBench.Services;
using KillerBench.Shell;
using static BenchWindow;

/// <summary>Finds a problem in the window, looks for its cause on a desk where nothing is real, and reads what the window says about it.</summary>
internal static class ProblemSearchChecks
{
    internal static int Run()
    {
        using var desk = WindowsProblemChecks.NoInternet();
        return BenchWindow.Run(desk, window =>
        {
            Reads(window);
            Finds(window);
            Looks(window, desk);
            Tabs(window);
            Records(window);
            GoesOn(window, desk);
            Endings(window, desk);
            OnlyAdvice(window);
            Demo(window, desk);
            Expect(desk.Changed.Count == 0 && desk.Desk.Store.ListOpen().Count == 0, "Nothing was changed by any of it.");
        }, "a problem is found by its words, opens in its own tab, only looks, and its report is in History and can be saved; no area is scored by it.");
    }

    // What is typed stands where the hint stood, and all of it can be read. The box counts its padding twice, except in the Windows 98 theme.
    private static void Reads(MainWindow window)
    {
        var box = Named<TextBox>(window, "TitleSearchBox");
        foreach (var theme in new[] { Theme.SE98, Theme.Dark })
        {
            ThemeManager.Apply(theme);
            box.Text = "";
            Pump(150);
            var hint = Named<TextBlock>(window, "TitleSearchHint");
            double starts = hint.TranslatePoint(new(), box).X;
            box.Text = "gjpq";
            Pump(150);
            var first = box.GetRectFromCharacterIndex(0);
            Expect(Math.Abs(first.Left - starts) <= 3, theme + ": what is typed starts at " + first.Left + " and the hint at " + starts);
            var shown = Find<ScrollViewer>(box).First();
            Expect(shown.ViewportHeight >= first.Height - 0.5, theme + ": the letters need " + first.Height + " and have " + shown.ViewportHeight);
        }
        box.Text = "";
        Pump(100);

        // The window can be as small as this, and the hint is readable to its end in every language and both kinds of letters.
        double width = window.Width;
        window.Width = window.MinWidth;
        foreach (var theme in new[] { Theme.SE98, Theme.Dark })
        {
            ThemeManager.Apply(theme);
            foreach (var locale in Enum.GetValues<Locale>())
            {
                LocaleManager.Apply(locale);
                Invoke(window, "RefreshLanguage");
                Pump(60);
                var hint = Named<TextBlock>(window, "TitleSearchHint");
                var whole = new TextBlock { Text = hint.Text, FontFamily = hint.FontFamily, FontSize = hint.FontSize, FontWeight = hint.FontWeight };
                whole.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
                Expect(hint.ActualWidth >= whole.DesiredSize.Width - 1, theme + ", " + locale + ": the search hint needs " + whole.DesiredSize.Width + " and has " + hint.ActualWidth);
            }
        }
        LocaleManager.Apply(Locale.EnUS);
        Invoke(window, "RefreshLanguage");
        window.Width = width;
        Pump(100);
    }

    private static void Finds(MainWindow window)
    {
        Search(window, "no internet");
        var results = Named<ListBox>(window, "TitleSearchResults");
        var problem = results.Items.Cast<object>().FirstOrDefault(item => Text(item, "Title") == "No Internet access");
        Expect(problem is not null && Text(problem, "Group") == "Problems" && Text(problem, "ArtId") == "Network", "The search lists the problem under Problems, with the picture of its area.");
        foreach (var theme in Enum.GetValues<Theme>())
        {
            ThemeManager.Apply(theme);
            results.SelectedItem = problem;
            Pump(60);
            foreach (var row in Find<ListBoxItem>(results))
                Expect(Find<KillerBench.Controls.AreaIllustration>(row).Single().Stroke is SolidColorBrush picture && row.Foreground is SolidColorBrush text && picture.Color == text.Color,
                    theme + ": the picture has the color of the row's text" + (row.IsSelected ? ", also in the selected row." : "."));
        }
        ThemeManager.Apply(Theme.Dark);
        Search(window, "print queue stuck");
        Expect(results.Items.Cast<object>().Any(item => Text(item, "Title") == "Nothing prints"), "A problem is also found by other words for it.");
        Search(window, "printing");
        Expect(results.Items.Count > 1 && Text(results.Items[0], "Group") != "Problems", "The areas and tools still come first, so Enter opens what it did before.");

        Open(window, "no internet", "No Internet access");
        Expect(Named<ListBox>(window, "WorkspaceNavigation").SelectedItem is ListBoxItem { Tag: "Tools" }, "A problem opens on the Tools page.");
        Same("the open tab", "No Internet access", Tab(window)?.Title);
        Expect(Tab(window) is { IsArea: false, Workflow: null }, "It is neither the area's tab nor a check's.");
        Same("the page's heading and the area under it", "No Internet access, Network", Heading(window));
        Expect(!Named<UIElement>(window, "ToolScroll").IsVisible && !Named<UIElement>(window, "AreaCheckScroll").IsVisible, "Neither the options of a check nor the area's list show under it.");
        string page = Lines(window, "PageBody");
        Expect(page.Contains("DHCP Client", StringComparison.Ordinal) && page.Contains("IP Helper", StringComparison.Ordinal), "The page says what will be checked: " + page);
        Expect(Named<Button>(window, "MainGo").IsVisible, "It can be started.");
    }

    private static void Looks(MainWindow window, FakeDesk desk)
    {
        var answer = desk.Answer;
        using var hold = new ManualResetEventSlim();
        desk.Answer = (probe, values) => { hold.Wait(TimeSpan.FromSeconds(20)); return answer(probe, values); };
        Click(Named<Button>(window, "MainGo"));
        Pump(200);
        Expect(Tab(window) is { IsRunning: true } && Named<Button>(window, "CancelButton").IsEnabled && !Named<ListBox>(window, "WorkspaceNavigation").IsEnabled, "While it looks, its tab says so, Stop works and the pages are locked.");
        Expect(!Named<TextBox>(window, "TitleSearchBox").IsEnabled, "Nothing else can be searched meanwhile.");
        hold.Set();
        Finish(window);
        desk.Answer = answer;
        Same("only the problem's own steps were read", "Dhcp,Dnscache,NlaSvc,netprofm,iphlpsvc", string.Join(",", desk.Seen.Select(line => line.Replace("service.check ", ""))));

        Same("the report's title", "No Internet access", Named<TextBlock>(window, "EvidenceTitle").Text);
        var lines = Report(window);
        Same("headline", "2 problems found", lines.ElementAtOrDefault(0));
        Same("explanation", "KillerBench can fix 1 of them. The rest need a look from you.", lines.ElementAtOrDefault(1));
        Expect(lines.ElementAtOrDefault(2)?.StartsWith("No Internet access, checked at ", StringComparison.Ordinal) == true, "It says what was checked and when: " + lines.ElementAtOrDefault(2));
        Expect(lines.Any(line => line.Contains("the check Network looks at", StringComparison.Ordinal)), "The next step is in the report.");
        Same("rows", "Can fix | IP Helper is stopped.\nNeeds a look | DNS Client is disabled by policy.\nCouldn't check | This couldn't be checked: This test doesn't answer that.\nClear | DHCP Client runs.\nInformation | Network List Service starts when it is needed.", Rows(window));
        Same("buttons", "Review Network repair, Check again", Buttons(window));
    }

    private static void Tabs(MainWindow window)
    {
        var tabs = Named<ListBox>(window, "CheckTabs");
        var problem = Tab(window);
        Invoke(window, "OpenCheck", WorkflowKind.Printing);
        Pump(150);
        Expect(Tab(window) is { Workflow.Kind: WorkflowKind.Printing } && !Named<UIElement>(window, "TerminalPanel").IsVisible && !Named<UIElement>(window, "PageScroll").IsVisible, "A check still opens as before.");
        Same("its heading and the area under it", "Printing, Devices", Heading(window));
        tabs.SelectedItem = problem;
        Pump(150);
        Expect(Named<UIElement>(window, "TerminalPanel").IsVisible && Report(window).FirstOrDefault() == "2 problems found", "Coming back to the problem brings its report back.");
        Same("and its heading", "No Internet access, Network", Heading(window));
        Invoke(window, "RefreshLanguage");
        Pump(100);
        Expect(Tab(window) == problem && Report(window).FirstOrDefault() == "2 problems found", "A change of language keeps the tab and the report.");
        Same("and the heading", "No Internet access, Network", Heading(window));
        Open(window, "no internet", "No Internet access");
        Expect(Tab(window) == problem && tabs.Items.Cast<CheckTab>().Count(tab => tab.Title == "No Internet access") == 1, "Searching for it again doesn't open it twice.");
        Expect(Named<Button>(window, "CheckResultsButton").IsVisible, "Its report can be opened from its page.");
        Click(Named<Button>(window, "CheckResultsButton"));
        Pump(100);
        Expect(Named<UIElement>(window, "TerminalPanel").IsVisible && Report(window).FirstOrDefault() == "2 problems found", "And that is the report that opens.");
    }

    private static void Records(MainWindow window)
    {
        Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 2;
        Pump(200);
        var history = Named<ListBox>(window, "SessionHistory");
        var entry = history.Items.Cast<object>().LastOrDefault();
        Expect(entry is not null && Text(entry, "Label").StartsWith("No Internet access · ", StringComparison.Ordinal) && Text(entry, "Summary") == "2 problems found", "History lists it with what came out: " + entry);
        Same("with every step", "Repairable IP Helper|Attention DNS Client", string.Join("|", ((System.Collections.IEnumerable?)entry?.GetType().GetProperty("Checks", Any)?.GetValue(entry) ?? Array.Empty<object>())
            .Cast<object>().Select(check => Text(check, "State") + " " + Text(check, "Name")).Take(2)));
        var picker = Invoke(window, "CreateExportPicker") as KillerBench.Controls.FileDialog;
        Expect(picker?.Filter.Contains("*.html", StringComparison.Ordinal) == true && picker.Filter.Contains("*.txt", StringComparison.Ordinal) && !picker.Filter.Contains("*.json", StringComparison.Ordinal), "It can be saved as a page and as text: " + picker?.Filter);
        string html = Invoke(window, "PageExport", true) as string ?? "", text = Invoke(window, "PageExport", false) as string ?? "";
        Expect(html.Contains("<h2>No Internet access</h2>", StringComparison.Ordinal) && html.Contains("IP Helper is stopped.", StringComparison.Ordinal) && text.Contains("No Internet access", StringComparison.Ordinal), "What is saved is about the problem.");

        // A look at one problem says nothing about a whole area.
        foreach (object area in Named<ItemsControl>(window, "SystemAreas").Items)
            Expect(area.GetType().GetProperty("Score")?.GetValue(area) is null, Text(area, "Title") + " isn't scored by a problem.");
        Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 1;
        Pump(150);
    }

    private static void GoesOn(MainWindow window, FakeDesk desk)
    {
        Open(window, "no internet", "No Internet access");
        Click(Named<Button>(window, "CheckResultsButton"));
        Pump(100);
        int before = desk.Seen.Count;
        Click(Find<Button>(Named<Panel>(window, "ReportContent")).Single(button => button.Content is "Check again"));
        Finish(window);
        Expect(desk.Seen.Count == before + 5 && Tab(window) is { Title: "No Internet access" }, "Check again looks for the same problem again.");
        Click(Find<Button>(Named<Panel>(window, "ReportContent")).Single(button => button.Content is "Review Network repair"));
        Pump(150);
        Expect(Tab(window) is { Workflow.Kind: WorkflowKind.Network } && !Named<UIElement>(window, "TerminalPanel").IsVisible && Named<CheckBox>(window, "MainAutoRepair").IsChecked != true, "The repair opens the check it belongs to, and nothing is ticked there.");
    }

    private static void Endings(MainWindow window, FakeDesk desk)
    {
        var answer = desk.Answer;
        desk.Answer = (_, _) => FakeDesk.Says("Clear", "It runs.");
        Open(window, "nothing prints", "Nothing prints");
        Click(Named<Button>(window, "MainGo"));
        Finish(window);
        var lines = Report(window);
        Same("all clear is no cause", "No cause found", lines.ElementAtOrDefault(0));
        Expect(lines.Any(line => line.Contains("print a test page", StringComparison.Ordinal)), "The next step says how to go on.");
        Same("and there is nothing to fix", "Check again", Buttons(window));

        using var reached = new ManualResetEventSlim();
        using var stopped = new ManualResetEventSlim();
        desk.Answer = (_, _) => { reached.Set(); stopped.Wait(TimeSpan.FromSeconds(20)); return FakeDesk.Says("Clear", "It runs."); };
        Open(window, "no internet", "No Internet access");
        Click(Named<Button>(window, "MainGo"));
        for (int i = 0; i < 100 && !reached.IsSet; i++) Pump(20);
        Click(Named<Button>(window, "CancelButton"));
        stopped.Set();
        Finish(window);
        Same("a look that was stopped", "Nothing wrong found so far", Report(window).ElementAtOrDefault(0));
        desk.Answer = answer;
    }

    private static void OnlyAdvice(MainWindow window)
    {
        Open(window, "clock is wrong", "Clock is wrong");
        Expect(!Named<Button>(window, "MainGo").IsVisible, "There is nothing to start where nothing can be checked.");
        Expect(Lines(window, "PageBody").Contains("the small battery inside it is dead", StringComparison.Ordinal), "The advice is on the page.");
        Click(Find<Button>(Named<Panel>(window, "PageMore")).First());
        Pump(150);
        Expect(Tab(window) is { Workflow.Kind: WorkflowKind.TimeService }, "Its first card opens the check that the advice names.");
        Open(window, "foxit", "Foxit keeps updating itself");
        Expect(!Named<Button>(window, "MainGo").IsVisible, "A repair that wants a value first can't be looked at from here.");
        var tabs = Named<ListBox>(window, "CheckTabs");
        var close = (FrameworkElement)tabs.ItemContainerGenerator.ContainerFromItem(tabs.SelectedItem);
        Click(Find<Button>(close).Single(button => button.Name == "CheckTabClose"));
        Pump(100);
        Expect(tabs.Items.Cast<CheckTab>().All(tab => tab.Title != "Foxit keeps updating itself") && tabs.SelectedItem is CheckTab, "Its tab closes like any other.");
    }

    private static void Demo(MainWindow window, FakeDesk desk)
    {
        var mode = typeof(KillerBench.App).GetProperty("DemoMode") ?? throw new MissingMemberException(nameof(KillerBench.App), "DemoMode");
        mode.SetValue(null, true);
        try
        {
            int before = desk.Seen.Count;
            Open(window, "no internet", "No Internet access");
            Click(Named<Button>(window, "MainGo"));
            Finish(window);
            Expect(desk.Seen.Count == before && Rows(window).Contains("Demo: ", StringComparison.Ordinal) && Report(window).FirstOrDefault() == "1 problem found", "The demo reads nothing and says that it is one: " + Rows(window));

            // This problem stands in the area that starts with the full scan, so the scan is already the chosen check when Home starts it.
            Open(window, "memory is full", "PC is slow and memory is full");
            before = desk.Seen.Count;
            Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 0;
            Pump(150);
            Click(Named<Button>(window, "OverviewCheckButton"));
            Pump(150);
            Expect(Tab(window) is { Workflow.Kind: WorkflowKind.CommonProblems }, "Home's scan opens its own tab, not the problem that was open: " + Tab(window)?.Title);
            if (Field(window, "readCancellation") is not null) Click(Named<Button>(window, "CancelButton"));
            Finish(window);
            Expect(desk.Seen.Count == before, "And it doesn't look for the problem.");
        }
        finally { mode.SetValue(null, false); }
    }
}
