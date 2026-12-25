using System.Collections.Concurrent;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Interop;
using System.Windows.Threading;
using KillerBench.Services;
using KillerBench.Shell;

/// <summary>Listens to the real window on the isolated desktop as a screen reader does: what the footer says is spoken, and the many lines of a run in progress aren't.</summary>
internal static class SpokenStatusChecks
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic;

    internal static int Run()
    {
        IsolatedDesktop.Verify();
        var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(application.Dispatcher));
        foreach (string resource in new[] { "Themes/Black.xaml", "Controls/Controls.xaml", "Themes/Instrument.xaml", "Strings/en-US.xaml" })
            application.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/KillerBench;component/" + resource, UriKind.Relative) });
        ThemeManager.Initialize();
        ThemeManager.SetSetting = (_, _) => { };
        ThemeManager.Apply(Theme.Dark);
        var window = new MainWindow { ShowActivated = false, ShowInTaskbar = false };
        var heard = new ConcurrentQueue<string>();
        try
        {
            window.Show();
            Wait(500);
            var handle = new WindowInteropHelper(window).Handle;
            // A listener has to be on a thread of its own, or it waits for the window that waits for it.
            Listen(() => Automation.AddAutomationEventHandler(AutomationElementIdentifiers.LiveRegionChangedEvent, AutomationElement.FromHandle(handle), TreeScope.Subtree,
                (sender, _) => heard.Enqueue(((AutomationElement)sender).Current.Name)));

            // Inside one process an event can arrive more than once. The window's own shows how often.
            UIElementAutomationPeer.CreatePeerForElement(window).RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
            for (var end = DateTime.UtcNow.AddSeconds(8); DateTime.UtcNow < end && heard.IsEmpty;) Wait(50);
            Wait(500);
            int echoes = heard.Count;
            if (echoes == 0) throw new InvalidOperationException("The listener hears nothing at all.");
            heard.Clear();

            Say(window, "Report", "Printing: 2 problems found");
            Hears("the end of a check", "Printing: 2 problems found");

            Say(window, "ReportWhileRunning", "Reading the print queue");
            Say(window, "ReportWhileRunning", "Reading the drivers");
            Hears("the lines of a check in progress");

            // Two runs can end in the same words, and both have to be heard.
            Say(window, "Report", "Printing: 2 problems found");
            Say(window, "Report", "Printing: 2 problems found");
            Hears("the same words twice", "Printing: 2 problems found", "Printing: 2 problems found");

            void Hears(string what, params string[] wanted)
            {
                wanted = [.. wanted.SelectMany(line => Enumerable.Repeat(line, echoes))];
                for (var end = DateTime.UtcNow.AddSeconds(8); DateTime.UtcNow < end && heard.Count < wanted.Length;) Wait(50);
                Wait(1000);   // for what shouldn't come
                string[] said = [.. heard];
                heard.Clear();
                if (!said.SequenceEqual(wanted)) throw new InvalidOperationException($"{what}: a screen reader should hear [{string.Join(" | ", wanted)}] and hears [{string.Join(" | ", said)}].");
            }
        }
        finally { Listen(Automation.RemoveAllEventHandlers); window.Close(); application.Shutdown(); }
        Console.WriteLine("PASS: a screen reader speaks what the footer says, and stays quiet about the lines of a run in progress.");
        return 0;
    }

    private static void Say(MainWindow window, string method, string line) =>
        (typeof(MainWindow).GetMethod(method, Any, [typeof(string)]) ?? throw new MissingMethodException(method)).Invoke(window, [line]);

    private static void Listen(Action action)
    {
        var work = Task.Run(action);
        while (!work.IsCompleted) Wait(20);
        work.GetAwaiter().GetResult();
    }

    private static void Wait(int milliseconds)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(milliseconds), DispatcherPriority.Background, (_, _) => frame.Continue = false, Dispatcher.CurrentDispatcher);
        Dispatcher.PushFrame(frame);
        timer.Stop();
    }
}
