using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;
using KillerBench.Engine;
using static BenchWindow;

/// <summary>A check that finds something marks its area in the sidebar as soon as it's done.</summary>
internal static class SidebarDotChecks
{
    internal static int Run()
    {
        using var desk = new FakeDesk();
        return BenchWindow.Run(desk, window =>
        {
            Same("The dots before any check", "", Dots(window));
            Check(window, WorkflowKind.Printing);
            Same("The dots after a check of Devices", "Devices", Dots(window));
            Check(window, WorkflowKind.Privacy);
            Same("The dots after a check of Privacy too", "Devices Privacy", Dots(window));
            // One check couldn't finish, so the footer says "Needs attention", with the light that a real check gets for it.
            Check(window, WorkflowKind.CoreWindowsServices, repaired: true);
            Same("The footer after a demo repair with an unfinished check", "Needs attention, #FFD0453A",
                Named<TextBlock>(window, "StatusLabel").Text + ", " + Named<Border>(window, "ScanLight").Background);
        }, "An area gets its dot in the sidebar when its check is done, and the demo's footer light is the one of a real check.");
    }

    private static void Check(KillerBench.Shell.MainWindow window, WorkflowKind kind, bool repaired = false)
    {
        ((Task)Invoke(window, "RunDemoWorkflowAsync", kind, repaired, true)!).GetAwaiter().GetResult();
        Pump(300);
    }

    private static string Dots(KillerBench.Shell.MainWindow window)
    {
        var list = Named<ListBox>(window, "CategoryList");
        return string.Join(" ", list.Items.Cast<object>().Where(area => list.ItemContainerGenerator.ContainerFromItem(area) is DependencyObject row &&
            Find<Ellipse>(row).Any(dot => dot.Name == "CategoryDot" && dot.Visibility == Visibility.Visible)).Select(area => Text(area, "Id")));
    }
}
