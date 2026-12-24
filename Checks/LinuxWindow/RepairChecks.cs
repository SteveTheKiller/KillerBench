using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;
using KillerBench;
using KillerBench.Engine.Linux;
using KillerBench.Shell;
using static ScanChecks;

/// <summary>A repair from the row that offers it to its proof. The window and the helper are the real ones, on recorded computers, and only the
/// password box is played. Every question for the password is counted.</summary>
internal static class RepairChecks
{
    internal static async Task RunAsync(RealWindow real)
    {
        string folder = Directory.CreateTempSubdirectory("kb-repairs-").FullName;
        var before = Desk.Current;
        try
        {
            await ClockAsync(real, Path.Combine(folder, "clock"));
            await PickAsync(real, Path.Combine(folder, "pick"));
            await EndsAsync(real, Path.Combine(folder, "ends"));
            await ReinstallAsync(real, Path.Combine(folder, "reinstall"));
            await EveryChangeAsync(real, Path.Combine(folder, "changes"));
            await OwnAsync(real, Path.Combine(folder, "own"));
        }
        finally
        {
            Desk.Current = before;
            Directory.Delete(folder, true);
        }
    }

    // Nothing to pick, one password, and Home knows about it afterward.
    private static async Task ClockAsync(RealWindow real, string folder)
    {
        const string Title = "Turn on clock sync", Synchronized = "/run/systemd/timesync/synchronized";
        var person = Person(LinuxRepairChecks.Off());
        var root = LinuxRepairChecks.Off().Change(LinuxRepairChecks.Switch, computer =>
        {
            foreach (var same in new[] { computer, person }) { LinuxRepairChecks.SwitchedOn(same); same.File(Synchronized, ""); }
        });
        var helper = Behind(person, root, folder);

        // The row says what is wrong, offers the repair, and has the command under it for people who want to do it themselves.
        await CheckAsync(real, "Network", "Clock");
        Contains(Texts(real), "\n" + Title + "\nSwitch it on with: sudo timedatectl set-ntp true", "the row's next step");
        Same("Fixable", Tone(real, "Network"), "the network's color on Home");
        real.Shoot("r1-row");

        // A click looks again and asks for nothing.
        real.Click(In(real, Title));
        await Shows(real, "Repair available");
        Same(Title + ", Network", Heading(real), "the heading of a repair and the area under it");
        Contains(Texts(real), "KillerBench can fix this for you.", "what it says about it");
        True(!Shown(real, "Fix now"), "nothing can be started before a person has seen what will change");
        real.Shoot("r2-look");

        // Then a person reads what will change, how to take it back, and that the system asks for the password.
        real.Click(In(real, "Fix it"));
        foreach (string part in new[] { "Here's what the fix will do", "The clock can jump, which programs with open sessions may notice.", "sudo timedatectl set-ntp false", "asks for your password" }) Contains(Texts(real), part, "what a person confirms");
        real.Shoot("r3-confirm");
        real.Click(In(real, "Cancel"));
        True(!Shown(real, "Fix now") && Shown(real, "Fix it"), "Cancel goes back");
        real.Click(In(real, "Fix it"));
        Same(0, helper.Asked.Count, "questions for the password before Fix now");
        real.Click(In(real, "Fix now"));
        await Shows(real, "Fixed");
        Same("repair", string.Join(",", helper.Asked), "questions for the password");
        Same(1, root.Asked.Count(command => command == LinuxRepairChecks.Switch), "how often it was done");
        Contains(Texts(real), "a time server answered after the service was switched on", "what was proven");
        Contains(Texts(real), "The clock is right and is kept right automatically.", "the check that ran again");
        Contains(real.Named<TextBlock>("CoverageLabel").Text ?? "", " 1 repairs run ", "the line at the bottom");
        True(!Shown(real, "Fix it"), "what is fixed isn't offered again");
        Same("Clear", Tone(real, "Network"), "the network's color on Home afterward");
        True(!Newest(real).Raw.Contains("Nothing was changed", StringComparison.OrdinalIgnoreCase), "the saved report doesn't deny it: " + Newest(real).Raw);
        real.Shoot("r4-fixed");

        // Looking again finds nothing to do.
        real.Click(In(real, "Check again"));
        await Shows(real, "Nothing to repair here");
        Same(1, helper.Asked.Count, "questions for the password in all");
        Recorded(person, root);
    }

    // Two services failed. A person picks one, sees what happens to that one, and the other one still stands there afterward.
    private static async Task PickAsync(RealWindow real, string folder)
    {
        const string Title = "Restart a failed service", Cups = "cups.service", Other = "bluetooth.service";
        static RecordedLinux Failing(RecordedLinux computer) => LinuxServiceRepairChecks.System(computer, Other).Answer("systemctl --user list-units --failed --output=json --no-pager", "[]");
        var person = Person(Failing(new()));
        var root = Failing(new RecordedLinux { IsRoot = true, UserId = 0, Home = "/root" });
        root.Change(LinuxServiceRepairChecks.Restart, _ =>
        {
            foreach (var same in new[] { person, root }) LinuxServiceRepairChecks.OneFailed(same, Other);
            root.Answer(LinuxServiceRepairChecks.State(Cups), LinuxServiceRepairChecks.Says("active", "running"));
        });
        var helper = Behind(person, root, folder);

        await CheckAsync(real, "Repair", "Services");
        real.Click(In(real, Title));
        await Shows(real, "Repair available");
        Contains(Texts(real), "Choose below which one you mean. That changes nothing yet.", "what it says before one is picked");
        True(!Shown(real, "Fix it") && Shown(real, Cups) && Shown(real, Other) && !Shown(real, "gdm.service"), "only what may be restarted can be picked, and nothing runs before that: " + Texts(real));
        real.Shoot("r5-choose");
        real.Click(In(real, Cups));
        await real.Until(() => Shown(real, "Fix it"), "the closer look at " + Cups);
        real.Click(In(real, "Fix it"));
        foreach (string part in new[] { "•  " + Cups, "Starts the service that you pick again.", "sudo systemctl stop " + Cups }) Contains(Texts(real), part, "what a person confirms");
        True(!Texts(real).Contains("•  " + Other, StringComparison.Ordinal), "the other one isn't part of it");
        real.Shoot("r6-confirm-picked");
        real.Click(In(real, "Fix now"));
        await Shows(real, "Fixed");
        Same("repair", string.Join(",", helper.Asked), "questions for the password");
        Same(1, root.Asked.Count(command => command == LinuxServiceRepairChecks.Restart), "how often it was restarted");
        Contains(Texts(real), "This one is fixed. The check still finds something else", "what it says with another one still failed");
        Contains(Texts(real), Title + ": " + Cups, "what was repaired");
        Same("Fixable", Tone(real, "Repair"), "the services' color on Home, with another one still failed");
        real.Shoot("r7-fixed-more");

        // The report before it can still be read. What it offered may be gone by now, so it only looks again.
        OpenFromHistory(real, back: 1);
        await Shows(real, "Repair available");
        True(!Shown(real, "Fix it") && Shown(real, "Check again"), "an older report only looks again");
        Recorded(person, root);
    }

    // It never says that nothing was changed when nobody knows, and never the other way round.
    private static async Task EndsAsync(RealWindow real, string folder)
    {
        const string Records = "Unfinished repairs";
        int turn = 0;
        (PlayedHelper Helper, RecordedLinux Root) Off(Action<RecordedLinux>? change = null, HelperEnd? hindrance = null)
        {
            var root = LinuxRepairChecks.Off().Change(LinuxRepairChecks.Switch, change ?? (computer => { LinuxRepairChecks.SwitchedOn(computer); computer.File("/run/systemd/timesync/synchronized", ""); }));
            var helper = new PlayedHelper(root, Path.Combine(folder, (++turn).ToString())) { Hindrance = hindrance };
            Desk.Current = new RealDesk(Person(LinuxRepairChecks.Off()), helper, helper.Own);
            return (helper, root);
        }
        async Task LookAsync()
        {
            await CheckAsync(real, "Network", "Clock");
            real.Click(In(real, "Turn on clock sync"));
            await Shows(real, "Repair available");
        }
        async Task FixAsync(string headline)
        {
            real.Click(In(real, "Fix it"));
            real.Click(In(real, "Fix now"));
            await Shows(real, headline);
        }

        // Somebody closes the password box, and goes on from there without another look.
        var (box, root) = Off();
        await LookAsync();
        box.End = HelperEnd.Dismissed;
        await FixAsync("Stopped");
        Contains(Texts(real), "No password was entered, so nothing was changed.", "a closed password box");
        Contains(real.Named<TextBlock>("CoverageLabel").Text ?? "", " 0 repairs run ", "the line at the bottom after a closed password box");
        real.Shoot("r8-dismissed");
        box.End = HelperEnd.NotAllowed;
        await FixAsync("Stopped");
        Contains(Texts(real), "The system didn't give the permission, so nothing was changed.", "no permission");
        // Esc while the password box is open.
        var typed = new TaskCompletionSource();
        (box.End, box.PasswordBox) = (HelperEnd.Answered, typed.Task);
        real.Click(In(real, "Fix it"));
        real.Click(In(real, "Fix now"));
        await real.Until(() => box.Asked.Count == 3, "the password box");
        Contains(real.Named<TextBox>("EvidenceBox").Text ?? "", "Your system asks for your password.", "what it says while the password box is open");
        real.Shoot("r9-password");
        real.Press(Avalonia.Input.Key.Escape);
        await Shows(real, "Stopped");
        Contains(Texts(real), "It was stopped. Nothing was changed.", "Esc before anything started");
        Same(0, root.Asked.Count(command => command == LinuxRepairChecks.Switch), "changes so far");
        box.PasswordBox = Task.CompletedTask;
        await FixAsync("Fixed");
        Same(1, root.Asked.Count(command => command == LinuxRepairChecks.Switch), "changes after the password");

        // Without the helper everything can be read, the reason stands there, and nothing can be started.
        (box, _) = Off(hindrance: HelperEnd.NotInstalled);
        await LookAsync();
        Contains(Texts(real), "The part of KillerBench that works as root isn't installed.", "why it can't be repaired from here");
        Contains(Texts(real), "sudo timedatectl set-ntp true", "the way that is left");
        True(!Shown(real, "Fix it"), "nothing can be started without the helper");
        Same(0, box.Asked.Count, "questions for the password without the helper");
        real.Shoot("r10-no-helper");

        // Meanwhile somebody else did it.
        (_, root) = Off();
        await LookAsync();
        LinuxRepairChecks.SwitchedOn(root);
        root.File("/run/systemd/timesync/synchronized", "");
        await FixAsync("Nothing to repair here");
        Same(0, root.Asked.Count(command => command == LinuxRepairChecks.Switch), "changes when it was already done");

        // Three ways of not knowing. The record says what happened, and the repair isn't offered a second time.
        foreach (var (what, set, says) in new (string, Action<PlayedHelper>, string)[]
        {
            ("the window stopped waiting", helper => helper.End = HelperEnd.GoesOn, "The repair goes on by itself, and its record tells how it ended."),
            ("the answer got lost", helper => helper.End = HelperEnd.Lost, "The answer got lost, so it isn't known whether anything was changed."),
            ("something nobody expected", helper => helper.Breaks = new InvalidOperationException("Broken pipe"), "The system said: Broken pipe")
        })
        {
            (box, _) = Off();
            await LookAsync();
            set(box);
            await FixAsync("Verification incomplete");
            Contains(Texts(real), says, what);
            True(!Texts(real).Contains("Nothing was changed", StringComparison.OrdinalIgnoreCase), what + ", and it doesn't claim that nothing was changed: " + Texts(real));
            True(!Newest(real).Raw.Contains("nothing was changed", StringComparison.OrdinalIgnoreCase), what + ", and the saved report doesn't either: " + Newest(real).Raw);
            True(!Shown(real, "Fix it") && Shown(real, Records), what + ", so it leads to the unfinished repairs and doesn't run again");
        }
        real.Shoot("r11-lost");

        // It ran, and the proof didn't come. The next try sees its record, changes nothing and says so.
        (box, root) = Off(LinuxRepairChecks.SwitchedOn);
        await LookAsync();
        await FixAsync("Verification incomplete");
        Contains(Texts(real), "The repair ran, but the result isn't what it should be", "a repair without its proof");
        True(!Shown(real, "Fix it") && !Shown(real, "Turn on clock sync") && Shown(real, Records), "a repair without its proof leads to the unfinished repairs and isn't offered beside them");
        real.Shoot("r12-unproven");
        real.Click(In(real, "Check again"));
        await Shows(real, "Repair available");
        await FixAsync("This repair is still open from before");
        Same(1, root.Asked.Count(command => command == LinuxRepairChecks.Switch), "changes while the record is open");
        Contains(real.Named<TextBlock>("CoverageLabel").Text ?? "", " 0 repairs run ", "the line at the bottom while the record is open");
        real.Click(In(real, Records));
        Same(2, real.Named<ListBox>("WorkspaceNavigation").SelectedIndex, "the page with the unfinished repairs");
    }

    // Here even looking takes root. No click asks for the password without saying so first, and the check that reads every file doesn't run again by itself.
    private static async Task ReinstallAsync(RealWindow real, string folder)
    {
        const string Title = "Install a damaged package again", Package = "libfoo1:amd64", Asks = "Your system asks for your password.";
        const string Again = "apt-get install --reinstall --yes --no-remove --option Dpkg::Options::=--force-confold libfoo1:amd64=1.4-2";
        var person = Person(LinuxPackageRepairChecks.Damaged(false));
        var root = LinuxPackageRepairChecks.Damaged(true).Change(Again, computer => computer.Answer(LinuxPackageRepairChecks.Verify + " " + Package, ""));
        var helper = Behind(person, root, folder);

        await CheckAsync(real, "Updates", "Program files");
        real.Click(In(real, Title));
        Same(0, helper.Asked.Count, "questions for the password after opening the repair");
        string page = string.Join("\n", real.Named<StackPanel>("PageBody").GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text));
        Contains(page, "Downloads the same version again and puts its files back.", "the page of a repair");
        Same(2, page.Split(Asks).Length - 1, "how often the page says that the password is asked for: " + page);
        Contains(page, "It counts as repaired when every file of the package is as it was brought.", "when it counts as repaired");
        real.Shoot("r13-page");
        real.Click(real.Named<Button>("MainGo"));
        await Shows(real, "Repair available");
        Same("look", string.Join(",", helper.Asked), "questions for the password for the list");
        Contains(Texts(real), "Choose below which one you mean. That changes nothing yet. " + Asks, "what it says before a click that asks for the password");
        real.Click(In(real, Package));
        await real.Until(() => Shown(real, "Fix it"), "the closer look at " + Package);
        Same("look,look", string.Join(",", helper.Asked), "questions for the password for the closer look");
        real.Click(In(real, "Fix it"));
        foreach (string part in new[] { "Everything that changes", "1.4-2", Asks }) Contains(Texts(real), part, "what a person confirms");
        real.Click(In(real, "Fix now"));
        await Shows(real, "Fixed");
        Same("look,look,repair", string.Join(",", helper.Asked), "questions for the password in all");
        Same(1, root.Asked.Count(command => command == Again), "how often it was installed again");
        Contains(Texts(real), "The check didn't run again afterward", "a check that takes minutes");
        Same(1, person.Asked.Count(command => command == LinuxPackageRepairChecks.Verify), "how often every file was read");
        Same("Incomplete", Tone(real, "Updates"), "the color of an area whose last answer is out of date");
        real.Shoot("r14-fixed-unseen");
        Recorded(person, root);
    }

    // The confirmation covers the whole list, so the whole list is there, however long it is.
    private static async Task EveryChangeAsync(RealWindow real, string folder)
    {
        const string Ask = "apt-get -s install -f", Title = "Fix broken dependencies";
        string plan = "40 upgraded, 0 newly installed, 0 to remove and 0 not upgraded.\n" + string.Concat(Enumerable.Range(10, 40).Select(i => $"Inst part{i} [1.0-1] (1.0-2 Debian:13.2/stable [amd64])\n")) + string.Concat(Enumerable.Range(10, 40).Select(i => $"Conf part{i} (1.0-2 Debian:13.2/stable [amd64])\n"));
        var person = Person(LinuxPackageRepairChecks.Apt(false).Answer(Ask, plan));
        Behind(person, LinuxPackageRepairChecks.Apt(true).Answer(Ask, plan), folder);
        await CheckAsync(real, "Updates", "Package dependencies");
        real.Click(In(real, Title));
        await Shows(real, "Repair available");
        real.Click(In(real, "Fix it"));
        string shown = Texts(real);
        foreach (int i in Enumerable.Range(10, 40)) Contains(shown, $"•  part{i}: 1.0-1 to 1.0-2", "every package that changes");
        real.Shoot("r15-forty");
        var now = In(real, "Fix now");
        now.BringIntoView();
        real.Settle();
        var scroll = now.FindAncestorOfType<ScrollViewer>() ?? throw new Exception("The report doesn't scroll.");
        True(Avalonia.VisualExtensions.TranslatePoint(now, new(0, now.Bounds.Height), scroll) is { } end && end.Y <= scroll.Bounds.Height, "the button under a long list can be reached");
        real.Click(In(real, "Cancel"));
        Recorded(person);
    }

    // It is the person's own file, so nothing asks for the password. KillerBench does it itself, and the window waits for it when somebody closes it.
    private static async Task OwnAsync(RealWindow real, string folder)
    {
        const string Title = "Move a blocking sign-in file aside";
        bool closed = false;
        string waiting = "";
        void Closing(object? sender, WindowClosingEventArgs e) { if (!e.Cancel) (closed, e.Cancel) = (true, true); }
        using var asked = new ManualResetEventSlim();
        var person = Person(LinuxPersonalRepairChecks.Blocked());
        person.Change(LinuxPersonalRepairChecks.Aside, computer =>
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                real.Window.Close();
                waiting = closed ? "It closed." : real.Named<TextBlock>("StatusLabel").Text ?? "";
                asked.Set();
            });
            True(asked.Wait(TimeSpan.FromSeconds(10)), "the window was asked to close");
            computer.Gone(LinuxPersonalRepairChecks.File);
        });
        var helper = Behind(person, new RecordedLinux(), folder);
        await CheckAsync(real, "Diagnostics", "Sign-in files");
        real.Click(In(real, Title));
        // There is only one to pick, so it is picked already.
        await real.Until(() => Shown(real, "Fix it"), "the look at the only file");
        real.Click(In(real, "Fix it"));
        foreach (string part in new[] { "•  .Xauthority", "This is your own, so it needs no password.", "mv ~/.Xauthority.killerbench-old ~/.Xauthority" }) Contains(Texts(real), part, "what a person confirms");
        True(!Texts(real).Contains("asks for your password", StringComparison.Ordinal), "nothing says that a password is needed");
        real.Shoot("r16-own");
        real.Window.Closing += Closing;
        try
        {
            real.Click(In(real, "Fix now"));
            await Shows(real, "Fixed");
            Contains(waiting, "Closing after the active operation stops.", "what it says when it is closed halfway");
            True(closed, "it closes when the repair is done");
        }
        finally { real.Window.Closing -= Closing; }
        Same(0, helper.Asked.Count, "questions for the password for the person's own file");
        // Whoever closes the window doesn't wait for another look at everything.
        Contains(Texts(real), "The check didn't run again afterward", "the check after closing");

        // Closing was asked for once. The next repair doesn't close the window again.
        closed = false;
        person = Person(LinuxPersonalRepairChecks.Movable());
        Behind(person, new RecordedLinux(), folder);
        real.Click(In(real, "Check again"));
        await real.Until(() => Shown(real, "Fix it"), "the look at the file that came back");
        real.Window.Closing += Closing;
        try
        {
            real.Click(In(real, "Fix it"));
            real.Click(In(real, "Fix now"));
            await Shows(real, "Fixed");
            True(!closed, "a repair doesn't close the window by itself");
            // The settings folder belongs to root too, and that isn't for KillerBench to change.
            Contains(Texts(real), "This one is fixed. The check still finds something else", "what is left");
        }
        finally { real.Window.Closing -= Closing; }
        Recorded(person);
    }

    // ---- The computers ----

    private static RecordedLinux Person(RecordedLinux computer)
    {
        (computer.IsRoot, computer.UserId, computer.Home) = (false, 1000, "/home/person");
        return PlayedHelper.Placed(computer);
    }

    /// <summary>Puts a person's computer behind the window, and the same one as root sees it behind the helper.</summary>
    private static PlayedHelper Behind(RecordedLinux person, RecordedLinux root, string folder)
    {
        var helper = new PlayedHelper(root, folder);
        Desk.Current = new RealDesk(person, helper, helper.Own);
        return helper;
    }

    // The window shows whatever goes wrong as unknown, so a question that nobody recorded would look like a finding.
    private static void Recorded(params RecordedLinux[] computers) => Same("", string.Join("; ", computers.SelectMany(computer => computer.Missing)), "questions that weren't recorded");

    // ---- The window ----

    /// <summary>Opens a check from its area and runs it.</summary>
    private static async Task CheckAsync(RealWindow real, string area, string check)
    {
        real.Click(Row(real.Named<ListBox>("CategoryList"), area));
        real.Named<ListBox>("CheckTabs").SelectedIndex = 0;
        real.Settle();
        real.Click(Button(real, check));
        real.Click(real.Named<Button>("MainGo"));
        await Report(real);
    }

    private static async Task Shows(RealWindow real, string headline)
    {
        await real.Until(() => real.Named<Button>("OverviewCheckButton").IsEnabled && Texts(real).StartsWith(headline + "\n", StringComparison.Ordinal), "\"" + headline + "\". It says: " + Texts(real));
        real.Settle();
    }

    /// <summary>Opens a report from History, counted back from the newest.</summary>
    private static void OpenFromHistory(RealWindow real, int back)
    {
        real.Click(real.Named<Button>("SidebarHistory"));
        var history = real.Named<ListBox>("SessionHistory");
        int index = history.ItemCount - 1 - back;
        history.ScrollIntoView(index);
        real.Settle();
        var row = history.ContainerFromIndex(index) ?? throw new Exception("History doesn't show row " + index + ".");
        real.Click(row);
        real.Click(row.GetVisualDescendants().OfType<Button>().First(button => button.Name == "HistoryFullReport"));
    }

    private static Button? Find(RealWindow real, string name) => real.Named<StackPanel>("ReportContent").GetVisualDescendants().OfType<Button>()
        .FirstOrDefault(button => button.IsEffectivelyVisible && (AutomationProperties.GetName(button) == name || button.Content is string text && text == name));
    private static Button In(RealWindow real, string name) => Find(real, name) ?? throw new Exception("The report has no button " + name + ": " + Texts(real));
    private static bool Shown(RealWindow real, string name) => Find(real, name) is not null;
    private static string Heading(RealWindow real) => real.Named<TextBlock>("CategoryTitle").Text + ", " + real.Named<TextBlock>("CategoryDescription").Text;
    private static string Tone(RealWindow real, string area) => real.Named<ListBox>("SystemAreas").Items.OfType<ToolCategory>().Single(part => part.Id == area).Tone;
    private static PageReport Newest(RealWindow real) => (real.Window.FindControl<ListBox>("SessionHistory") ?? throw new Exception("There is no History.")).Items.OfType<SessionReport>().Last().Report ?? throw new Exception("The newest row has no report.");
}
