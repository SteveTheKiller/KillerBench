using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using KillerBench.Services;
using KillerBench.Shell;

/// <summary>Finds a problem in the real window on the isolated desktop, looks for its cause on a desk where nothing is real, and reads what the window says about it.</summary>
internal static class ProblemSearchChecks
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly List<string> Failures = [];

    internal static int Run()
    {
        IsolatedDesktop.Verify();
        var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(application.Dispatcher));
        foreach (string resource in new[] { "Themes/Black.xaml", "Controls/Controls.xaml", "Themes/Instrument.xaml", "Strings/en-US.xaml" })
            application.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/KillerBench;component/" + resource, UriKind.Relative) });
        ThemeManager.Initialize();
        ThemeManager.SetSetting = (_, _) => { };
        ThemeManager.Apply(Theme.Dark);
        using var desk = WindowsProblemChecks.NoInternet();
        MainWindow.OpenDesk = () => desk.Desk;
        var window = new MainWindow
        {
            ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual,
            Left = SystemParameters.VirtualScreenLeft - 3000, Top = SystemParameters.VirtualScreenTop, Width = 1100, Height = 800
        };
        try
        {
            window.Show();
            Pump(500);
            Finds(window);
            Looks(window, desk);
            Tabs(window);
            Records(window);
            GoesOn(window, desk);
            Endings(window, desk);
            OnlyAdvice(window);
            Demo(window, desk);
            Expect(desk.Changed.Count == 0 && desk.Desk.Store.ListOpen().Count == 0, "Nothing was changed by any of it.");
        }
        // What went wrong before says more than the button that wasn't there because of it.
        catch (Exception error) { Failures.Add(error.ToString()); }
        finally { window.Close(); application.Shutdown(); }
        if (Failures.Count > 0) throw new InvalidOperationException("FAILED:" + Environment.NewLine + string.Join(Environment.NewLine, Failures));
        Console.WriteLine("PASS: a problem is found by its words, opens in its own tab, only looks, and its report is in History and can be saved; no area is scored by it.");
        return 0;
    }

    private static void Finds(MainWindow window)
    {
        Search(window, "no internet");
        var results = Named<ListBox>(window, "TitleSearchResults");
        var problem = results.Items.Cast<object>().FirstOrDefault(item => Text(item, "Title") == "No Internet access");
        Expect(problem is not null && Text(problem, "Group") == "Problems" && Text(problem, "ArtId") == "Network", "The search lists the problem under Problems, with the picture of its area.");
        Search(window, "print queue stuck");
        Expect(results.Items.Cast<object>().Any(item => Text(item, "Title") == "Nothing prints"), "A problem is also found by other words for it.");
        Search(window, "printing");
        Expect(results.Items.Count > 1 && Text(results.Items[0], "Group") != "Problems", "The areas and tools still come first, so Enter opens what it did before.");

        Open(window, "no internet", "No Internet access");
        Expect(Named<ListBox>(window, "WorkspaceNavigation").SelectedItem is ListBoxItem { Tag: "Tools" }, "A problem opens on the Tools page.");
        Same("the open tab", "No Internet access", Tab(window)?.Title);
        Expect(Tab(window) is { IsArea: false, Workflow: null }, "It is neither the area's tab nor a check's.");
        Same("the page stands in its area", "Network", Named<TextBlock>(window, "CategoryTitle").Text);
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
        Expect(lines.Any(line => line.Contains("run the Network workflow", StringComparison.Ordinal)), "The next step is in the report.");
        Same("rows", "Can fix | IP Helper is stopped.\nNeeds a look | DNS Client is disabled by policy.\nCouldn't check | Evidence is incomplete: This test doesn't answer that.\nClear | DHCP Client runs.\nInformation | Network List Service starts when it is needed.", Rows(window));
        Same("buttons", "Review Network repair, Check again", Buttons(window));
    }

    private static void Tabs(MainWindow window)
    {
        var tabs = Named<ListBox>(window, "CheckTabs");
        var problem = Tab(window);
        Invoke(window, "OpenCheck", WorkflowKind.Printing);
        Pump(150);
        Expect(Tab(window) is { Workflow.Kind: WorkflowKind.Printing } && !Named<UIElement>(window, "TerminalPanel").IsVisible && !Named<UIElement>(window, "PageScroll").IsVisible, "A check still opens as before.");
        Same("its area", "Devices", Named<TextBlock>(window, "CategoryTitle").Text);
        tabs.SelectedItem = problem;
        Pump(150);
        Expect(Named<UIElement>(window, "TerminalPanel").IsVisible && Report(window).FirstOrDefault() == "2 problems found", "Coming back to the problem brings its report back.");
        Same("and its area", "Network", Named<TextBlock>(window, "CategoryTitle").Text);
        Invoke(window, "RefreshLanguage");
        Pump(100);
        Expect(Tab(window) == problem && Report(window).FirstOrDefault() == "2 problems found", "A change of language keeps the tab and the report.");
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
        Same("with every step", "Repairable IP Helper availability|Attention DNS Client availability", string.Join("|", ((System.Collections.IEnumerable?)entry?.GetType().GetProperty("Checks", Any)?.GetValue(entry) ?? Array.Empty<object>())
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
        Expect(Lines(window, "PageBody").Contains("CMOS battery", StringComparison.Ordinal), "The advice is on the page.");
        Click(Find<Button>(Named<Panel>(window, "PageBody")).Single());
        Pump(150);
        Expect(Tab(window) is { Workflow.Kind: WorkflowKind.TimeService }, "Its button opens the check that the advice names.");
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
        var mode = typeof(KillerBench.App).GetProperty("DemoMode")!;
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
            if (typeof(MainWindow).GetField("readCancellation", Any)?.GetValue(window) is not null) Click(Named<Button>(window, "CancelButton"));
            Finish(window);
            Expect(desk.Seen.Count == before, "And it doesn't look for the problem.");
        }
        finally { mode.SetValue(null, false); }
    }

    private static void Search(MainWindow window, string words)
    {
        Named<TextBox>(window, "TitleSearchBox").Text = words;
        for (int i = 0; i < 40; i++)
        {
            Pump(50);
            if (Named<ListBox>(window, "TitleSearchResults").ItemsSource is not null) return;
        }
        Expect(false, "The search answers for " + words);
    }

    private static void Open(MainWindow window, string words, string title)
    {
        Search(window, words);
        var results = Named<ListBox>(window, "TitleSearchResults");
        // Without the problem's tab, Start would run a real check of this computer.
        results.SelectedItem = results.Items.Cast<object>().FirstOrDefault(item => Text(item, "Title") == title)
            ?? throw new InvalidOperationException("The search for " + words + " doesn't list " + title + ".");
        Invoke(window, "OpenSearchDestination");
        Pump(150);
    }

    private static void Finish(MainWindow window)
    {
        for (int i = 0; i < 200; i++)
        {
            Pump(50);
            if (typeof(MainWindow).GetField("readCancellation", Any)?.GetValue(window) is null) { Pump(100); return; }
        }
        Expect(false, "The look ends.");
    }

    private static CheckTab? Tab(MainWindow window) => Named<ListBox>(window, "CheckTabs").SelectedItem as CheckTab;

    private static string[] Report(MainWindow window) => [.. Find<TextBlock>(Named<Panel>(window, "ReportContent")).Where(text => text.Parent is StackPanel).Select(text => text.Text)];

    private static string Rows(MainWindow window) => Find<Grid>(Named<Panel>(window, "ReportContent")).FirstOrDefault(grid => grid.Tag is "ResultsTable") is not { } table ? "" : string.Join("\n",
        table.Children.OfType<TextBlock>().GroupBy(Grid.GetRow).OrderBy(row => row.Key).Skip(1).Select(row => string.Join(" | ", row.Where(cell => Grid.GetColumn(cell) is 0 or 2).OrderBy(Grid.GetColumn).Select(cell => cell.Text))));

    private static string Buttons(MainWindow window) => string.Join(", ", Find<Button>(Named<Panel>(window, "ReportContent")).Where(button => button.IsVisible).Select(button => button.Content));

    private static string Lines(MainWindow window, string name) => string.Join("\n", Find<TextBlock>(Named<Panel>(window, name)).Select(text => text.Text));

    private static string Text(object item, string property) => item.GetType().GetProperty(property, Any)?.GetValue(item) as string ?? "";

    private static T Named<T>(MainWindow window, string name) where T : class => window.FindName(name) as T ?? throw new InvalidOperationException("FAILED: the window has no " + name + ".");

    private static void Click(ButtonBase button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private static object? Invoke(MainWindow window, string method, params object[] arguments) =>
        (typeof(MainWindow).GetMethod(method, Any) ?? throw new InvalidOperationException("FAILED: the window can't " + method + ".")).Invoke(window, arguments);

    private static void Same(string what, string expected, string? actual) => Expect(expected == actual, what + Environment.NewLine + "  expected: " + expected + Environment.NewLine + "  shown:    " + actual);

    private static void Expect(bool condition, string behavior) { if (!condition) Failures.Add(behavior); }

    private static IEnumerable<T> Find<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) yield return match;
            foreach (var deeper in Find<T>(child)) yield return deeper;
        }
    }

    private static void Pump(int ms)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(ms) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }
}
