using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KillerBench.Controls;
using KillerBench.Services;
using static BenchWindow;

/// <summary>A card's light edge is as strong as a button's. A pane's edges are long, so in a dark theme its light one is softer. TITLE_TABS_OUT names a
/// folder for pictures.</summary>
internal static class CardEdgeChecks
{
    internal static int Run()
    {
        using var desk = new FakeDesk { Elevated = true };
        return BenchWindow.Run(desk, window =>
        {
            Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 1;
            Named<ListBox>(window, "CategoryList").SelectedIndex = 3;
            Pump(300);
            foreach (var theme in new[] { Theme.Dark, Theme.Bruised, Theme.TrashPolka, Theme.Light, Theme.SE98 })
            {
                ThemeManager.Apply(theme);
                Pump(300);
                var page = Named<Border>(window, "ToolCard");
                var cards = Find<Border>(page).Where(border => border.IsVisible && border != page && PaneEdge.GetLine(border) is not null).ToArray();
                Expect(cards.Length > 2, $"{theme} shows {cards.Length} cards.");
                Same(theme + ": cards that count as a pane", "0", cards.Count(card => !PaneEdge.GetIsBar(card)).ToString());
                Same(theme + ": what the page counts as", "a pane", PaneEdge.GetIsBar(page) ? "a bar" : "a pane");
                if (theme is not (Theme.Light or Theme.SE98))
                {
                    Same(theme + ": white in a card's light edge", "0.38", White(cards[0]));
                    // Trash Polka's page is a drawing and has no fill to measure from.
                    if (theme != Theme.TrashPolka) Same(theme + ": white in the page's light edge", "0.25", White(page));
                }
                if (Environment.GetEnvironmentVariable("TITLE_TABS_OUT") is { Length: > 0 } folder) TitleTabsChecks.Save(window, Path.Combine(folder, $"cards-{theme}.png"));
            }
        }, "a card's light edge is as strong as a button's, and a pane's is softer in the dark themes.");
    }

    // How much white the edge has on top of the fill, to the nearest hundredth.
    private static string White(Border on)
    {
        Color fill = ColorContrast.Middle(on.Background), edge = PaneEdge.On(on, on.Background).Light;
        return ((edge.G - fill.G) / (255.0 - fill.G)).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
    }
}
