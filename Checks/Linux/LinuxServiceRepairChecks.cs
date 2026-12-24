using System.IO;
using KillerBench.Engine.Core.Recipes;
using KillerBench.Engine.Linux;

/// <summary>Restarting a failed service: what may be picked, that a person and root mean the same thing, and when it counts as repaired. The answers are handwritten in the form recorded on systemd 257 and 259.</summary>
internal static class LinuxServiceRepairChecks
{
    private const string Id = "services.restart", Failed = "systemctl list-units --failed --output=json --no-pager", OwnFailed = "systemctl --user list-units --failed --output=json --no-pager";
    internal const string Restart = "systemctl restart --no-block -- cups.service";
    private static readonly string Cups = State("cups.service");

    internal static async Task RunAsync(string scratch)
    {
        await using var desk = new RepairSample(scratch, Id, "service");
        await PickAsync(desk);
        await RepairAsync(desk);
        await RefusalsAsync(desk);
        Console.WriteLine("PASS: a failed Linux service is restarted once when it was picked, never the sign-in screen or the message bus, and counts as repaired only when it stays up; handwritten answers only.");
    }

    private static async Task PickAsync(RepairSample desk)
    {
        var preview = await desk.LookAsync(Person());
        LinuxSample.Require(preview is { Outcome: RecipeRunOutcome.RepairAvailable, Confirmation: null, Choices: [{ Value: "cups.service", Label: "cups.service", Detail: "CUPS Scheduler" }] }, "Only what may be restarted can be picked: " + string.Join(", ", (preview.Choices ?? []).Select(item => item.Value)) + " " + preview.Detail);
        // The check still shows everything, and says that one of it can be repaired.
        var scan = await LinuxSample.CheckAsync(Person(), "services.failed");
        LinuxSample.Require(scan.Items.Count == 5 && scan.Repairs is [Id], "The check shows all five and names the repair: " + scan.Items.Count + " " + string.Join(", ", scan.Repairs));
        // Only a mount failed. There is nothing to restart.
        var mount = new RecordedLinux().File("/etc/os-release", LinuxRepairChecks.Trixie).Answer(Failed, """[{"unit":"mnt-nas.mount","load":"loaded","active":"failed","sub":"failed","description":"/mnt/nas"}]""").Answer(OwnFailed, "[]");
        LinuxSample.Require((await LinuxSample.CheckAsync(mount, "services.failed")).Repairs.Count == 0, "A failed mount has no repair.");
        LinuxSample.Require(await desk.LookAsync(mount) is { Outcome: RecipeRunOutcome.Clear }, "And nothing to pick.");
        LinuxSample.Require(await desk.LookAsync(new RecordedLinux().File("/etc/os-release", LinuxRepairChecks.Trixie)) is { Outcome: RecipeRunOutcome.Unknown }, "A list that can't be read isn't an empty one.");
    }

    private static async Task RepairAsync(RepairSample desk)
    {
        // The person has a failed service of their own, which root doesn't see. Meanwhile another one of the system has failed.
        var root = Root(more: "bluetooth.service");
        root.Change(Restart, computer => { computer.Answer(Cups, Says("failed", "failed", job: "77")); computer.AfterWaiting(1, later => later.Answer(Cups, Says("activating", "start", job: "77"))).AfterWaiting(2, later => later.Answer(Cups, Says("active", "running"))); });
        var answer = await desk.RepairAsync(Person(), root, "cups.service");
        LinuxSample.Require(answer is { Repair.Outcome: RecipeRunOutcome.Repaired } && root.Asked.Count(command => command == Restart) == 1, "The picked service is restarted once: " + answer.Text + answer.Repair?.Detail);
        LinuxSample.Require(root.Waited == TimeSpan.FromSeconds(14), "It has to stay up for ten seconds: " + root.Waited);
        LinuxSample.Require(desk.Open.Count == 0, "Nothing stays open.");

        // A job that runs once and ends is fine when it ended without an error.
        root = Root();
        root.Change(Restart, computer => computer.Answer(Cups, Says("inactive", "dead", type: "oneshot")));
        LinuxSample.Require(await desk.RepairAsync(Person(), root, "cups.service") is { Repair.Outcome: RecipeRunOutcome.Repaired }, "A service that only runs once is repaired when it ended well.");

        foreach (var (why, change, part) in new (string, Action<RecordedLinux>, string)[]
        {
            ("fails again", computer => computer.Answer(Cups, Says("failed", "failed", result: "exit-code")), "failed again"),
            ("fails after four seconds", computer => { computer.Answer(Cups, Says("active", "running")); computer.AfterWaiting(2, later => later.Answer(Cups, Says("failed", "failed", result: "signal"))); }, "failed again"),
            ("starts itself again and again", computer => { computer.Answer(Cups, Says("active", "running")); computer.AfterWaiting(3, later => later.Answer(Cups, Says("active", "running", restarts: "1"))); }, "restarted itself"),
            ("waits for its next try", computer => computer.Answer(Cups, Says("activating", "auto-restart", result: "exit-code")), "failed again"),
            ("ends right away", computer => computer.Answer(Cups, Says("inactive", "dead")), "ended again"),
            ("never gets ready", computer => computer.Answer(Cups, Says("activating", "start", job: "77")), "still starting"),
            ("can't be asked", computer => computer.Answer(Cups, "", 1, "Connection timed out"), "Connection timed out")
        })
        {
            root = Root();
            root.Change(Restart, change);
            answer = await desk.RepairAsync(Person(), root, "cups.service");
            LinuxSample.Require(answer.Repair is { Outcome: RecipeRunOutcome.NeedsAttention, Uncertain: true } repair && repair.Detail.Contains(part, StringComparison.Ordinal), "A service that " + why + " isn't repaired: " + answer.Text + answer.Repair?.Detail);
            // Its record names the service, so that it can be looked at again and closed.
            LinuxSample.Require(desk.Open is [{ Target: "cups.service" }], "The record says which service it was.");
            var review = await desk.CloseAsync(root);
            LinuxSample.Require(review.Text is { Length: > 0 } text && !text.Contains("option", StringComparison.OrdinalIgnoreCase) && desk.Open.Count == 0, "It can be reviewed without entering anything again: " + review.Text);
        }
    }

    private static async Task RefusalsAsync(RepairSample desk)
    {
        // Whoever sends the request can write anything into it. Root looks at its own list.
        foreach (string wrong in new[] { "gdm.service", "dbus-broker.service", "ssh.service", "mnt-nas.mount", "own.service", "--now", "-x.service", "cups.service gdm.service", "../cups.service", "" })
        {
            var root = Root();
            root.Change(Restart, _ => { });
            // On the liar's computer, exactly this one has failed and may be restarted.
            var liar = new RecordedLinux().File("/etc/os-release", LinuxRepairChecks.Trixie).Answer(Failed, "[" + Unit(wrong, "x") + "]").Answer("systemctl show --property=Id,Names,CanStart,RefuseManualStart -- " + wrong, About(wrong));
            var answer = await desk.LieAsync(liar, root, wrong);
            LinuxSample.Require(answer.Kind == HelperReplyKind.Refused || answer.Repair is { Outcome: not RecipeRunOutcome.Repaired, Uncertain: false }, "'" + wrong + "' is refused: " + answer.Text + answer.Repair?.Outcome);
            LinuxSample.Require(!root.Asked.Any(command => command.Contains(" restart ", StringComparison.Ordinal)) && desk.Open.Count == 0, "And nothing is restarted for '" + wrong + "'.");
        }
    }

    internal static string State(string service) => "systemctl show --property=ActiveState,SubState,Result,NRestarts,Job,Type -- " + service;
    internal static RecordedLinux OneFailed(RecordedLinux computer, string service) => computer.File("/etc/os-release", LinuxRepairChecks.Trixie).Answer(OwnFailed, "[]")
        .Answer(Failed, "[" + Unit(service.Replace(@"\", @"\\", StringComparison.Ordinal), "About it") + "]").Answer("systemctl show --property=Id,Names,CanStart,RefuseManualStart -- " + service, About(service));

    internal static string Says(string active, string sub, string result = "success", string restarts = "0", string job = "", string type = "notify") => $"Type={type}\nResult={result}\nNRestarts={restarts}\nActiveState={active}\nSubState={sub}\nJob={job}\n";
    private static string Unit(string name, string about) => $$"""{"unit":"{{name}}","load":"loaded","active":"failed","sub":"failed","description":"{{about}}"}""";
    private static string About(string name, string? names = null, string can = "yes", string refuses = "no") => $"Id={name}\nNames={names ?? name}\nCanStart={can}\nRefuseManualStart={refuses}\n";

    /// <summary>A computer on which the printer service failed, three units that are never restarted, and one more if it is named.</summary>
    internal static RecordedLinux System(RecordedLinux computer, string? more)
    {
        string[] units = [Unit("cups.service", "CUPS Scheduler"), Unit("gdm.service", "GNOME Display Manager"), Unit("dbus-broker.service", "D-Bus"), Unit("mnt-nas.mount", "/mnt/nas"), .. more is null ? [] : new[] { Unit(more, "Another one") }];
        string[] about = [About("cups.service"), About("gdm.service", "gdm.service display-manager.service"), About("dbus-broker.service", "dbus-broker.service dbus.service"), .. more is null ? [] : new[] { About(more) }];
        return computer.File("/etc/os-release", LinuxRepairChecks.Trixie).Answer(Failed, "[" + string.Join(",", units) + "]")
            .Answer("systemctl show --property=Id,Names,CanStart,RefuseManualStart -- cups.service gdm.service dbus-broker.service" + (more is null ? "" : " " + more), string.Join("\n", about));
    }

    private static RecordedLinux Person() => System(new RecordedLinux(), null).Answer(OwnFailed, "[" + Unit("own.service", "My own") + "]");
    private static RecordedLinux Root(string? more = null) => System(new RecordedLinux { IsRoot = true, UserId = 0, Home = "/root" }, more);
}
