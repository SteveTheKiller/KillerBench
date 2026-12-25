using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using static BenchWindow;

/// <summary>The Session sources card has four tiles, two rows of two, each as wide as a tile on the Knowledge pack card. It is a small card, so it has
/// no pencil to rearrange it.</summary>
internal static class SessionSourcesCardChecks
{
    internal static int Run()
    {
        using var desk = new FakeDesk { Elevated = true };
        return BenchWindow.Run(desk, window =>
        {
            var tiles = Tiles(window.BuildSessionSourcesCard(), window);
            string[] expected = ["Str_OpenCapture", "Str_SaveCapture", "Str_Advanced_OpenWorkflow", "Str_Session_LoadSample"];
            Same("What the card offers, and no pencil", string.Join(", ", expected.Select(key => (string)window.FindResource(key))), string.Join(", ", tiles.Select(tile => tile.Name)));
            Same("How many tiles each row has", "2 2", string.Join(" ", tiles.GroupBy(tile => tile.Place.Top).Select(row => row.Count())));
            Same("How many tiles each column has", "2 2", string.Join(" ", tiles.GroupBy(tile => tile.Place.Left).Select(column => column.Count())));
            var pack = Tiles(window.BuildKnowledgeCard(), window);
            // The kit takes the card's own padding from two tiles here and from three there, which makes up to 3 pixels.
            Expect(tiles.All(tile => Math.Abs(tile.Place.Width - pack[0].Place.Width) <= 3), "A tile is as wide as on the other card, " + pack[0].Place.Width + ", and not " + tiles[0].Place.Width);
        }, "The Session sources card has its four tiles in two rows of two, as wide as every other tile, and no pencil.");
    }

    private static List<(string Name, Rect Place)> Tiles(ContextMenu card, Window window)
    {
        card.PlacementTarget = window;
        card.IsOpen = true;
        Pump(600);
        var found = Find<Button>(card).Where(button => button.IsVisible)
            .Select(button => (AutomationProperties.GetName(button), button.TransformToAncestor(card).TransformBounds(new Rect(button.RenderSize)))).ToList();
        card.IsOpen = false;
        Pump(200);
        return found;
    }
}
