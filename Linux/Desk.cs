using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Symptoms;
using KillerBench.Engine.Linux;

namespace KillerBench;

/// <summary>Everything the window asks of the computer goes through here, so the checks and the demo can put a pretend
/// computer in its place. Nothing else in the window may touch LinuxSystem.</summary>
internal class Desk
{
    internal static Desk Current { get => field ??= App.DemoMode ? new DemoDesk() : new Desk(); set; }

    private readonly Lazy<ILinuxSystem> system = new(() => OperatingSystem.IsLinux() ? new LinuxSystem() : throw new PlatformNotSupportedException());

    internal virtual string SystemName => LinuxScan.SystemName(system.Value);

    /// <summary>Runs checks away from the window's own thread. Reading only.</summary>
    internal virtual Task<ScanResult> ScanAsync(IReadOnlyList<LinuxCheck> checks, IProgress<CheckResult> progress, CancellationToken token) =>
        Task.Run(() => LinuxScan.RunAsync(checks, system.Value, progress, token), token);

    /// <summary>Looks for the cause of one problem. Reading only. A look that is stopped ends with what it had read.</summary>
    internal virtual Task<SymptomResult> LookAsync(Symptom problem, IProgress<string> progress, CancellationToken token) =>
        Task.Run(() => LinuxSymptoms.RunAsync(problem.Id, system.Value, progress, token), CancellationToken.None);
}
