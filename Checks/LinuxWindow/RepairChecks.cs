using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;
using KillerBench;
using KillerBench.Controls;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Linux;
using KillerBench.Services;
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
            Headings(real);
            await ClockAsync(real, Path.Combine(folder, "clock"));
            await PickAsync(real, Path.Combine(folder, "pick"));
            await EndsAsync(real, Path.Combine(folder, "ends"));
            await ReinstallAsync(real, Path.Combine(folder, "reinstall"));
            await EveryChangeAsync(real, Path.Combine(folder, "changes"));
            await OwnAsync(real, Path.Combine(folder, "own"));
            await SystemRecordsAsync(real, Path.Combine(folder, "records"));
            await OwnRecordsAsync(real, Path.Combine(folder, "own-records"));
        }
        finally
        {
            Desk.Current = before;
            Directory.Delete(folder, true);
        }
    }

    internal static async Task RunDeeperAsync(RealWindow real)
    {
        string folder = Directory.CreateTempSubdirectory("kb-deeper-").FullName;
        var before = Desk.Current;
        try { await DeeperAsync(real, folder); }
        finally
        {
            Desk.Current = before;
            Directory.Delete(folder, true);
        }
    }

    // Trash Polka's own red is hard to read on its ink, so a page's title, the glyph beside it and the headings are lighter there, as on
    // Windows. Every other theme and accent keeps its own color for them.
    private static void Headings(RealWindow real)
    {
        real.Click(Row(real.Named<ListBox>("CategoryList"), "Network"));
        real.Named<ListBox>("CheckTabs").SelectedIndex = 0;
        real.Settle();
        real.Click(Button(real, "Turn on clock sync"));
        string Of(IBrush? brush) => (brush as ISolidColorBrush)?.Color.ToString() ?? "nothing";
        string Own() => Of(real.Window.FindResource("PrimaryBrush") as IBrush);
        string Shown()
        {
            real.Settle();
            var small = new[] { "PageBody", "PageMore" }.SelectMany(host => real.Named<StackPanel>(host).GetVisualDescendants().OfType<TextBlock>())
                .Where(text => text.IsEffectivelyVisible && text is { FontSize: 13, FontWeight: FontWeight.SemiBold, Margin.Bottom: 5 or 6 }).ToArray();
            True(small.Length >= 4, "the page has small headings: " + string.Join(", ", small.Select(text => text.Text)));
            // Most of them stand on pages that aren't open, so they are asked for by name and not looked for on the screen.
            T There<T>(string name) where T : Control => real.Window.FindControl<T>(name) ?? throw new Exception("There is no " + name + ".");
            var titles = new[] { "OverviewHeadline", "HistoryTitle", "CategoryTitle", "AreaTitle", "EvidenceTitle" }.Select(name => There<TextBlock>(name).Foreground);
            var glyphs = new[] { "HistoryArt", "ToolArt", "SelectedAreaArt" }.Select(name => There<AreaIllustration>(name).Stroke);
            return string.Join(", ", titles.Concat(glyphs).Concat(small.Select(text => text.Foreground)).Select(Of).Distinct());
        }
        var (theme, accent) = (ThemeManager.Current, ThemeManager.AccentChoiceFor(Theme.TrashPolka));
        try
        {
            foreach (var one in Enum.GetValues<Theme>())
            {
                ThemeManager.Apply(one);
                foreach (var color in one == Theme.TrashPolka ? Enum.GetValues<Accent>() : [accent])
                {
                    if (one == Theme.TrashPolka) ThemeManager.ApplyAccent(one, color);
                    bool red = one == Theme.TrashPolka && color == Accent.Red;
                    if (red) Same(Color.Parse("#D7263D").ToString(), Own(), "what isn't a heading in Trash Polka");
                    Same(red ? Color.Parse("#FF5A63").ToString() : Own(), Shown(), "the titles, glyphs and headings of " + one + " in " + color);
                    if (red) real.Shoot("r0-headings");
                }
            }
        }
        finally { ThemeManager.ApplyAccent(Theme.TrashPolka, accent); ThemeManager.Apply(theme); real.Settle(); }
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
        Contains(Texts(real), "Or do it yourself with: sudo systemctl restart " + Cups, "the command for the one that was picked");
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
            Desk.Current = new RealDesk(Person(LinuxRepairChecks.Off().Tool("dpkg", "apt-get").File("/var/lib/dpkg/status", "")), helper, helper.Own);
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
        const string Install = "sudo apt update && sudo apt install killerbench";
        Contains(Texts(real), "The part of KillerBench that works as root isn't installed.", "why it can't be repaired from here");
        Contains(Texts(real), Install, "how to get that part");
        Contains(Texts(real), "sudo timedatectl set-ntp true", "the way that is left");
        True(!Shown(real, "Fix it"), "nothing can be started without the helper");
        await CopiedAsync(In(real, "Copy command"));
        real.Shoot("r10-no-helper");
        // The page says the same before anybody has looked.
        real.Named<ListBox>("CheckTabs").SelectedIndex = 0;
        real.Settle();
        await SearchChecks.Open(real, Part<ListBox>(real, "TitleSearchResults"), "Turn on clock sync", "Turn on clock sync");
        var page = real.Named<StackPanel>("PageBody");
        Contains(string.Join("\n", page.GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text)), Install, "how to get that part, on the repair's page");
        await CopiedAsync(page.GetVisualDescendants().OfType<Button>().Single(button => button.Content as string == "Copy command"));
        real.Shoot("r10-no-helper-page");
        Same(0, box.Asked.Count, "questions for the password without the helper");
        // Here already the look needs root, so nothing was found out. Both ways are still there.
        box.End = HelperEnd.NotInstalled;
        await SearchChecks.Open(real, Part<ListBox>(real, "TitleSearchResults"), "Write the boot menu again", "Write the boot menu again");
        real.Click(real.Named<Button>("MainGo"));
        await real.Until(() => Texts(real).Contains("Or do it yourself with: sudo update-grub", StringComparison.Ordinal), "the command without a look: " + Texts(real));
        Same(1, Texts(real).Split(Install).Length - 1, "how often it says how to get that part, after a look that couldn't be done");
        await CopiedAsync(In(real, "Copy command"));
        real.Shoot("r10-no-helper-look");

        async Task CopiedAsync(Button copy)
        {
            var board = real.Window.Clipboard ?? throw new Exception("There is no clipboard.");
            await Avalonia.Input.Platform.ClipboardExtensions.SetTextAsync(board, "");
            real.Click(copy);
            string text = await Avalonia.Input.Platform.ClipboardExtensions.TryGetTextAsync(board) ?? "";
            True(text.EndsWith(Install, StringComparison.Ordinal) && text.StartsWith("sudo ", StringComparison.Ordinal) && !text.Contains('\n'), "the command is what gets copied: " + text);
        }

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

    // Records of the system's repairs belong to root. The window says that they may be there, and asks for the password only when somebody wants to see them.
    private static async Task SystemRecordsAsync(RealWindow real, string folder)
    {
        const string Clock = "Turn on clock sync", Locked = "Repairs of the system that were cut off show only with your password.";
        var person = Person(LinuxRepairChecks.Off());
        var root = LinuxRepairChecks.Off().Change(LinuxRepairChecks.Switch, LinuxRepairChecks.SwitchedOn);
        var helper = Behind(person, root, folder);
        real.Click(real.Named<Button>("SidebarHistory"));
        await Listed(real, () => !real.Named<StackPanel>("OpenRepairs").IsVisible, "nothing about unfinished repairs where nothing was ever repaired");

        await CheckAsync(real, "Network", "Clock");
        real.Click(In(real, Clock));
        await Shows(real, "Repair available");
        real.Click(In(real, "Fix it"));
        // From the first repair on, the helper's folder is there, and nobody but root can look inside.
        person.Fact(HelperPlace.Records, new(0, 0, default) { Mode = 0x41C0 });
        real.Click(In(real, "Fix now"));
        await Shows(real, "Verification incomplete");
        real.Click(In(real, "Unfinished repairs"));
        await Listed(real, () => Records(real).Contains(Locked, StringComparison.Ordinal), "the line about the system's repairs");
        Same("repair", string.Join(",", helper.Asked), "questions for the password after opening History");
        real.Shoot("r17-locked");

        helper.End = HelperEnd.Dismissed;
        real.Click(Record(real, "Show them"));
        await Listed(real, () => Records(real).Contains("No password was entered", StringComparison.Ordinal), "why they still don't show");
        helper.End = HelperEnd.Answered;
        real.Click(Record(real, "Show them"));
        await Listed(real, () => Records(real).Contains(Clock, StringComparison.Ordinal), "the open repair");
        Same("repair,look,look", string.Join(",", helper.Asked), "questions for the password for the list");
        Contains(Records(real), "Looking at one of the system and closing it both ask for your password.", "what it says before the next question for the password");
        Contains(Records(real), "Started ", "when it was started");
        True(RecordOrNull(real, "Close the record: " + Clock) is null && RecordOrNull(real, "Show them") is null, "a record can't be closed before somebody has looked at it: " + Records(real));
        real.Shoot("r18-listed");

        // Esc while the password box is open leaves everything as it is.
        var typed = new TaskCompletionSource();
        helper.PasswordBox = typed.Task;
        real.Click(Record(real, "Check again: " + Clock));
        await Listed(real, () => RecordOrNull(real, "Stop: " + Clock) is not null, "the look that can be stopped");
        real.Press(Avalonia.Input.Key.Escape);
        await Listed(real, () => RecordOrNull(real, "Check again: " + Clock) is { IsEnabled: true }, "the card after Esc");
        True(RecordOrNull(real, "Close the record: " + Clock) is null, "a look that was stopped has seen nothing");
        helper.PasswordBox = Task.CompletedTask;

        real.Click(Record(real, "Check again: " + Clock));
        await Listed(real, () => RecordOrNull(real, "Close the record: " + Clock) is not null, "what the look said");
        Contains(Records(real), "no time server answered", "what is still missing");
        Contains(Records(real), "Closing repairs nothing. Afterwards the same repair can run again.", "what closing does");
        real.Shoot("r19-reviewed");

        // Somebody leaves and comes back. The list is still there, and nobody types a password again for it. The look is out of date.
        real.Click(real.Named<Button>("SidebarHome"));
        int asked = helper.Asked.Count;
        real.Click(real.Named<Button>("SidebarHistory"));
        await Listed(real, () => RecordOrNull(real, "Check again: " + Clock) is not null, "the list after coming back");
        True(helper.Asked.Count == asked && RecordOrNull(real, "Close the record: " + Clock) is null, "coming back asks for nothing and looks at nothing");
        root.File("/run/systemd/timesync/synchronized", "");
        real.Click(Record(real, "Check again: " + Clock));
        await Listed(real, () => RecordOrNull(real, "Close the record: " + Clock) is not null, "the second look");
        Contains(Records(real), "Clear\n", "a repair that worked after all");
        real.Shoot("r20-worked");
        real.Click(Record(real, "Close the record: " + Clock));
        await Listed(real, () => Records(real).Contains("No repair is open.", StringComparison.Ordinal), "the list after closing");
        Contains(real.Named<TextBlock>("StatusLabel").Text ?? "", Clock + ": the record is closed.", "the footer after closing");
        Same("repair", helper.Asked[^1], "the permission for closing");
        Same(1, root.Asked.Count(command => command == LinuxRepairChecks.Switch), "changes during all of this");
        Recorded(person, root);

        // A record that was closed on the command line meanwhile, or changed.
        person = Person(LinuxRepairChecks.Off());
        person.Fact(HelperPlace.Records, new(0, 0, default) { Mode = 0x41C0 });
        root = LinuxRepairChecks.Off().Change(LinuxRepairChecks.Switch, LinuxRepairChecks.SwitchedOn);
        folder += "-2";
        helper = Behind(person, root, folder);
        await CheckAsync(real, "Network", "Clock");
        real.Click(In(real, Clock));
        await Shows(real, "Repair available");
        real.Click(In(real, "Fix it"));
        real.Click(In(real, "Fix now"));
        await Shows(real, "Verification incomplete");
        real.Click(In(real, "Unfinished repairs"));
        // After a repair the old list isn't believed anymore.
        await Listed(real, () => Records(real).Contains(Locked, StringComparison.Ordinal), "the line about the system's repairs after another repair");
        real.Click(Record(real, "Show them"));
        await Listed(real, () => RecordOrNull(real, "Check again: " + Clock) is not null, "the open repair");
        Directory.Delete(Path.Combine(folder, "records"), true);
        real.Click(Record(real, "Check again: " + Clock));
        await Listed(real, () => Records(real).Contains("This record isn't open anymore.", StringComparison.Ordinal) && RecordOrNull(real, "Check again: " + Clock) is null, "a record that somebody else closed");
        Recorded(person, root);
    }

    // The person's own records need no password at any step, and one that can't be read says so and can only be closed.
    private static async Task OwnRecordsAsync(RealWindow real, string folder)
    {
        const string Title = "Move a blocking sign-in file aside: .Xauthority";
        var person = Person(LinuxPersonalRepairChecks.Movable(moves: false));
        var helper = Behind(person, new RecordedLinux(), folder);
        await CheckAsync(real, "Diagnostics", "Sign-in files");
        real.Click(In(real, "Move a blocking sign-in file aside"));
        await real.Until(() => Shown(real, "Fix it"), "the look at the file");
        real.Click(In(real, "Fix it"));
        real.Click(In(real, "Fix now"));
        await Shows(real, "Verification incomplete");
        await File.WriteAllTextAsync(Path.Combine(helper.Own, "records", new string('C', 64) + ".pending.json"), "?");
        real.Click(In(real, "Unfinished repairs"));
        await Listed(real, () => RecordOrNull(real, "Check again: " + Title) is not null, "the person's own open repair");
        True(!Records(real).Contains("password", StringComparison.Ordinal), "nothing says that a password is needed: " + Records(real));
        Contains(Records(real), "This record can't be read anymore, so nobody can tell what was being repaired.", "a damaged record");
        True(RecordOrNull(real, "Check again: Damaged record") is null, "a damaged record can't be looked at");
        real.Click(Record(real, "Check again: " + Title));
        await Listed(real, () => RecordOrNull(real, "Close the record: " + Title) is not null, "the look without a password");
        Contains(Records(real), "~/.Xauthority still belongs to another account.", "what the look said");
        real.Shoot("r21-own-records");
        real.Click(Record(real, "Close the record: Damaged record"));
        await Listed(real, () => !Records(real).Contains("Damaged record", StringComparison.Ordinal), "the damaged record after closing");
        real.Click(Record(real, "Close the record: " + Title));
        await Listed(real, () => !real.Named<StackPanel>("OpenRepairs").IsVisible, "nothing left when everything is closed");
        Same(0, helper.Asked.Count, "questions for the password for the person's own records");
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

    // What this account can't read, root can. The row that says so has a button, and one password is enough for the whole report.
    private static async Task DeeperAsync(RealWindow real, string folder)
    {
        const string Look = "Look with your password";
        RecordedLinux Closed() => Person(LinuxRepairChecks.Off()).File("/etc/snapper/configs/root", "").Fail("snapper --machine-readable csv --iso --config root list --columns number,date", "No permissions.");
        var person = Closed();
        var helper = Behind(person, LinuxRepairChecks.Off(), folder);
        await CheckAsync(real, "Storage", "Snapshots");
        Contains(Texts(real), "Couldn't check", "what the account can't read");
        Same(0, helper.Asked.Count, "questions for the password before the click");
        real.Shoot("r30-closed");

        // Without the password the answer stays, and so does the button.
        helper.End = HelperEnd.Dismissed;
        real.Click(In(real, Look));
        await real.Until(() => helper.Asked.Count == 1 && Shown(real, Look), "the same report again");
        Contains(Texts(real), "Couldn't check", "the answer without the password");
        Contains(real.Named<TextBlock>("StatusLabel").Text ?? "", "No password was entered", "the footer");
        // Something that nobody expected leaves the report too, and says what it was.
        (helper.End, helper.Breaks) = (HelperEnd.Answered, new InvalidOperationException("The helper broke."));
        real.Click(In(real, Look));
        await real.Until(() => helper.Asked.Count == 2 && Shown(real, Look), "the same report after a failure");
        Contains(real.Named<TextBlock>("StatusLabel").Text ?? "", "The helper broke.", "the footer after a failure");
        helper.Breaks = null;

        // Esc while the password box is open stops the question.
        var box = new TaskCompletionSource();
        helper.PasswordBox = box.Task;
        real.Click(In(real, Look));
        await real.Until(() => helper.Asked.Count == 3, "the password box");
        Contains(real.Named<TextBox>("EvidenceBox").Text ?? "", "Your system asks for your password.", "what it says meanwhile");
        real.Shoot("r31-asking");
        real.Press(Avalonia.Input.Key.Escape);
        await real.Until(() => Shown(real, Look), "the report after Esc");
        // It may have been stopped after the password was typed, so it says nothing about that.
        Contains(real.Named<TextBlock>("StatusLabel").Text ?? "", "It was stopped.", "the footer after Esc");
        helper.PasswordBox = Task.CompletedTask;

        // With it, the answer of root counts, and nobody is asked a second time.
        real.Click(In(real, Look));
        await real.Until(() => helper.Asked.Count == 4 && real.Named<Button>("OverviewCheckButton").IsEnabled && !Shown(real, Look), "the answer of root. It says: " + Texts(real));
        True(!Texts(real).Contains("Couldn't check", StringComparison.Ordinal), "nothing is unknown anymore: " + Texts(real));
        Same("look,look,look,look", string.Join(",", helper.Asked), "what the password was asked for");
        Same("NotPresent", string.Join(",", Newest(real).Scan.Checks.Select(check => check.Status)), "the newest report in History");
        real.Shoot("r32-root");

        // Where nothing can ask for the password there is no button, and the command in the text is the way.
        helper = new PlayedHelper(LinuxRepairChecks.Off(), folder) { Hindrance = HelperEnd.NoPasswordBox };
        Desk.Current = new RealDesk(Closed(), helper, helper.Own);
        await CheckAsync(real, "Storage", "Snapshots");
        True(!Shown(real, Look), "no button without a password box");

        // In the full scan one password answers for every row. In a problem the check's own page has the full answer.
        Desk.Current = new DemoDesk { Pace = TimeSpan.Zero };
        real.Click(real.Named<Button>("SidebarHome"));
        real.Click(real.Named<Button>("OverviewCheckButton"));
        await Report(real);
        real.Click(In(real, Look));
        await real.Until(() => !Shown(real, Look) && Texts(real).Contains("Package lists", StringComparison.Ordinal), "the scan with the boot menu in it");
        Same(45, Newest(real).Scan.Checks.Count, "checks in the scan");
        Same("Clear", Tone(real, "Startup"), "the color of starting up");
        // The same button in an older report brings news about the boot menu. What was put right since then stays right on Home, also where root is asked again.
        var flatpak = new BrokenFlatpak { Pace = TimeSpan.Zero };
        Desk.Current = flatpak;
        real.Click(real.Named<Button>("SidebarHome"));
        real.Click(real.Named<Button>("OverviewCheckButton"));
        await Report(real);
        Contains(Texts(real), "Flatpak lost some files.", "what the older scan found");
        flatpak.Broken = false;
        await CheckAsync(real, "Updates", "Flatpak");
        await Desk.Current.AskAsync(new(HelperRequest.CurrentVersion, HelperTask.Repair) { Repair = "packages.refresh-lists", Confirmed = "demo" }, new Progress<HelperReply>(), default);
        await CheckAsync(real, "Updates", "Package lists");
        // A check that takes minutes was left unknown further up, so the area isn't clear. It has nothing to repair anymore, and that is what counts here.
        string updates = Tone(real, "Updates");
        True(updates != "Fixable", "the color of updates after the repair: " + updates);
        OpenFromHistory(real, 2);
        Contains(Texts(real), "Flatpak lost some files.", "the older scan");
        real.Click(In(real, Look));
        await real.Until(() => !Shown(real, Look) && real.Named<Button>("OverviewCheckButton").IsEnabled, "the older scan with the boot menu in it");
        True(!Texts(real).Contains("Flatpak lost some files.", StringComparison.Ordinal), "the row says what is so now");
        Same(updates + ",Clear", Tone(real, "Updates") + "," + Tone(real, "Startup"), "updates stay as they were checked last, and starting up is known");
        Desk.Current = new DemoDesk { Pace = TimeSpan.Zero };
        await SearchChecks.Open(real, real.Window.FindControl<ListBox>("TitleSearchResults") ?? throw new Exception("There is no list."), "doesn't start properly", "The computer doesn't start properly");
        real.Click(real.Named<Button>("MainGo"));
        await Report(real);
        real.Click(In(real, Look));
        await real.Until(() => Heading(real) == "Boot menu, Startup" && Texts(real).Contains("Clear", StringComparison.Ordinal), "the boot menu's own page. It is " + Heading(real) + ": " + Texts(real));
        Recorded(person);
    }

    /// <summary>A computer whose Flatpak is broken until it is put right.</summary>
    private sealed class BrokenFlatpak : DemoDesk
    {
        internal bool Broken { get; set; } = true;
        protected override CheckResult Result(LinuxCheck check) =>
            check.Id == "packages.flatpak" && Broken ? new(check.Id, check.Area, check.Title, CheckStatus.Problem, "Flatpak lost some files.") : base.Result(check);
    }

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
        // A scan has more checks than the page is high, and its buttons stand under them.
        var full = row.GetVisualDescendants().OfType<Button>().First(button => button.Name == "HistoryFullReport");
        full.BringIntoView();
        real.Settle();
        real.Click(full);
    }

    // The unfinished repairs at the top of History.
    private static string Records(RealWindow real) => string.Join("\n", real.Named<StackPanel>("OpenRepairs").GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text));
    private static Button? RecordOrNull(RealWindow real, string name) => real.Named<StackPanel>("OpenRepairs").GetVisualDescendants().OfType<Button>().FirstOrDefault(button => button.IsEffectivelyVisible && AutomationProperties.GetName(button) == name);
    private static Button Record(RealWindow real, string name) => RecordOrNull(real, name) ?? throw new Exception("There is no button " + name + ": " + Records(real));
    private static Task Listed(RealWindow real, Func<bool> so, string what) => real.Until(() => real.Named<ListBox>("WorkspaceNavigation").IsEnabled == !IsLooking(real) && so(), what + ". It says: " + Records(real));
    private static bool IsLooking(RealWindow real) => real.Named<StackPanel>("OpenRepairs").GetVisualDescendants().OfType<Button>().Any(button => (AutomationProperties.GetName(button) ?? "").StartsWith("Stop: ", StringComparison.Ordinal));

    private static Button? Find(RealWindow real, string name) => real.Named<StackPanel>("ReportContent").GetVisualDescendants().OfType<Button>()
        .FirstOrDefault(button => button.IsEffectivelyVisible && (AutomationProperties.GetName(button) == name || button.Content is string text && text == name));
    /// <summary>A button in the report that is open.</summary>
    internal static Button In(RealWindow real, string name) => Find(real, name) ?? throw new Exception("The report has no button " + name + ": " + Texts(real));
    private static bool Shown(RealWindow real, string name) => Find(real, name) is not null;
    private static string Heading(RealWindow real) => real.Named<TextBlock>("CategoryTitle").Text + ", " + real.Named<TextBlock>("CategoryDescription").Text;
    private static string Tone(RealWindow real, string area) => real.Named<ListBox>("SystemAreas").Items.OfType<ToolCategory>().Single(part => part.Id == area).Tone;
    private static PageReport Newest(RealWindow real) => (real.Window.FindControl<ListBox>("SessionHistory") ?? throw new Exception("There is no History.")).Items.OfType<SessionReport>().Last().Report ?? throw new Exception("The newest row has no report.");
}
