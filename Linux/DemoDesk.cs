using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Recipes;
using KillerBench.Engine.Core.Symptoms;
using KillerBench.Engine.Linux;

namespace KillerBench;

/// <summary>A made-up computer for --demo and for the checks of the window. It reads nothing and changes nothing.</summary>
internal class DemoDesk : Desk
{
    /// <summary>How long one check pretends to take.</summary>
    internal TimeSpan Pace { get; init; } = TimeSpan.FromMilliseconds(60);

    internal override string SystemName => "Ubuntu 26.04 LTS";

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
    internal override string? NoHelper => null;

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
        if (request.Task != HelperTask.Repair || LinuxRepairs.Find(request.Repair ?? "") is not { } repair) return new(HelperEnd.Answered) { Reply = HelperReply.Refused("The demo has no records.") };
        progress.Report(new(HelperReplyKind.Progress) { Text = repair.Title });
        mended.Add(repair.Check);
        return new(HelperEnd.Answered) { Reply = new(HelperReplyKind.Repair) { Repair = new(repair.Id, RecipeRunOutcome.Repaired, "Verified: " + repair.Scope + ".", false) } };
    }

    internal override Task<(IReadOnlyList<RecordAnswer> Own, bool System)> OpenRepairsAsync() => Task.FromResult<(IReadOnlyList<RecordAnswer>, bool)>(([], false));

    private CheckResult AsRoot(LinuxCheck check) => check.Id == "boot.menu" ? new(check.Id, check.Area, check.Title, CheckStatus.Healthy, "Every kernel in the boot menu is there.") : Result(check);

    protected virtual CheckResult Result(LinuxCheck check)
    {
        CheckResult Is(CheckStatus status, string detail, string? next = null, params string[] repairs) =>
            new(check.Id, check.Area, check.Title, status, detail) { Next = next, Repairs = repairs };
        if (mended.Contains(check.Id)) return Is(CheckStatus.Healthy, "Nothing here needs a look anymore.");
        return check.Id switch
        {
            "packages.unfinished" => Is(CheckStatus.Healthy, "Every install was finished."),
            "packages.dependencies" => Is(CheckStatus.Healthy, "Every package has what it needs."),
            "packages.busy" => Is(CheckStatus.Healthy, "No package manager is working right now."),
            "packages.updates" => Is(CheckStatus.Information, "Updates are waiting: 14.", "Install them in your update program."),
            "packages.lists" => Is(CheckStatus.Problem, "The package lists were last refreshed 41 days ago.", "Refresh them with: sudo apt update", "packages.refresh-lists"),
            "packages.release" => Is(CheckStatus.Healthy, "Ubuntu 26.04 LTS gets updates until April 2031."),
            "packages.flatpak" => Is(CheckStatus.NotPresent, "Flatpak isn't installed."),
            "packages.snap" => Is(CheckStatus.Healthy, "Snap works, and no old versions take up room."),
            "services.failed" => Is(CheckStatus.Problem, "These didn't start or ended with an error: cups.service.", "To see why cups.service failed, run: systemctl status cups.service", "services.restart") with { Items = [new("cups.service", "cups.service") { Detail = "CUPS Scheduler" }] },
            "services.startup-time" => Is(CheckStatus.Healthy, "The system started in 19 seconds."),
            "storage.space" => Is(CheckStatus.Problem, "These are almost full: / (3 percent free).", "See what takes the room, for example with the program Disk Usage, and empty the trash.") with { Disks = [new("/", 485_000_000_000, 500_000_000_000) { IsFull = true }, new("/home", 319_000_000_000, 931_000_000_000)] },
            "storage.boot" => Is(CheckStatus.Healthy, "/boot has 1.1 GB free. A kernel takes 190 MB."),
            "storage.health" => Is(CheckStatus.Healthy, "Every drive says it is healthy."),
            "storage.raid" => Is(CheckStatus.NotPresent, "This computer uses neither RAID nor LVM."),
            "storage.snapshots" => Is(CheckStatus.NotPresent, "No snapshot program is installed."),
            "boot.menu" => Is(CheckStatus.Incomplete, "The boot menu can only be read by an administrator.", "Look with: sudo killerbench-cli check boot.menu"),
            "boot.last-shutdown" => Is(CheckStatus.Healthy, "The computer was shut down properly the last time."),
            "network.connection" => Is(CheckStatus.Healthy, "enp3s0 is connected, and the router is there."),
            "network.names" => Is(CheckStatus.Healthy, "Names on the internet are found."),
            "network.clock" => Is(CheckStatus.Healthy, "The clock is right and is kept right automatically."),
            "devices.graphics" => Is(CheckStatus.NotPresent, "NVIDIA's own driver isn't in use."),
            "devices.sound" => Is(CheckStatus.Healthy, "Sound goes to Built-in Audio."),
            "devices.power" => Is(CheckStatus.Healthy, "The battery holds 91 percent of what it held when it was new."),
            "system.crashes" => Is(CheckStatus.Information, "One program crashed in the last 7 days: gimp."),
            _ => Is(CheckStatus.Healthy, "Nothing here needs a look."),
        };
    }
}
