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

    private static Button? Find(RealWindow real, string name) => real.Named<StackPanel>("ReportContent").GetVisualDescendants().OfType<Button>()
        .FirstOrDefault(button => button.IsEffectivelyVisible && (AutomationProperties.GetName(button) == name || button.Content is string text && text == name));
    private static Button In(RealWindow real, string name) => Find(real, name) ?? throw new Exception("The report has no button " + name + ": " + Texts(real));
    private static bool Shown(RealWindow real, string name) => Find(real, name) is not null;
    private static string Heading(RealWindow real) => real.Named<TextBlock>("CategoryTitle").Text + ", " + real.Named<TextBlock>("CategoryDescription").Text;
    private static string Tone(RealWindow real, string area) => real.Named<ListBox>("SystemAreas").Items.OfType<ToolCategory>().Single(part => part.Id == area).Tone;
    private static PageReport Newest(RealWindow real) => (real.Window.FindControl<ListBox>("SessionHistory") ?? throw new Exception("There is no History.")).Items.OfType<SessionReport>().Last().Report ?? throw new Exception("The newest row has no report.");
}
