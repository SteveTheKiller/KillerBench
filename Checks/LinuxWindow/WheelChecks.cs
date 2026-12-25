using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using static ScanChecks;

/// <summary>A notch of the mouse wheel moves a page as far as on Windows, 120 pixels, and a touchpad, which sends parts of a notch, keeps following the finger.
/// Checks/WheelScrollChecks.cs asks the same of the Windows window.</summary>
internal static class WheelChecks
{
    internal static Task RunAsync(RealWindow real)
    {
        var before = (real.Window.Width, real.Window.Height);
        try
        {
            // An area lists all of its checks and problems, which is more than a small window can show.
            (real.Window.Width, real.Window.Height) = (800, 500);
            real.Settle();
            real.Click(Row(real.Named<ListBox>("CategoryList"), "Network"));
            var page = real.Named<StackPanel>("AreaMore").FindAncestorOfType<ScrollViewer>() ?? throw new Exception("The area's page can't scroll.");
            double room = page.Extent.Height - page.Viewport.Height;
            True(room > 130, "the page has more than it can show: " + room);

            Turn(real, page, -1);
            Same(120.0, page.Offset.Y, "one notch down");
            Turn(real, page, 1);
            Same(0.0, page.Offset.Y, "and back");
            Turn(real, page, -0.5);
            Same(25.0, page.Offset.Y, "half a notch, from a touchpad");
            Turn(real, page, -20);
            Same(room, page.Offset.Y, "it stops at the end of the page");
            real.Shoot("wheel");
        }
        finally
        {
            (real.Window.Width, real.Window.Height) = before;
            real.Settle();
        }
        return Task.CompletedTask;
    }

    private static void Turn(RealWindow real, Visual over, double notches)
    {
        var at = over.TranslatePoint(new Rect(over.Bounds.Size).Center, real.Window) ?? throw new Exception("It has no place in its window.");
        real.Window.MouseMove(at);
        real.Window.MouseWheel(at, new Vector(0, notches), RawInputModifiers.None);
        real.Settle();
    }
}
