using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using KillerBench.Engine;
using KillerBench.Services;
using KillerBench.Shell;
using KillerFamily.Controls;

/// <summary>
/// One wheel notch moves a page 40 pixels for each line of Windows' wheel setting, 120 at the default 3, and notches
/// that arrive before the page is laid out again all count. The app gets that from one line in App.OnStartup, which a
/// check's own Application never runs. So the check takes the family wheel step only when the app does, and then turns
/// the wheel over the real window: a check's page, the results table, the row of tabs and the logo.
/// </summary>
internal static class WheelScrollChecks
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly List<string> Failures = [];

    /// <summary>The app takes the wheel step at startup, ahead of its first window, the installer's included.</summary>
    internal static void Startup()
    {
        if (!RegistersAtStartup())
            throw new InvalidOperationException("App.OnStartup must call WheelScroll.Register() before the installer's windows and the main window.");
        if (WheelScroll.Step(120, 3, 800) != 120)
            throw new InvalidOperationException("One notch must move 120 pixels at Windows' default wheel setting, not " + WheelScroll.Step(120, 3, 800) + ".");
        Console.WriteLine("PASS: the app takes the family wheel step at startup, 120 pixels a notch at Windows' default.");
    }

    private static bool RegistersAtStartup()
    {
        string source = Regex.Replace(File.ReadAllText(CheckSource.Find("App.xaml.cs")), "//[^\n]*", "");
        int start = source.IndexOf("void OnStartup(", StringComparison.Ordinal);
        int register = source.IndexOf("WheelScroll.Register();", start, StringComparison.Ordinal);
        return register > start && register < source.IndexOf("TryRunInstallerCommand(e)", start, StringComparison.Ordinal) &&
            register < source.IndexOf("new MainWindow()", start, StringComparison.Ordinal);
    }

    internal static int Run()
    {
        IsolatedDesktop.Verify();
        var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(application.Dispatcher));
        foreach (string resource in new[] { "Themes/Black.xaml", "Controls/Controls.xaml", "Themes/Instrument.xaml", "Strings/en-US.xaml" })
            application.Resources.MergedDictionaries.Add(new ResourceDictionary
            { Source = new Uri("/KillerBench;component/" + resource, UriKind.Relative) });
        ThemeManager.Initialize();
        ThemeManager.SetSetting = (_, _) => { };
        ThemeManager.Apply(Theme.Dark);
        if (RegistersAtStartup()) WheelScroll.Register();
        else Failures.Add("App.OnStartup never takes the family wheel step.");

        var window = new MainWindow
        {
            ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual,
            Left = SystemParameters.VirtualScreenLeft - 3000, Top = SystemParameters.VirtualScreenTop, Width = 900, MinHeight = 0, Height = 360
        };
        try
        {
            window.Show();
            Settle(window);
            var pages = (ListBox)window.FindName("WorkspaceNavigation");
            pages.SelectedItem = pages.Items.OfType<ListBoxItem>().Single(item => Equals(item.Tag, "Tools"));
            Settle(window);
            Tabs(window);
            Open(window, WorkflowKind.Debloat);
            Page(window, "a check's page", (ScrollViewer)window.FindName("ToolScroll"), (UIElement)window.FindName("CheckDetailBody"));
            Results(window);
            Logo(window);
        }
        finally { window.Close(); application.Shutdown(); }
        if (Failures.Count > 0) throw new InvalidOperationException("FAILED:" + Environment.NewLine + string.Join(Environment.NewLine, Failures));
        Console.WriteLine("PASS: every notch of a fast spin counts on a check's page, the results table and the row of tabs, and the wheel over the logo still sizes the app.");
        return 0;
    }

    private static void Open(MainWindow window, WorkflowKind kind)
    {
        typeof(MainWindow).GetMethod("OpenCheck", Any)!.Invoke(window, [kind]);
        Settle(window);
    }

    private static void Page(Window window, string name, ScrollViewer view, UIElement over)
    {
        double step = WheelScroll.Step(120, SystemParameters.WheelScrollLines, view.ViewportHeight);
        if (!view.IsVisible || step <= 0 || view.ScrollableHeight < 3 * step)
            throw new InvalidOperationException($"{name} cannot spin three notches: {view.ScrollableHeight:0.#} pixels to scroll at {SystemParameters.WheelScrollLines} lines a notch.");
        foreach (int notches in new[] { 1, 3 })
        {
            view.ScrollToTop();
            Settle(window);
            for (int turn = 0; turn < notches; turn++) Wheel(over, -120);
            Settle(window);
            Expect(Math.Abs(view.VerticalOffset - notches * step) < 1, $"{notches} notch(es) down move {name} {notches * step:0.#} pixels, not {view.VerticalOffset:0.#}.");
        }
        for (int turn = 0; turn < 3; turn++) Wheel(over, 120);
        Settle(window);
        Expect(view.VerticalOffset < 1, $"Three notches up bring {name} back to its top, not to {view.VerticalOffset:0.#}.");
    }

    private static void Results(MainWindow window)
    {
        var run = (Task)typeof(MainWindow).GetMethod("RunDemoWorkflowAsync", Any)!.Invoke(window, [WorkflowKind.CommonProblems, false, true])!;
        if (!run.IsCompleted) throw new InvalidOperationException("The demo result is not ready at once.");
        run.GetAwaiter().GetResult();
        var report = (StackPanel)window.FindName("ReportContent");
        report.Children.OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));   // Show details, for a longer page
        Settle(window);
        DependencyObject around = report;
        while (around is not ScrollViewer) around = VisualTreeHelper.GetParent(around) ?? throw new InvalidOperationException("The report doesn't scroll.");
        Page(window, "the results table", (ScrollViewer)around, report);
    }

    // The row of tabs scrolls sideways under the wheel, half a pixel for each unit the wheel reports.
    private static void Tabs(MainWindow window)
    {
        var tabs = (ListBox)window.FindName("CheckTabs");
        foreach (var workflow in WorkflowCatalog.All.Take(12)) Open(window, workflow.Kind);
        var row = (ScrollViewer)tabs.Template.FindName("CheckTabScroll", tabs);
        var over = (UIElement)tabs.ItemContainerGenerator.ContainerFromIndex(0);
        if (!tabs.IsVisible || row.ScrollableWidth < 180)
            throw new InvalidOperationException($"The row of tabs is too short to spin three notches: {row.ScrollableWidth:0.#} pixels to scroll.");
        foreach (int notches in new[] { 1, 3 })
        {
            row.ScrollToLeftEnd();
            Settle(window);
            for (int turn = 0; turn < notches; turn++) Wheel(over, -120);
            Settle(window);
            Expect(Math.Abs(row.HorizontalOffset - notches * 60) < 1, $"{notches} notch(es) move the row of tabs {notches * 60} pixels, not {row.HorizontalOffset:0.#}.");
        }
    }

    // Each notch over the logo makes the app 2% larger or smaller, whatever a page would have scrolled.
    private static void Logo(MainWindow window)
    {
        var icon = (UIElement)window.FindName("TitlebarIcon");
        double Scale() => ((ScaleTransform)((FrameworkElement)window.FindName("ScaleHost")).LayoutTransform).ScaleX;
        double before = Scale();
        for (int turn = 0; turn < 3; turn++) Wheel(icon, 120);
        Expect(Math.Abs(Scale() - before - 0.06) < .001, $"Three notches up over the logo make the app 6% larger, not {(Scale() - before) * 100:0.#}%.");
        for (int turn = 0; turn < 3; turn++) Wheel(icon, -120);
        Expect(Math.Abs(Scale() - before) < .001, "Three notches down over the logo bring the size back.");
    }

    // The two events Windows' one wheel message becomes: the preview on its way down, then the wheel itself.
    private static void Wheel(UIElement over, int delta)
    {
        var preview = new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, delta) { RoutedEvent = Mouse.PreviewMouseWheelEvent };
        over.RaiseEvent(preview);
        if (preview.Handled) return;
        over.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, delta) { RoutedEvent = Mouse.MouseWheelEvent });
    }

    private static void Expect(bool condition, string behavior) { if (!condition) Failures.Add(behavior); }

    private static void Settle(Window window)
    {
        for (int pass = 0; pass < 3; pass++)
        {
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            window.UpdateLayout();
        }
    }
}
