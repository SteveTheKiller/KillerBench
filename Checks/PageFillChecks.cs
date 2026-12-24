using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using KillerBench.Controls;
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
                Opens(window);
                Runs(window, desk);
                Saved(window, saved);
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
        Expect(page.Contains("Looks whether the service DHCP Client runs.", StringComparison.Ordinal), "Each step says what it looks at: " + page);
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

    private static void Opens(MainWindow window)
    {
        Open(window, "drive letter", "Assign a drive letter");
        foreach (var kind in new[] { "Problems this helps with", "More in Storage", "Other problems in Storage", "More problems" })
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

    // ---- What is measured ----

    private static void Fills(MainWindow window, string page, string scrollName, string hostName, params (double Width, double Height)[] sizes)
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
            Expect(free < scroll.ViewportHeight / 3, at + "more than a third is empty, " + free.ToString("0") + " of " + scroll.ViewportHeight.ToString("0") + ".");
            // Only what fits best may stand below the pane. Of the rest, the last row may reach over its edge where a gap would be left otherwise.
            foreach (var card in cards.Where(card => card.IsVisible && !groups[0].Cards.Children.Contains(card)))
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
