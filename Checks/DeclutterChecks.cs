using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using KillerBench.Controls;
using KillerBench.Shell;
using static BenchWindow;

/// <summary>Declutter Windows starts and ends in a report, and its three power actions ask before they change anything. The run is a demo
/// and the question is asked on its own, so nothing here can reach this computer's power settings, not even when a check fails.</summary>
internal static class DeclutterChecks
{
    internal static int Run()
    {
        using var desk = new FakeDesk();
        return BenchWindow.Run(desk, window =>
        {
            Refuses(window);
            Starts(window);
            Asks(window);
        }, "Declutter Windows starts and ends in a report, and a power action says what it changes and waits for a yes.");
    }

    // Nothing is chosen when the page opens, so this is the first thing that many people read there.
    private static void Refuses(MainWindow window)
    {
        Invoke(window, "OpenCheck", WorkflowKind.Debloat);
        Pump(150);
        Click(Named<Button>(window, "MainGo"));
        Pump(150);
        Same("what the footer says when nothing is chosen", "Choose at least one area to look at.", Named<TextBlock>(window, "StatusLabel").Text);
        Expect(!Named<UIElement>(window, "TerminalPanel").IsVisible, "Nothing runs when nothing is chosen.");
    }

    private static void Starts(MainWindow window)
    {
        var mode = typeof(KillerBench.App).GetProperty("DemoMode") ?? throw new Exception("The app has no demo mode.");
        mode.SetValue(null, true);
        try
        {
            Invoke(window, "OpenCheck", WorkflowKind.Debloat);
            Pump(150);
            Click(Named<Button>(window, "MainGo"));
            Finish(window);
            Expect(Named<UIElement>(window, "TerminalPanel").IsVisible && Report(window).Length > 0, "Start check on Declutter Windows ends in a report.");
        }
        finally { mode.SetValue(null, false); }
    }

    private static void Asks(MainWindow window)
    {
        foreach (var (action, repair) in new[] { (1, RepairKind.HighPerformancePowerPlan), (2, RepairKind.PowerTimers), (3, RepairKind.HibernationDisable) })
        {
            var plan = Repairs.Plan(repair);
            foreach (bool yes in new[] { false, true })
            {
                string said = "";
                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
                timer.Tick += (_, _) =>
                {
                    if (window.OwnedWindows.OfType<ConfirmDialog>().SingleOrDefault() is not { IsVisible: true } dialog) return;
                    timer.Stop();
                    said = Text(dialog, "HeadingText") + "\n" + Text(dialog, "DetailText");
                    Click((Button)dialog.FindName(yes ? "OkButton" : "CancelButton"));
                };
                timer.Start();
                object? answer;
                try { answer = Method("ConfirmPowerAction").Invoke(window, [action]); }
                finally { timer.Stop(); }
                // The timers say which ones, as they are chosen on the page.
                string chosen = repair == RepairKind.PowerTimers ? "\n\nSleep AC: Never\nSleep battery: 60\nDisplay AC: 60\nDisplay battery: 15" : "";
                Same("what " + plan.Title + " asks", plan.Title + "\n" + plan.Effects + chosen, said);
                Expect(Equals(answer, yes), plan.Title + " only counts as confirmed after a yes, and the answer was " + (yes ? "yes" : "no") + ".");
            }
        }
        static string Text(ConfirmDialog dialog, string name) => ((TextBlock)dialog.FindName(name)).Text;
    }

    private static MethodInfo Method(string name) => typeof(MainWindow).GetMethod(name, Any) ?? throw new InvalidOperationException("FAILED: the window has no " + name + ".");
}
