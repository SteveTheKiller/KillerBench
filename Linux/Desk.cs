using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Symptoms;
using KillerBench.Engine.Linux;

namespace KillerBench;

/// <summary>Everything the window asks of the computer goes through here, so the checks and the demo can put a pretend computer in its
/// place. Nothing has a default here: a pretend one that forgot something would reach the real computer.</summary>
internal abstract class Desk
{
    internal static Desk Current { get => field ??= App.DemoMode ? new DemoDesk() : new RealDesk(); set; }

    internal abstract string SystemName { get; }

    /// <summary>Runs checks away from the window's own thread. Reading only.</summary>
    internal abstract Task<ScanResult> ScanAsync(IReadOnlyList<LinuxCheck> checks, IProgress<CheckResult> progress, CancellationToken token);

    /// <summary>Looks for the cause of one problem. Reading only. A look that is stopped ends with what it had read.</summary>
    internal abstract Task<SymptomResult> LookAsync(Symptom problem, IProgress<string> progress, CancellationToken token);

    /// <summary>The repairs that were tried on this system. Only these are offered.</summary>
    internal abstract IReadOnlyList<LinuxRepair> Repairs { get; }

    /// <summary>True when the password is asked for before anyone can see what this repair would do.</summary>
    internal abstract bool AsksToLook(LinuxRepair repair);

    /// <summary>True when the repair itself asks for the password.</summary>
    internal abstract bool AsksToRepair(LinuxRepair repair);

    /// <summary>Why nothing that needs the password can be done on this computer. Null when it can.</summary>
    internal abstract HelperAnswer? NoHelper { get; }

    /// <summary>Looks what a repair would do. It changes nothing.</summary>
    internal abstract Task<RepairRun> LookAsync(LinuxRepair repair, IReadOnlyDictionary<string, string> options, CancellationToken token);

    /// <summary>Asks for something that may need the password: a repair, or its record.</summary>
    internal abstract Task<HelperAnswer> AskAsync(HelperRequest request, IProgress<HelperReply> progress, CancellationToken token);

    /// <summary>The person's own repairs that nothing has confirmed, which need no password, and whether there may be some of the system.</summary>
    internal abstract Task<(IReadOnlyList<RecordAnswer> Own, bool System)> OpenRepairsAsync();

    /// <summary>Where finished runs stay after the window was closed. Null where nothing is kept.</summary>
    internal abstract SavedReports? Kept { get; }

    /// <summary>Reads a log file that somebody picked, and says what KillerBench knows as trouble in it. An IncompleteException says why it can't.</summary>
    internal abstract Task<(SavedLog Log, ScanResult Found)> OpenLogAsync(string path, CancellationToken token);

    protected static Task<(SavedLog Log, ScanResult Found)> OpenLogAsync(string path, ILinuxSystem? system, CancellationToken token) => Task.Run(async () =>
    {
        var log = await SavedLog.ReadAsync(path, system, token).ConfigureAwait(false);
        return (log, log.Look(DateTimeOffset.UtcNow));
    }, token);
}

/// <summary>The computer that the window runs on. The checks give it a recorded one, with a helper whose password box is played.</summary>
internal sealed class RealDesk(ILinuxSystem? computer = null, IHelper? helper = null, string? folder = null, string? reports = null) : Desk
{
    // A recorded computer has a home that isn't there, so it only keeps reports where it is told to.
    internal override SavedReports? Kept => field ??= reports is not null ? new(reports) : computer is null ? new(SavedReports.FolderOf(parts.Value.System)) : null;

    private readonly Lazy<Parts> parts = new(() =>
    {
        var system = computer ?? (OperatingSystem.IsLinux() ? new LinuxSystem() : throw new PlatformNotSupportedException());
        return new(system, new(system, helper ?? new HelperClient(system), folder ?? RepairHands.FolderOf(system)), [.. LinuxRepairs.All.Where(repair => LinuxRepairs.IsOffered(repair, system))]);
    });

    private sealed record Parts(ILinuxSystem System, RepairHands Hands, IReadOnlyList<LinuxRepair> Repairs);

    internal override string SystemName => LinuxScan.SystemName(parts.Value.System);
    internal override Task<(SavedLog Log, ScanResult Found)> OpenLogAsync(string path, CancellationToken token) => OpenLogAsync(path, parts.Value.System, token);

    internal override Task<ScanResult> ScanAsync(IReadOnlyList<LinuxCheck> checks, IProgress<CheckResult> progress, CancellationToken token) =>
        Task.Run(() => LinuxScan.RunAsync(checks, parts.Value.System, progress, token), token);

    internal override Task<SymptomResult> LookAsync(Symptom problem, IProgress<string> progress, CancellationToken token) =>
        Task.Run(() => LinuxSymptoms.RunAsync(problem.Id, parts.Value.System, progress, token), CancellationToken.None);

    internal override IReadOnlyList<LinuxRepair> Repairs => parts.Value.Repairs;
    internal override bool AsksToLook(LinuxRepair repair) => parts.Value.Hands.AsksToLook(repair);
    internal override bool AsksToRepair(LinuxRepair repair) => parts.Value.Hands.AsksToRepair(repair);
    internal override HelperAnswer? NoHelper => parts.Value.Hands.Missing();

    internal override Task<RepairRun> LookAsync(LinuxRepair repair, IReadOnlyDictionary<string, string> options, CancellationToken token) => Task.Run(async () =>
    {
        var hands = parts.Value.Hands;
        var answer = await hands.PreviewAsync(repair, new(options, StringComparer.Ordinal), token).ConfigureAwait(false);
        return new RepairRun(repair, options) { Answer = answer, Preview = answer.Reply?.Preview, Undo = answer.Reply?.Preview?.Confirmation is null ? null : hands.Undo(repair, options),
            Yourself = answer.Kind == HelperEnd.NotInstalled ? hands.Yourself(repair, options) : null };
    }, CancellationToken.None);

    internal override Task<HelperAnswer> AskAsync(HelperRequest request, IProgress<HelperReply> progress, CancellationToken token) =>
        Task.Run(() => parts.Value.Hands.AskAsync(request, progress, token), CancellationToken.None);

    internal override Task<(IReadOnlyList<RecordAnswer> Own, bool System)> OpenRepairsAsync() => Task.Run(() => (parts.Value.Hands.Own(), parts.Value.Hands.MayHaveSystemRecords()));
}
