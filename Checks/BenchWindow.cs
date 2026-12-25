using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using KillerBench.Services;
using KillerBench.Shell;

/// <summary>The real window on the isolated desktop, in front of a desk where nothing is real. A check clicks through it and reads what it says.</summary>
internal static class BenchWindow
{
    internal const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly List<string> Failures = [];

    internal static int Run(FakeDesk desk, Action<MainWindow> checks, string passed)
    {
        IsolatedDesktop.Verify();
        var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(application.Dispatcher));
        foreach (string resource in new[] { "Themes/Black.xaml", "Controls/Controls.xaml", "Themes/Instrument.xaml", "Strings/en-US.xaml" })
            application.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/KillerBench;component/" + resource, UriKind.Relative) });
        ThemeManager.Initialize();
        ThemeManager.SetSetting = (_, _) => { };
        ThemeManager.Apply(Theme.Dark);
        MainWindow.OpenDesk = () => desk.Desk;
        var window = new MainWindow
        {
            ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual,
            Left = SystemParameters.VirtualScreenLeft - 3000, Top = SystemParameters.VirtualScreenTop, Width = 1100, Height = 800
        };
        try
        {
            window.Show();
            Pump(500);
            checks(window);
        }
        // What went wrong before says more than the button that wasn't there because of it.
        catch (Exception error) { Failures.Add(error.ToString()); }
        finally { window.Close(); application.Shutdown(); }
        if (Failures.Count > 0) throw new InvalidOperationException("FAILED:" + Environment.NewLine + string.Join(Environment.NewLine, Failures));
        Console.WriteLine("PASS: " + passed);
        return 0;
    }

    internal static void Search(MainWindow window, string words)
    {
        Named<TextBox>(window, "TitleSearchBox").Text = words;
        for (int i = 0; i < 40; i++)
        {
            Pump(50);
            if (Named<ListBox>(window, "TitleSearchResults").ItemsSource is not null) return;
        }
        Expect(false, "The search answers for " + words);
    }

    internal static void Open(MainWindow window, string words, string title)
    {
        Search(window, words);
        var results = Named<ListBox>(window, "TitleSearchResults");
        // Without the page's tab, Start would run a real check of this computer.
        results.SelectedItem = results.Items.Cast<object>().FirstOrDefault(item => Text(item, "Title") == title)
            ?? throw new InvalidOperationException("The search for " + words + " doesn't list " + title + ".");
        Invoke(window, "OpenSearchDestination");
        Pump(150);
    }

    internal static void Finish(MainWindow window)
    {
        for (int i = 0; i < 200; i++)
        {
            Pump(50);
            if (Field(window, "readCancellation") is null) { Pump(100); return; }
        }
        Expect(false, "The look ends.");
    }

    internal static object? Field(MainWindow window, string name) =>
        (typeof(MainWindow).GetField(name, Any) ?? throw new InvalidOperationException("FAILED: the window has no " + name + ".")).GetValue(window);

    internal static CheckTab? Tab(MainWindow window) => Named<ListBox>(window, "CheckTabs").SelectedItem as CheckTab;

    internal static string[] Report(MainWindow window) => [.. Find<TextBlock>(Named<Panel>(window, "ReportContent")).Where(text => text.Parent is StackPanel).Select(text => text.Text)];

    internal static string Rows(MainWindow window) => Find<Grid>(Named<Panel>(window, "ReportContent")).FirstOrDefault(grid => grid.Tag is "ResultsTable") is not { } table ? "" : string.Join("\n",
        table.Children.OfType<TextBlock>().GroupBy(Grid.GetRow).OrderBy(row => row.Key).Skip(1).Select(row => string.Join(" | ", row.Where(cell => Grid.GetColumn(cell) is 0 or 2).OrderBy(Grid.GetColumn).Select(cell => cell.Text))));

    internal static string Buttons(MainWindow window) => string.Join(", ", Find<Button>(Named<Panel>(window, "ReportContent")).Where(button => button.IsVisible).Select(button => button.Content));

    internal static string Lines(MainWindow window, string name) => string.Join("\n", Find<TextBlock>(Named<Panel>(window, name)).Select(text => text.Text));

    /// <summary>The big heading of a page and the small line under it.</summary>
    internal static string Heading(MainWindow window) => Named<TextBlock>(window, "CategoryTitle").Text + ", " + Named<TextBlock>(window, "CategoryDescription").Text;

    internal static string Text(object item, string property) => item.GetType().GetProperty(property, Any)?.GetValue(item) as string ?? "";

    internal static T Named<T>(MainWindow window, string name) where T : class => window.FindName(name) as T ?? throw new InvalidOperationException("FAILED: the window has no " + name + ".");

    internal static void Click(ButtonBase button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    /// <summary>The report's button with these words. One that can't be seen can't be clicked.</summary>
    internal static void ClickReport(MainWindow window, string words)
    {
        Click(Find<Button>(Named<Panel>(window, "ReportContent")).SingleOrDefault(button => button.IsVisible && button.Content is string text && text == words)
            ?? throw new InvalidOperationException("FAILED: the report has no button " + words + ", only: " + Buttons(window)));
        Pump(100);
    }

    internal static object? Invoke(MainWindow window, string method, params object?[] arguments) =>
        (typeof(MainWindow).GetMethod(method, Any) ?? throw new InvalidOperationException("FAILED: the window can't " + method + ".")).Invoke(window, arguments);

    internal static void Same(string what, string expected, string? actual) => Expect(expected == actual, what + Environment.NewLine + "  expected: " + expected + Environment.NewLine + "  shown:    " + actual);

    internal static void Expect(bool condition, string behavior) { if (!condition) Failures.Add(behavior); }

    internal static IEnumerable<T> Find<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) yield return match;
            foreach (var deeper in Find<T>(child)) yield return deeper;
        }
    }

    internal static void Pump(int ms)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(ms) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }
}
