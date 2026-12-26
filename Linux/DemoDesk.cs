using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Recipes;
using KillerBench.Engine.Core.Symptoms;
using KillerBench.Engine.Core.Texts;
using KillerBench.Engine.Linux;
using static KillerBench.Engine.Core.Texts.Wording;

namespace KillerBench;

/// <summary>A made-up computer for --demo and for the checks of the window. It reads nothing but a log file that somebody opens, and changes nothing.</summary>
internal class DemoDesk : Desk
{
    /// <summary>How long one check pretends to take.</summary>
    internal TimeSpan Pace { get; init; } = TimeSpan.FromMilliseconds(60);

    internal override string SystemName => "Ubuntu 26.04 LTS";
    internal override SavedReports? Kept => null;
    internal override Task<(SavedLog Log, ScanResult Found)> OpenLogAsync(string path, CancellationToken token) => OpenLogAsync(path, null, token);

    internal override async Task<ScanResult> ScanAsync(IReadOnlyList<LinuxCheck> checks, IProgress<CheckResult> progress, CancellationToken token)
    {
        var started = DateTimeOffset.UtcNow;
        var results = new List<CheckResult>();
        foreach (var check in checks)
        {
            await Task.Delay(Pace, token).ConfigureAwait(false);
            var result = Result(check);
            results.Add(result);
            progress.Report(result);
        }
        return new(SystemName, started, DateTimeOffset.UtcNow - started, results);
    }

    internal override async Task<SymptomResult> LookAsync(Symptom problem, IProgress<string> progress, CancellationToken token)
    {
        var started = DateTimeOffset.UtcNow;
        var results = new List<CheckResult>();
        try
        {
            foreach (var check in LinuxSymptoms.Checks(problem.Id))
            {
                progress.Report(check.Title);
                await Task.Delay(Pace, token).ConfigureAwait(false);
                results.Add(Result(check));
            }
        }
        catch (OperationCanceledException) { }
        return new(new(problem.Id, problem.Title, token.IsCancellationRequested ? GoalOutcome.Canceled : GoalOutcome.NeedsHuman, "Demo.", []), new(SystemName, started, DateTimeOffset.UtcNow - started, results));
    }

    // ---- Repairs. They only pretend, and a check that was repaired is fine from then on. ----

    private readonly HashSet<string> mended = new(StringComparer.Ordinal);

    internal override IReadOnlyList<LinuxRepair> Repairs { get; } = [.. LinuxRepairs.All.Where(repair => (repair.Systems & TestedSystems.Ubuntu2604) != 0)];
    internal override bool AsksToLook(LinuxRepair repair) => (repair.RootLooks & TestedSystems.Ubuntu2604) != 0;
    internal override bool AsksToRepair(LinuxRepair repair) => !repair.Personal;
    internal override HelperAnswer? NoHelper => null;

    internal override async Task<RepairRun> LookAsync(LinuxRepair repair, IReadOnlyDictionary<string, string> options, CancellationToken token)
    {
        await Task.Delay(Pace, token).ConfigureAwait(false);
        var check = LinuxChecks.Find(repair.Check) is { } own ? Result(own) : null;
        RepairPreview found = check is null || !check.Repairs.Contains(repair.Id) ? new(RecipeRunOutcome.Clear, check?.Detail ?? "")
            : repair.Choice is not null && options.Count == 0 ? new(RecipeRunOutcome.RepairAvailable, check.Detail) { Choices = check.Items }
            : new(RecipeRunOutcome.RepairAvailable, check.Detail) { Confirmation = "demo" };
        return new(repair, options) { Answer = new(HelperEnd.Answered) { Reply = new(HelperReplyKind.Preview) { Preview = found } }, Preview = found };
    }

    internal override async Task<HelperAnswer> AskAsync(HelperRequest request, IProgress<HelperReply> progress, CancellationToken token)
    {
        await Task.Delay(Pace, token).ConfigureAwait(false);
        if (request.Task == HelperTask.Deeper)
            return new(HelperEnd.Answered) { Reply = new(HelperReplyKind.Scan) { Scan = new(SystemName, DateTimeOffset.UtcNow, Pace, [.. (request.Checks ?? []).Select(LinuxChecks.Find).OfType<LinuxCheck>().Select(AsRoot)]) } };
        if (request.Task != HelperTask.Repair || LinuxRepairs.Find(request.Repair ?? "") is not { } repair) return new(HelperEnd.Answered) { Reply = HelperReply.Refused($"This record isn't open anymore.") };
        progress.Report(new(HelperReplyKind.Progress) { Text = repair.Title });
        mended.Add(repair.Check);
        return new(HelperEnd.Answered) { Reply = new(HelperReplyKind.Repair) { Repair = new(repair.Id, RecipeRunOutcome.Repaired, (Phrase)$"Verified: {Phrase.From(repair.Scope)}.", false) } };
    }

    internal override Task<(IReadOnlyList<RecordAnswer> Own, bool System)> OpenRepairsAsync() => Task.FromResult<(IReadOnlyList<RecordAnswer>, bool)>(([], false));

    private CheckResult AsRoot(LinuxCheck check) => check.Id == "boot.menu" ? new(check.Id, check.Area, check.Title, CheckStatus.Healthy, (Phrase)$"The boot menu starts every kernel.") : Result(check);

    // Every sentence here is one that the engine says itself, so it is there in every language. The checks of the window look at that.
    protected virtual CheckResult Result(LinuxCheck check)
    {
        CheckResult Is(CheckStatus status, Phrase detail, Phrase? next = null, params string[] repairs) =>
            new(check.Id, check.Area, check.Title, status, detail) { Next = next, Repairs = repairs };
        return check.Id switch
        {
            "packages.updates" => Is(CheckStatus.Information, $"Updates are waiting: {14}.", $"Install them with your update program, or with: {Exact("sudo apt update && sudo apt full-upgrade")}"),
            "packages.lists" when !mended.Contains(check.Id) => Is(CheckStatus.Problem, $"The package lists are {Say.Time(TimeSpan.FromDays(41))} old, so this computer doesn't know about newer updates.", $"Refresh them and see every error with: {Exact("sudo apt update")}", "packages.refresh-lists"),
            "packages.flatpak" => Is(CheckStatus.NotPresent, $"Flatpak isn't installed."),
            "services.failed" when !mended.Contains(check.Id) => Is(CheckStatus.Problem, $"These didn't start or ended with an error: {Exact("cups.service")}.", $"To see why {Exact("cups.service")} failed, run: {Exact("systemctl status cups.service")}", "services.restart") with { Items = [new("cups.service", "cups.service") { Detail = "CUPS Scheduler" }] },
            "storage.space" => Is(CheckStatus.Problem, $"These are almost full: {Exact("/")}.", $"See what takes the room, for example with the program Disk Usage, and empty the trash.") with
            {
                Items = [new("/", "/") { Detail = (Phrase)$"{Say.Size(15_000_000_000)} of {Say.Size(500_000_000_000)} free" }],
                Disks = [new("/", 485_000_000_000, 500_000_000_000) { IsFull = true }, new("/home", 319_000_000_000, 931_000_000_000)]
            },
            "storage.raid" => Is(CheckStatus.NotPresent, $"This computer has no RAID and no LVM pool."),
            "storage.snapshots" => Is(CheckStatus.NotPresent, $"Neither Snapper nor Timeshift is installed."),
            "boot.menu" => Is(CheckStatus.Incomplete, $"This account may not read {Exact("/boot/grub/grub.cfg")}."),
            "devices.graphics" => Is(CheckStatus.NotPresent, $"NVIDIA's own driver isn't in use."),
            "system.crashes" => Is(CheckStatus.Information, $"Crashed in the last {7} days: {Exact("gimp")}."),
            _ => Is(CheckStatus.Healthy, Fine(check.Id))
        };
    }

    /// <summary>What a check says when there is nothing to do.</summary>
    private static Phrase Fine(string check) => check switch
    {
        "packages.unfinished" => $"Every package is completely installed.",
        "packages.dependencies" => $"Every package has what it needs.",
        "packages.busy" => $"No package manager is working right now.",
        "packages.lists" => $"The package lists were refreshed today.",
        "packages.damaged" => $"Every program file is as its package brought it.",
        "packages.restart" => $"No update waits for a restart.",
        "packages.release" => $"{Exact("Ubuntu 26.04 LTS")} gets updates until {Exact("2031-04-30")}.",
        "packages.snap" => $"No snap is left over, and no change failed.",
        "packages.browser-extensions" => $"No extension is installed in {Exact("Firefox")}.",
        "services.failed" => $"No service has failed.",
        "services.restarting" => $"No service is caught in restarts.",
        "services.timers" => $"Every job that runs on a timer ended well the last time.",
        "services.startup-time" => $"The system started in {Say.Time(TimeSpan.FromSeconds(19))}.",
        "services.autostart" => $"Every startup program is there.",
        "storage.boot" => $"{Exact("/boot")} has {Say.Size(1_100_000_000)} free. A kernel takes {Say.Size(190_000_000)}.",
        "storage.errors" => $"No file system has recorded an error.",
        "storage.health" => $"Every drive that reports its health is fine.",
        "storage.fstab" => $"Every disk in the mount list is there.",
        "storage.trim" => $"The SSD is told every week which space is free.",
        "boot.startup-files" => $"Every kernel has its startup file.",
        "boot.last-shutdown" => $"The computer was shut down properly the last time, on {Exact("2026-12-22 23:14")}.",
        "boot.secure" => $"Secure Boot is on.",
        "network.connection" => $"{Exact("enp3s0")} is connected, and the router is there.",
        "network.radio" => $"Nothing is switched off.",
        "network.names" => $"Names on the internet are found.",
        "network.host-name" => $"This computer finds itself by its own name.",
        "network.clock" => $"The clock is right and is kept right automatically.",
        "network.firewall" => $"The firewall {Exact("ufw")} is on.",
        "devices.drivers" => $"Every network adapter, drive controller, graphics card and sound card has its driver.",
        "devices.firmware-updates" => $"No firmware update is waiting, according to the list on this computer.",
        "devices.printing" => $"Every printer is ready.",
        "devices.sound" => $"Sound goes to {Exact("Built-in Audio")}.",
        "devices.power" => $"The battery holds {91.0:0} percent of what it held when it was new.",
        "system.memory" => $"{Say.Size(9_400_000_000)} of {Say.Size(16_600_000_000)} memory can be used, and no program was ended since the start.",
        "system.hardware-errors" => $"The kernel has reported no hardware error since the start.",
        "system.log-size" => $"The logs take {Say.Size(412_000_000)}.",
        "system.sign-in-files" => $"The files that the desktop needs to start belong to this account.",
        "system.blocked" => $"The security rules have blocked nothing since the start.",
        "system.encryption" => $"The system disk isn't encrypted.",
        "system.old-homes" => $"Every home folder belongs to an account.",
        _ => throw new ArgumentException("The demo doesn't know the check " + check + ".", nameof(check))
    };
}
