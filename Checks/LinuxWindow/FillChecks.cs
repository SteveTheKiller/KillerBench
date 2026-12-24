using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;
using KillerBench;
using KillerBench.Controls;
using KillerBench.Engine.Core.Symptoms;
using KillerBench.Engine.Linux;
using KillerBench.Shell;
using static ScanChecks;

/// <summary>Pages say what they lead on to in the room that is left, at every size of the window, and those cards open what they name.
/// Checks/PageFillChecks.cs asks the same of the Windows window.</summary>
internal static class FillChecks
{
    private static readonly (double Width, double Height)[] Sizes = [(940, 793), (800, 500), (1600, 1000)];

    internal static async Task RunAsync(RealWindow real)
    {
        var before = (real.Window.Width, real.Window.Height);
        True(real.FirstHeight is > 700 and < 900, "the window opens as high as Home needs, like on Windows: " + real.FirstHeight);
        try
        {
            real.Click(real.Named<Button>("SidebarHistory"));
            Fills(real, "History", "HistoryScroll", "HistoryMore");
            Same("What is getting in your way?", Groups(real, "HistoryMore")[0].Title, "the first thing in History");

            // A card opens what it names.
            var list = real.Window.FindControl<ListBox>("TitleSearchResults") ?? throw new Exception("There is no search list.");
            await SearchChecks.Open(real, list, "wrong time", "The time is wrong");
            Same("What KillerBench can fix here, Similar problems", string.Join(", ", Groups(real, "PageMore").Take(2).Select(group => group.Title)), "the first things under a problem");
            // It looks at the clock and at the name lookup, and these are the repairs of the two.
            Same("Turn on clock sync, Put the DNS settings link back, Clear the DNS cache", string.Join(", ", Groups(real, "PageMore")[0].Cards.GetVisualDescendants().OfType<Button>().Select(Name)), "what can be fixed when the time is wrong");
            var card = Groups(real, "PageMore")[1].Cards.GetVisualDescendants().OfType<Button>().First();
            string name = Name(card);
            real.Click(card);
            Same(name, real.Named<TextBlock>("CategoryTitle").Text, "the page that a card opens");
            await SearchChecks.Open(real, list, "wrong time", "The time is wrong");
            Fills(real, "A problem", "PageScroll", "PageMore");
            Contains(Texts(real, "PageBody"), LinuxChecks.All.Single(check => check.Id == "network.clock").About, "what a step looks at");
            Contains(Texts(real, "PageBody"), "If nothing turns up", "where it goes on when nothing is found");
            real.Click(real.Named<Button>("MainGo"));
            await Report(real);
            // A report has the repairs next to what was found, so they don't stand under it a second time.
            Same("Similar problems", Groups(real, "ReportMore")[0].Title, "the first thing under a problem's report");
            Fills(real, "A problem's report", "ReportScroll", "ReportMore");

            // A check knows the problems it helps with, and a card says how it went the last time.
            Size(real, Sizes[2]);
            real.Click(Row(real.Named<ListBox>("CategoryList"), "Network"));
            real.Click(Button(real, LinuxChecks.All.Single(check => check.Id == "network.clock").Title));
            Contains(Texts(real, "PageMore"), "The time is wrong\n", "the problems a check helps with");
            Contains(Texts(real, "PageMore"), "No cause found, checked at ", "how a card's problem went");
            Fills(real, "A check", "PageScroll", "PageMore");
            real.Click(real.Named<Button>("MainGo"));
            await Report(real);
            Fills(real, "A check's report", "ReportScroll", "ReportMore");
            Same(LinuxChecks.All.Single(check => check.Id == "network.clock").Title + ", Network", Heading(real), "the heading of a check and the area under it");

            await RepairsAsync(real);

            // An area lists all of its checks, on its own tab and opened from Home, and then the problems it is there for.
            var areas = real.Named<ListBox>("CategoryList");
            foreach (var area in areas.Items.OfType<ToolCategory>().ToArray())
            {
                real.Click(Row(areas, area.Id));
                real.Named<ListBox>("CheckTabs").SelectedIndex = 0;
                real.Settle();
                Lists(real, area, "The area ", "AreaCheckScroll", "AreaMore");
                if (area.Tone != "NotChecked") continue;
                Summary(real, area);
                Lists(real, area, "From Home, the area ", "AreaEvidencePanel", "AreaSummaryMore");
                // The page of a check and of a problem stay in their area too.
                real.Click(Row(areas, area.Id));
                real.Named<ListBox>("CheckTabs").SelectedIndex = 0;
                real.Settle();
                real.Click(Button(real, area.Tools[0].Title));
                var helps = LinuxSymptoms.Index.For(area.Tools[0].Id);
                Belongs(real, area, "The first check of ", "PageMore", helps);
                var problem = LinuxSymptoms.Index.In(area.Name)[0];
                await SearchChecks.Open(real, list, problem.Title, problem.Title);
                Belongs(real, area, "The first problem of ", "PageMore", LinuxSymptoms.Index.Like(problem));
            }

            Details(real);

            // The full scan stands in Diagnostics, as on Windows.
            real.Click(real.Named<Button>("SidebarHome"));
            real.Click(real.Named<Button>("OverviewCheckButton"));
            await Report(real);
            Same("Full system scan, Diagnostics", Heading(real), "the heading of the full scan and the area under it");
            Fills(real, "The full scan's report", "ReportScroll", "ReportMore");

            // Once an area was checked, its results come first, and what else it has stands under them.
            foreach (var area in areas.Items.OfType<ToolCategory>().ToArray())
            {
                Summary(real, area);
                Fills(real, "From Home, the checked area " + area.Id, "AreaEvidencePanel", "AreaSummaryMore");
                Same("More in " + area.Title, Groups(real, "AreaSummaryMore")[0].Title, "what comes under the results of " + area.Id);
                Belongs(real, area, "From Home, the checked area ", "AreaSummaryMore");
            }
        }
        finally { Size(real, before); }
    }

    // Where a large window has room left, an area says what each of its checks looks at. That is only said, so nothing in it can be clicked.
    private static void Details(RealWindow real)
    {
        var areas = real.Named<ListBox>("CategoryList");
        real.Click(Row(areas, "Startup"));
        real.Named<ListBox>("CheckTabs").SelectedIndex = 0;
        Size(real, Sizes[2]);
        Same(", Repairs, Problems, Startup files: what it looks at, Boot menu: what it looks at, Last shutdown: what it looks at, Secure Boot and extra drivers: what it looks at",
            string.Join(", ", Groups(real, "AreaMore").Select(group => group.Title)), "what the area Startup says");
        True(Groups(real, "AreaMore").Skip(3).All(group => !group.Cards.GetVisualDescendants().OfType<Button>().Any() && group.Cards.Children.All(line => line.IsVisible)), "what a check looks at is only said, and all of it");
        Contains(Texts(real, "AreaMore"), "Secure Boot\nWhether it is on, off or not there.", "what Startup says about Secure Boot");

        // A check says the same about itself. Then come the other checks that its problems look at, before the ones that only stand in the same area.
        real.Click(Button(real, "Last shutdown"));
        Same("Problems this helps with, What it looks at, What else to check for these problems, More in Startup, Other problems in Startup, What KillerBench can fix in Startup",
            string.Join(", ", Groups(real, "PageMore").Select(group => group.Title)), "what the page of Last shutdown says");
        string beside = string.Join(", ", Groups(real, "PageMore")[2].Cards.GetVisualDescendants().OfType<Button>().Select(Name));
        True(beside.Contains("Hardware errors", StringComparison.Ordinal) && beside.Contains("Battery and temperature", StringComparison.Ordinal), "what else to check for a computer that freezes: " + beside);
        // The repairs of its neighbors come last.
        real.Click(Row(areas, "Repair"));
        real.Named<ListBox>("CheckTabs").SelectedIndex = 0;
        real.Settle();
        real.Click(Button(real, "Timers"));
        Same("What KillerBench can fix in Services: Restart a failed service", Groups(real, "PageMore")[^1].Title + ": " + string.Join(", ", Groups(real, "PageMore")[^1].Cards.GetVisualDescendants().OfType<Button>().Select(Name)), "what stands last on the page of Timers");
        Size(real, Sizes[0]);
        foreach (var check in LinuxChecks.All) True(check.Looks.All(look => look.Name.Length > 0 && look.About.EndsWith('.')), "what " + check.Id + " looks at is in whole sentences");
    }

    // Every repair has a page, and the check that it belongs to leads there. The reports are measured with the one that failed on the demo's computer.
    private static async Task RepairsAsync(RealWindow real)
    {
        foreach (var repair in Desk.Current.Repairs)
        {
            var check = LinuxChecks.All.Single(check => check.Id == repair.Check);
            real.Click(Row(real.Named<ListBox>("CategoryList"), real.Named<ListBox>("CategoryList").Items.OfType<ToolCategory>().Single(area => area.Has(check)).Id));
            real.Named<ListBox>("CheckTabs").SelectedIndex = 0;
            real.Settle();
            real.Click(Button(real, check.Title));
            Same("What KillerBench can fix", Groups(real, "PageMore")[0].Title, "the first thing under the check " + check.Id);
            real.Click(Groups(real, "PageMore")[0].Cards.GetVisualDescendants().OfType<Button>().Single(card => Name(card) == repair.Title));
            Same(repair.Title, real.Named<TextBlock>("CategoryTitle").Text, "the page that the card opens");
            Contains(Texts(real, "PageBody"), repair.Effects, "what the page says about " + repair.Id);
            Fills(real, "The repair " + repair.Id, "PageScroll", "PageMore");
            if (repair.Id != "services.restart") continue;

            real.Click(real.Named<Button>("MainGo"));
            await Report(real);
            Fills(real, "What a repair found", "ReportScroll", "ReportMore");
            real.Click(RepairChecks.In(real, "Fix it"));
            Fills(real, "What a person confirms", "ReportScroll", "ReportMore");
            real.Click(RepairChecks.In(real, "Fix now"));
            await real.Until(() => ScanChecks.Texts(real).StartsWith("Fixed\n", StringComparison.Ordinal), "the report of the repair");
            Fills(real, "A repair's report", "ReportScroll", "ReportMore");
        }
    }

    private static string Name(Control control) => AutomationProperties.GetName(control) ?? throw new Exception("Something has no name for the screen reader.");

    // Moving to a part with the keyboard shows its summary and runs nothing.
    private static void Summary(RealWindow real, ToolCategory area)
    {
        real.Click(real.Named<Button>("SidebarHome"));
        var parts = real.Named<ListBox>("SystemAreas");
        parts.SelectedItem = null;
        parts.SelectedItem = area;
        real.Settle();
    }

    private static void Lists(RealWindow real, ToolCategory area, string page, string scroll, string host)
    {
        string[] repairs = [.. area.Tools.SelectMany(check => Desk.Current.Repairs.Where(repair => repair.Check == check.Id)).Select(repair => repair.Title)];
        int place = repairs.Length > 0 ? 2 : 1;
        Fills(real, page + area.Id, scroll, host, own: place + 1);
        // All of its own problems too, however full the page is: a list that ends early reads as if there were no more.
        Same("Problems: " + string.Join(", ", LinuxSymptoms.Index.In(area.Name).Select(problem => problem.Title)), Groups(real, host)[place].Title + ": " + Shown(place), page + area.Id + " helps with");
        Belongs(real, area, page, host);
        if (area.Id == "Storage") Same("The disk is full, Files can't be saved or opened, A disk or a network folder is missing", string.Join(", ", Problems(real, host).Select(problem => problem.Title)), "the problems on the page of Storage");
        if (area.Id == "Startup") Same("The computer doesn't start properly, It freezes or restarts by itself", string.Join(", ", Problems(real, host).Select(problem => problem.Title)), "the problems on the page of Startup");
        Same(string.Join(", ", area.Tools.Select(check => check.Title)), Shown(0), page + area.Id + " lists");
        if (repairs.Length == 0) return;
        Same("Repairs", Groups(real, host)[1].Title, "what comes after the checks of " + area.Id);
        Same(string.Join(", ", repairs), Shown(1), page + area.Id + " repairs");

        string Shown(int group) => string.Join(", ", Groups(real, host)[group].Cards.Children.Where(card => card.IsVisible).SelectMany(card => card.GetVisualDescendants().OfType<Button>()).Select(AutomationProperties.GetName));
    }

    /// <summary>The problems a page leads to, also those that only show in a larger window.</summary>
    private static IEnumerable<Symptom> Problems(RealWindow real, string hostName) => real.Named<StackPanel>(hostName).Children.OfType<ColumnsPanel>().SelectMany(cards => cards.Children)
        .SelectMany(card => card.GetVisualDescendants().OfType<Button>()).Select(Name).SelectMany(name => LinuxSymptoms.Catalog.Symptoms.Where(problem => problem.Title == name));

    /// <summary>A page leads to the problems of its own area. A check also leads to the ones it helps with, and a problem to those that can have the same cause.</summary>
    private static void Belongs(RealWindow real, ToolCategory area, string page, string hostName, params IEnumerable<Symptom> also) =>
        Same("", string.Join(", ", Problems(real, hostName).Except(LinuxSymptoms.Index.In(area.Name)).Except(also).Select(problem => problem.Title)), page + area.Id + " leads to problems of other areas");

    private static string Heading(RealWindow real) => real.Named<TextBlock>("CategoryTitle").Text + ", " + real.Named<TextBlock>("CategoryDescription").Text;

    // ---- What is measured ----

    // The first groups can be the page's own, which are shown whole. Of the rest, only what fits.
    private static void Fills(RealWindow real, string page, string scrollName, string hostName, int own = 1)
    {
        foreach (var size in Sizes)
        {
            Size(real, size);
            string at = page + " at " + size.Width + " x " + size.Height + ": ";
            var scroll = real.Named<ScrollViewer>(scrollName);
            var host = real.Named<StackPanel>(hostName);
            True(scroll.IsEffectivelyVisible, at + "the page shows");
            var groups = Groups(real, hostName);
            True(groups.Count > 0, at + "it leads on to something");
            double free = scroll.Viewport.Height - (scroll.Content is Control content ? content.DesiredSize.Height : 0);
            var cards = host.Children.OfType<ColumnsPanel>().SelectMany(panel => panel.Children).ToArray();
            int hidden = cards.Count(card => !card.IsVisible);
            True(free <= scroll.Viewport.Height / 6 + 1 || hidden == 0, at + free.ToString("0") + " of " + scroll.Viewport.Height.ToString("0") + " are empty while " + hidden + " cards are left out");
            True(free < scroll.Viewport.Height / 3, at + "more than a third is empty, " + free.ToString("0") + " of " + scroll.Viewport.Height.ToString("0"));
            // What a check looks at is said as a whole or not at all.
            foreach (var card in cards.Where(card => card.IsVisible && card.GetVisualDescendants().OfType<Button>().Any() && !groups.Take(own).Any(group => group.Cards.Children.Contains(card))))
                True(card.TranslatePoint(default, scroll) is { } place && place.Y < scroll.Bounds.Height, at + "no card of a later group is out of sight");
            foreach (var (title, panel) in groups)
                foreach (var row in panel.Children.Where(card => card.IsVisible).GroupBy(card => Math.Round(card.Bounds.Y)))
                    True(Math.Abs(row.Max(card => card.Bounds.Right) - panel.Bounds.Width) <= 1, at + "a row under " + title + " reaches the edge");
            string[] names = [.. cards.SelectMany(card => card.GetVisualDescendants().OfType<Button>()).Select(Name)];
            Same(names.Length, names.Distinct(StringComparer.Ordinal).Count(), at + "nothing stands there twice: " + string.Join("; ", names));
        }
        Size(real, Sizes[0]);
    }

    private static IReadOnlyList<(string Title, ColumnsPanel Cards)> Groups(RealWindow real, string hostName)
    {
        var parts = real.Named<StackPanel>(hostName).Children;
        return [.. parts.OfType<ColumnsPanel>().Where(cards => cards.Children.Any(card => card.IsVisible)).Select(cards => (((TextBlock)parts[parts.IndexOf(cards) - 1]).Text ?? "", cards))];
    }

    private static string Texts(RealWindow real, string name) => string.Join("\n", real.Named<StackPanel>(name).GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text));

    private static void Size(RealWindow real, (double Width, double Height) size)
    {
        (real.Window.Width, real.Window.Height) = size;
        real.Settle();
    }
}
