using System.IO;
using System.Windows;
using System.Windows.Controls;
using KillerBench.Shell;
using static BenchWindow;

/// <summary>Repairs that were cut off, at the top of History: a person sees them, looks at them again, and closes them.</summary>
internal static class OpenRepairChecks
{
    private const string Spool = "Delete all waiting print jobs";

    internal static int Run()
    {
        using var desk = new FakeDesk { Elevated = true };
        return BenchWindow.Run(desk, window =>
        {
            NothingOpen(window);
            LooksAgain(window, desk);
            FromTheRepair(window, desk);
            Closes(window, desk);
            AfterARestart(window, desk);
            Broken(window, desk);
            StillRunning(window, desk);
            Demo(window, desk);
        }, "repairs that were cut off stand at the top of History, are looked at again without repairing anything, and only a person closes them.");
    }

    private static void NothingOpen(MainWindow window)
    {
        History(window);
        Expect(!Cards(window).IsVisible, "Without an open repair History looks as it always did.");
    }

    private static void LooksAgain(MainWindow window, FakeDesk desk)
    {
        string files = "3";
        desk.Answer = (probe, _) => probe == "service.running" ? FakeDesk.Says("Running", "The service is running.") : FakeDesk.Says(files, files + " files are waiting.");
        CutOff(desk, "printing.spool-clear");
        History(window);
        Expect(Cards(window).IsVisible && Lines(window, "OpenRepairs").Split('\n') is ["Unfinished repairs", _, Spool, _, "Check again"], "It stands there with its name: " + Lines(window, "OpenRepairs"));
        Expect(Lines(window, "OpenRepairs").Contains("Started " + DateTime.Now.ToString("d"), StringComparison.Ordinal), "And with the day on which it was started.");
        Same("first it is looked at", "Check again", Words(window));

        int changed = desk.Changed.Count;
        Click(window, "Check again");
        Expect(Lines(window, "OpenRepairs").Contains("Documents are waiting to be printed.",StringComparison.Ordinal) && Lines(window, "OpenRepairs").Contains("Needs a look", StringComparison.Ordinal), "The answer stands under it: " + Lines(window, "OpenRepairs"));
        Same("then it can be closed", "Check again, Close the record", Words(window));
        files = "0";
        Click(window, "Check again");
        Expect(Lines(window, "OpenRepairs").Contains("Clear", StringComparison.Ordinal) && !Lines(window, "OpenRepairs").Contains("Documents are waiting to be printed.",StringComparison.Ordinal), "Only the last answer counts: " + Lines(window, "OpenRepairs"));
        Expect(desk.Changed.Count == changed && desk.Desk.Store.ListOpen().Count == 1, "Looking repairs nothing and closes nothing.");
        Expect(Named<ListBox>(window, "SessionHistory").Items.Count == 0, "It isn't a result of its own.");
    }

    // The same repair doesn't run again, and its page says where to go.
    private static void FromTheRepair(MainWindow window, FakeDesk desk)
    {
        int changed = desk.Changed.Count;
        Open(window, "waiting print", Spool);
        BenchWindow.Click(Named<Button>(window, "MainGo"));
        Finish(window);
        Same("its page says that it is open", "This repair is still open from before", Report(window).ElementAtOrDefault(0));
        Same("and leads to it", "Unfinished repairs, Check again", Buttons(window));
        ClickReport(window, "Unfinished repairs");
        Pump(200);
        Expect(Named<UIElement>(window, "HistoryPage").IsVisible && Cards(window).IsVisible && Words(window) == "Check again", "It leads to History, and what was seen before doesn't count any more: " + Words(window));
        Expect(desk.Changed.Count == changed, "Nothing ran.");
    }

    private static void Closes(MainWindow window, FakeDesk desk)
    {
        Click(window, "Check again");
        Click(window, "Close the record");
        Expect(desk.Desk.Store.ListOpen().Count == 0 && !Cards(window).IsVisible, "A closed record is gone.");
        Same("the status line says so", Spool + ": the record is closed.", Named<TextBlock>(window, "StatusLabel").Text);

        // Somebody else finished or closed it while it stood here.
        CutOff(desk, "printing.spool-clear");
        History(window);
        Click(window, "Check again");
        string record = Directory.GetFiles(desk.Folder, "*.pending.json").Single();
        File.AppendAllText(record, " ");
        Click(window, "Close the record");
        Expect(File.Exists(record) && Words(window) == "Check again", "A record that changed meanwhile stays open and has to be looked at again: " + Words(window));
        Click(window, "Check again");
        Click(window, "Close the record");
        Expect(desk.Desk.Store.ListOpen().Count == 0, "Then it can be closed.");
    }

    private static void AfterARestart(MainWindow window, FakeDesk desk)
    {
        bool cleared = false;
        desk.Answer = (_, _) => cleared ? new PrimitiveResult(true, null, "") : FakeDesk.Says("Minimal", "safeboot Minimal");
        desk.Change = (_, _) => { cleared = true; return new(true, true, "") { RestartRequired = true }; };
        WindowsRepairs.FixAsync("boot.safeboot-clear", desk.Desk).GetAwaiter().GetResult();
        History(window);
        Expect(Lines(window, "OpenRepairs").Contains("Restart Windows, and then check it again.", StringComparison.Ordinal), "It says what it waits for: " + Lines(window, "OpenRepairs"));
        desk.Boot = "boot-2";
        Click(window, "Check again");
        Expect(Lines(window, "OpenRepairs").Contains("The repair is confirmed, and its record is closed.", StringComparison.Ordinal) && Words(window).Length == 0 && desk.Desk.Store.ListOpen().Count == 0,
            "After the restart the look confirms it: " + Lines(window, "OpenRepairs"));
        History(window);
        Expect(!Cards(window).IsVisible, "The next time it is gone.");
    }

    private static void Broken(MainWindow window, FakeDesk desk)
    {
        CutOff(desk, "printing.spool-clear");
        File.WriteAllText(Directory.GetFiles(desk.Folder, "*.pending.json").Single(), "{");
        History(window);
        Expect(Lines(window, "OpenRepairs").Contains("Damaged record", StringComparison.Ordinal) && Words(window) == "Close the record", "A damaged record can only be closed: " + Lines(window, "OpenRepairs") + " / " + Words(window));
        Click(window, "Close the record");
        Expect(desk.Desk.Store.ListOpen().Count == 0, "And that works.");
    }

    private static void StillRunning(MainWindow window, FakeDesk desk)
    {
        CutOff(desk, "printing.spool-clear");
        string name = desk.Desk.Store.ListOpen().Single().Id;
        using (new FileStream(Path.Combine(desk.Folder, name + ".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            History(window);
            Expect(Lines(window, "OpenRepairs").Contains("It is still running.", StringComparison.Ordinal) && Words(window).Length == 0, "What still runs is left alone: " + Lines(window, "OpenRepairs") + " / " + Words(window));
        }
    }

    // The demo shows nothing of the real computer, so not this either.
    private static void Demo(MainWindow window, FakeDesk desk)
    {
        var mode = typeof(KillerBench.App).GetProperty("DemoMode") ?? throw new MissingMemberException(nameof(KillerBench.App), "DemoMode");
        mode.SetValue(null, true);
        try
        {
            Expect(desk.Desk.Store.ListOpen().Count == 1, "One is open.");
            History(window);
            Expect(!Cards(window).IsVisible, "The demo doesn't show it.");
        }
        finally { mode.SetValue(null, false); }
    }

    internal static void CutOff(FakeDesk desk, string id)
    {
        var (answer, change) = (desk.Answer, desk.Change);
        desk.Answer = (_, _) => FakeDesk.Says("3", "3 files");
        desk.Change = (_, _) => new(true, false, "", "It was cut off.");
        WindowsRepairs.FixAsync(id, desk.Desk).GetAwaiter().GetResult();
        (desk.Answer, desk.Change) = (answer, change);
        Expect(desk.Desk.Store.ListOpen().Count == 1, id + " is open.");
    }

    private static void History(MainWindow window)
    {
        Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 0;
        Pump(50);
        Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 2;
        Pump(150);
    }

    private static Panel Cards(MainWindow window) => Named<Panel>(window, "OpenRepairs");

    private static string Words(MainWindow window) => string.Join(", ", Find<Button>(Cards(window)).Where(button => button.IsVisible).Select(button => button.Content));

    private static void Click(MainWindow window, string words)
    {
        if (Find<Button>(Cards(window)).SingleOrDefault(button => button.IsVisible && button.Content is string text && text == words) is not { } button) { Expect(false, "There is no button " + words + ", only: " + Words(window)); return; }
        BenchWindow.Click(button);
        Finish(window);
    }
}
