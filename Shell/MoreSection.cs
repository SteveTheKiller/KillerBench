using System.Windows;
using System.Windows.Controls;
using KillerBench.Controls;

namespace KillerBench.Shell;

/// <summary>Something that a page leads on to, such as another check or a problem, or a thing that is only said there.</summary>
/// <param name="About">What it is about, in one sentence. Empty when the title says it.</param>
/// <param name="Open">Null when there is nothing to open. Then it is a line of text and no card.</param>
internal sealed record MoreItem(string Title, string About, Action? Open = null)
{
    /// <summary>What it came to the last time in this session. Null when it hasn't run.</summary>
    public string? State { get; init; }
    public string Tone { get; init; } = "MutedTextBrush";
}

/// <param name="Title">Empty for what the page itself is a list of.</param>
internal sealed record MoreGroup(string Title, IReadOnlyList<MoreItem> Items)
{
    /// <summary>All of it is shown, also when the page has to be scrolled for it.</summary>
    public bool Whole { get; init; }
    /// <summary>Nothing in it opens anything. It is shown as a whole or not at all, because a list that ends early reads as if there were no more.</summary>
    public bool OnlySaid => Items.All(item => item.Open is null);
}

// Under what a page says for itself stands what a person may want from there: the checks that go further, similar problems, the area's other tools.
// It fills the room that is left and no more, so no page ends in an empty pane, and none becomes a long list.
// The Windows and the Linux window share this file, and each says what stands there (MorePages.cs, More.Linux.cs).
public partial class MainWindow
{
    private readonly Dictionary<StackPanel, MoreSection> moreSections = [];

    /// <summary>Puts the groups under a page, the most fitting one first.</summary>
    private void ShowMore(StackPanel host, ScrollViewer scroll, params MoreGroup[] groups)
    {
        if (!moreSections.TryGetValue(host, out var section)) moreSections[host] = section = new(host, scroll);
        host.IsEnabled = moreEnabled;
        section.Show(groups);
    }

    private bool moreEnabled = true;

    /// <summary>While something runs, no page may change under it.</summary>
    private void EnableMore(bool enabled)
    {
        moreEnabled = enabled;
        foreach (var host in moreSections.Keys) host.IsEnabled = enabled;
    }

    /// <summary>Things that are only said, next to each other where the pane has room: a title and the sentence under it.</summary>
    private static ColumnsPanel Facts(IEnumerable<(string Title, string About)> facts)
    {
        var panel = new ColumnsPanel { Margin = new Thickness(0, 0, 0, 8) };
        foreach (var (title, about) in facts) panel.Children.Add(Fact(title, about));
        return panel;
    }

    /// <summary>One thing that is only said. A name that needs no sentence is a plain line in a list of names.</summary>
    private static Border Fact(string title, string about)
    {
        if (about.Length == 0) return new() { Padding = new Thickness(0, 0, 12, 4), Child = Body(title, 12, new Thickness(0)) };
        var name = Body(title, 13, new Thickness(0, 0, 0, 2));
        name.FontWeight = FontWeights.SemiBold;
        return new() { Padding = new Thickness(0, 0, 12, 10), Child = new StackPanel { Children = { name, Body(about, 12, new Thickness(0), "MutedTextBrush") } } };
    }

    /// <summary>What is left free under a card, as much as between two cards in a row.</summary>
    private const double CardGap = 6;

    private sealed class MoreSection
    {
        private readonly StackPanel host;
        private readonly ScrollViewer scroll;
        private readonly List<(TextBlock Heading, ColumnsPanel Cards, bool Whole, bool OnlySaid)> parts = [];
        private (double Width, double Taken, double Pane)? fitted;
        private double? settled;
        // The outside of the pane for which the last row reaches over its edge. Null when everything shown fits.
        private (double Width, double Pane)? reaches;
        // What the cards were fitted to since the window last came to rest.
        private readonly List<(double Width, double Taken, double Pane)> tried = [];

        public MoreSection(StackPanel host, ScrollViewer scroll)
        {
            (this.host, this.scroll) = (host, scroll);
            // Nothing follows the last row, so the gap under it takes no room.
            host.Margin = new Thickness(0, 0, 0, -CardGap);
            host.LayoutUpdated += (_, _) => Fit();
        }

        public void Show(IReadOnlyList<MoreGroup> groups)
        {
            host.Children.Clear();
            parts.Clear();
            (fitted, settled, reaches) = (null, null, null);
            tried.Clear();
            foreach (var group in groups)
            {
                if (group.Items.Count == 0) continue;
                var heading = Heading(group.Title, 13);
                // With the gap under the last card it's 14, as between the parts of a page.
                heading.Margin = new Thickness(0, 14 - CardGap, 0, 6);
                var cards = new ColumnsPanel();
                foreach (var item in group.Items) cards.Children.Add(item.Open is { } open ? MoreCard(item, open) : Fact(item.Title, item.About));
                host.Children.Add(heading);
                host.Children.Add(cards);
                parts.Add((heading, cards, group.Whole, group.OnlySaid));
            }
        }

        // Fits again only when the pane or what stands above has changed. Fitting on every pass would never end.
        private void Fit()
        {
            if (parts.Count == 0 || !host.IsVisible || scroll.ViewportHeight <= 0 || host.ActualWidth <= 0 || scroll.Content is not FrameworkElement page) return;
            double taken = page.DesiredSize.Height - host.DesiredSize.Height;
            var now = (Math.Round(host.ActualWidth), Math.Round(taken), Math.Round(scroll.ViewportHeight));
            // The first pass afterward says how high it came out. When that changes later, the theme brought other letters.
            if (now == fitted && Math.Abs((settled ??= host.DesiredSize.Height) - host.DesiredSize.Height) < 1) return;
            var outside = (Math.Round(scroll.ActualWidth), now.Item3);
            // The row that reaches over the edge has brought the scroll bar, and the page is narrower for it. Fitted again, the row could go,
            // the bar with it, and then both would come back, without end.
            // The pane's sizes don't always tell: at an uneven app size it can be one higher with the bar than without, and on Linux it can still be the
            // one from before the window changed. So when the page gets as wide again as it was before in the same go, that is the bar leaving with a row,
            // and the cards stay as they are.
            if (reaches == outside && now.Item1 < fitted?.Width || now.Item1 > fitted?.Width && tried.Contains(now) || tried.Count >= 20)
            {
                (fitted, settled, reaches) = (now, host.DesiredSize.Height, null);
                return;
            }
            if (tried.Count == 0) host.Dispatcher.BeginInvoke(new Action(tried.Clear), System.Windows.Threading.DispatcherPriority.Background);
            tried.Add(now);
            (fitted, settled) = (now, null);
            double room = scroll.ViewportHeight - taken + CardGap, gap = scroll.ViewportHeight / 6;
            bool everything = true, first = true;
            foreach (var (heading, cards, whole, onlySaid) in parts)
            {
                heading.Visibility = heading.Text is { Length: > 0 } ? Visibility.Visible : Visibility.Collapsed;
                heading.Measure(new Size(host.ActualWidth, double.PositiveInfinity));
                double left = room - heading.DesiredSize.Height;
                if (onlySaid)
                {
                    double needed = cards.ShowRows(host.ActualWidth, double.PositiveInfinity, 0, 0, out _);
                    // Where it makes way, the cards after it may still fit.
                    if (first || everything && (room > gap || needed <= left)) (room, first) = (left - needed, false);
                    else
                    {
                        cards.ShowRows(host.ActualWidth, 0, 0, 0, out _);
                        heading.Visibility = Visibility.Collapsed;
                    }
                    continue;
                }
                // What fits best is always there, even where the page is full already and has to be scrolled for it.
                double used = cards.ShowRows(host.ActualWidth, whole ? double.PositiveInfinity : everything ? left : 0, gap, first || everything && room > gap ? 1 : 0, out bool all);
                first = false;
                // A group of which not one row fits makes way for the next one.
                if (used <= 0) { heading.Visibility = Visibility.Collapsed; continue; }
                room = left - used;
                everything = all;
            }
            reaches = room < 0 ? outside : null;
        }
    }
}
