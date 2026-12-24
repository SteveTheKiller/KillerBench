using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;
using KillerBench.Controls;
using KillerBench.Engine.Linux;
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
            var list = real.Window.FindControl<ListBox>("TitleSearchResults")!;
            await SearchChecks.Open(real, list, "wrong time", "The time is wrong");
            Same("Similar problems", Groups(real, "PageMore")[0].Title, "the first thing under a problem");
            var card = Groups(real, "PageMore")[0].Cards.GetVisualDescendants().OfType<Button>().First();
            string name = AutomationProperties.GetName(card)!;
            real.Click(card);
            Same(name, real.Named<TextBlock>("CategoryTitle").Text, "the page that a card opens");
            await SearchChecks.Open(real, list, "wrong time", "The time is wrong");
            Fills(real, "A problem", "PageScroll", "PageMore");
            Contains(Texts(real, "PageBody"), LinuxChecks.All.Single(check => check.Id == "network.clock").About, "what a step looks at");
            Contains(Texts(real, "PageBody"), "If nothing turns up", "where it goes on when nothing is found");
            real.Click(real.Named<Button>("MainGo"));
            await Report(real);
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
        }
        finally { Size(real, before); }
    }

    // ---- What is measured ----

    private static void Fills(RealWindow real, string page, string scrollName, string hostName)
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
            double free = scroll.Viewport.Height - ((Control)scroll.Content!).DesiredSize.Height;
            var cards = host.Children.OfType<ColumnsPanel>().SelectMany(panel => panel.Children).ToArray();
            int hidden = cards.Count(card => !card.IsVisible);
            True(free <= scroll.Viewport.Height / 6 + 1 || hidden == 0, at + free.ToString("0") + " of " + scroll.Viewport.Height.ToString("0") + " are empty while " + hidden + " cards are left out");
            True(free < scroll.Viewport.Height / 3, at + "more than a third is empty, " + free.ToString("0") + " of " + scroll.Viewport.Height.ToString("0"));
            foreach (var card in cards.Where(card => card.IsVisible && !groups[0].Cards.Children.Contains(card)))
                True(card.TranslatePoint(default, scroll)!.Value.Y < scroll.Bounds.Height, at + "no card of a later group is out of sight");
            foreach (var (title, panel) in groups)
                foreach (var row in panel.Children.Where(card => card.IsVisible).GroupBy(card => Math.Round(card.Bounds.Y)))
                    True(Math.Abs(row.Max(card => card.Bounds.Right) - panel.Bounds.Width) <= 1, at + "a row under " + title + " reaches the edge");
            string[] names = [.. cards.SelectMany(card => card.GetVisualDescendants().OfType<Button>()).Select(card => AutomationProperties.GetName(card)!)];
            Same(names.Length, names.Distinct(StringComparer.Ordinal).Count(), at + "nothing stands there twice: " + string.Join("; ", names));
        }
        Size(real, Sizes[0]);
    }

    private static IReadOnlyList<(string Title, ColumnsPanel Cards)> Groups(RealWindow real, string hostName)
    {
        var parts = real.Named<StackPanel>(hostName).Children;
        return [.. parts.OfType<ColumnsPanel>().Where(cards => cards.Children.Any(card => card.IsVisible)).Select(cards => (((TextBlock)parts[parts.IndexOf(cards) - 1]).Text!, cards))];
    }

    private static string Texts(RealWindow real, string name) => string.Join("\n", real.Named<StackPanel>(name).GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text));

    private static void Size(RealWindow real, (double Width, double Height) size)
    {
        (real.Window.Width, real.Window.Height) = size;
        real.Settle();
    }
}
