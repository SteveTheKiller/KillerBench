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
        }, "An area gets its dot in the sidebar when its check is done.");
    }

    private static void Check(KillerBench.Shell.MainWindow window, WorkflowKind kind)
    {
        ((Task)Invoke(window, "RunDemoWorkflowAsync", kind, false, true)!).GetAwaiter().GetResult();
        Pump(300);
    }

    private static string Dots(KillerBench.Shell.MainWindow window)
    {
        var list = Named<ListBox>(window, "CategoryList");
        return string.Join(" ", list.Items.Cast<object>().Where(area => list.ItemContainerGenerator.ContainerFromItem(area) is DependencyObject row &&
            Find<Ellipse>(row).Any(dot => dot.Name == "CategoryDot" && dot.Visibility == Visibility.Visible)).Select(area => Text(area, "Id")));
    }
}
