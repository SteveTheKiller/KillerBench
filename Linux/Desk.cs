using KillerBench.Engine.Core.Checks;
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
}
