using System.Text.Json;

namespace KillerBench.Engine.Workflows;

public enum RepairKind { ComponentStore, SystemFiles, UpdateDataStoreReset, PrintSpooler, PrintSpoolDirectory, WindowsTime, WindowsInstaller, InstallerRegistration, MsiProduct, StorageFileSystem, VolumeOptimization, SystemRestorePoint, ComputerRename, SearchIndexRebuild, OrcaCacheReset, PreviousWindowsInstallationRemoval, BitLockerProtectionResume, BitLockerRecoveryBackup, HighPerformancePowerPlan, PowerTimers, HibernationDisable, PrintQueues, WmiRepository, TimeSynchronization, TimeSourceConfiguration, DhcpClient, DhcpLease, PrinterOffline, DefaultPrinter, UpdateService, BackgroundTransfer, BitsJobRetry, CryptographicServices, ModulesInstaller, WindowsUpdateMedicService, UpdateOrchestrator, DeliveryOptimization, AudioEndpoints, WindowsAudio, WindowsSearch, DefenderSignatures, ComponentCleanup, WindowsManagement, WmiProvider, WindowsEventLog, EventChannelEnable, DnsClient, DnsCache, Workstation, VolumeShadowCopy, SoftwareShadowProvider, WindowsBackupService, BlockLevelBackupEngineService, BaseFilteringEngine, WindowsFirewall, FirewallProfiles, WirelessAutoConfig, WiredAutoConfig, NetworkLocationAwareness, NetworkListService, IpHelper, BluetoothSupport, CameraFrameServer, SmartCardService, BiometricService, ServerService, TaskSchedulerService, WindowsRecoveryEnvironment, DiagnosticPolicyService, WindowsErrorReportingService, WindowsEventCollectorService, RemoteAccessConnectionManagerService, RemoteDesktopServices, WindowsRemoteManagement, SecurityCenterService, NetworkConnectionsService, WinHttpAutoProxyService, WindowsConnectionManagerService, NetworkSetupService, AppReadinessService, StateRepositoryService, UserProfileService, CredentialManagerService, ShellHardwareDetectionService, DeviceInstallService, AppxDeploymentService, ClientLicenseService, StoreInstallService, WindowsLicenseManagerService, PushToInstallService, WebAccountManagerService, MicrosoftAccountSignInService, StorageService, OptimizeDrivesService, WindowsImageAcquisitionService, FunctionDiscoveryProviderHostService, FunctionDiscoveryResourcePublicationService, HumanInterfaceDeviceService, PortableDeviceEnumeratorService, WindowsFontCacheService, DeviceAssociationService, TextInputManagementService, DisplayEnhancementService, ComPlusEventSystem, SystemEventNotificationService, PowerService, PlugAndPlayService, UserManagerService, GroupPolicyClientService, NetworkStoreInterfaceService, RpcEndpointMapperService, RemoteProcedureCallService, DcomServerProcessLauncherService, BackgroundTasksInfrastructureService, CoreMessagingService, PrintJobCancellation }
public sealed record RepairStep(string Tool, string[] Arguments, bool Verification)
{
    /// <summary>Set only when the focused tool for this exact service selected the stopped demand-start repair. Never journaled.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool DemandStartAuthorized { get; init; }
}
public sealed record RepairPlan(RepairKind Kind, string Title, string Effects, IReadOnlyList<RepairStep> Steps);
public sealed record RepairStepResult(RepairStep Step, ToolResult Result)
{
    public bool CommandDispatched { get; init; } = true;
}
public sealed class RepairStepSkippedException(string message, ToolResult evidence) : InvalidOperationException(message)
{
    public ToolResult Evidence { get; } = evidence ?? throw new ArgumentNullException(nameof(evidence));
}
public sealed record RepairResult(string Machine, RepairKind Kind, DateTimeOffset StartedUtc, string Status,
    string JournalPath, IReadOnlyList<RepairStepResult> Steps)
{
    public bool RequiresRestart => Steps?.Any(s => s is { CommandDispatched: true, Result: { TimedOut: false, ExitCode: 3010 } }) == true;
    public int GetExitCode(bool canceled = false) => canceled || Status?.StartsWith("Stopped", StringComparison.Ordinal) == true ? 130 :
        RequiresRestart ? 4 : Repairs.IsVerified(this) ? 0 : 3;
    public IReadOnlyList<string>? SelectedPrinterQueues { get; init; }
    public DnsCacheRecoveryResult? DnsCacheRecovery { get; init; }
    public DnsCacheReconciliationResult? DnsCacheReconciliation { get; init; }
}
public interface IRepairHost
{
    void CheckPrerequisites();
    Task<ToolResult> RunAsync(RepairStep step, IProgress<string>? progress);
}
public interface IRepairHostFactory
{
    IRepairHost Create(RepairKind kind, IReadOnlyList<string>? selectedPrinterQueues, CancellationToken token);
}

public static class Repairs
{
    private static readonly SemaphoreSlim Gate = new(1, 1);

    /// <summary>What a repair is called, what it changes, and the commands it runs. One without commands is run by its own tool, for exactly what a person picked there.</summary>
    public static RepairPlan Plan(RepairKind kind)
    {
        var (title, steps) = Commands(kind);
        return new(kind, title, RepairEffects.Of(kind), steps);
    }

    /// <summary>The service that a repair starts, as Windows names it. Null when it does something else.</summary>
    public static string? ServiceName(RepairKind kind) => RepairEffects.ServiceName(kind);

    /// <summary>A repair's name and what it is good for in a line or two, for a page that only lists it. Null for one that only checks.</summary>
    public static (string Title, string About)? InShort(RepairKind kind) => RepairEffects.InShort(kind);

    private static (string Title, IReadOnlyList<RepairStep> Steps) Commands(RepairKind kind) => kind switch
    {
        RepairKind.ComponentStore => ("Repair component store",
            [new("dism.exe", ["/Online", "/Cleanup-Image", "/RestoreHealth", "/NoRestart", "/English"], false),
             new("dism.exe", ["/Online", "/Cleanup-Image", "/ScanHealth", "/NoRestart", "/English"], true)]),
        RepairKind.SystemFiles => ("Repair system files", [new("sfc.exe", ["/scannow"], false), new("sfc.exe", ["/verifyonly"], true)]),
        RepairKind.ComponentCleanup => ("Clean up superseded Windows components", [ComponentCleanup.Step(false), ComponentCleanup.Step(true)]),
        RepairKind.DeliveryOptimization => ("Continue Delivery Optimization", [DeliveryOptimizationRecovery.ContinueStep(), DeliveryOptimizationRecovery.VerifyStep()]),
        RepairKind.DnsCache => ("Recover a failed hostname lookup", [DnsCacheRecovery.FlushStep()]),
        RepairKind.FirewallProfiles => ("Enable selected Windows Firewall profiles", []),
        RepairKind.DefaultPrinter => ("Set one exact default printer", []),
        RepairKind.PrintJobCancellation => ("Cancel one exact stuck print job", []),
        RepairKind.InstallerRegistration => ("Repair Windows Installer registration", []),
        RepairKind.MsiProduct => ("Repair one exact MSI product", []),
        RepairKind.VolumeOptimization => ("Optimize one exact fixed volume", []),
        RepairKind.SystemRestorePoint => ("Create one System Restore point", []),
        RepairKind.ComputerRename => ("Rename one standalone computer", []),
        RepairKind.SearchIndexRebuild => ("Rebuild the Windows Search index", []),
        RepairKind.OrcaCacheReset => ("Retain and reset selected Outlook caches", []),
        RepairKind.PreviousWindowsInstallationRemoval => ("Remove previous Windows rollback", []),
        RepairKind.EventChannelEnable => ("Enable one diagnostic event channel", []),
        RepairKind.BitLockerProtectionResume => ("Resume BitLocker protection on one exact volume", []),
        RepairKind.BitLockerRecoveryBackup => ("Back up one exact BitLocker recovery protector", []),
        RepairKind.HighPerformancePowerPlan => ("Activate the High performance power plan", []),
        RepairKind.HibernationDisable => ("Disable Windows hibernation", []),
        RepairKind.PowerTimers => ("Change sleep and display timers", []),
        RepairKind.UpdateDataStoreReset => ("Recover the Windows Update data store", []),
        RepairKind.BitsJobRetry => ("Retry one exact BITS transfer", []),
        RepairKind.WindowsRecoveryEnvironment => ("Enable Windows Recovery Environment", [WindowsRecoveryDiagnostics.EnableStep(), WindowsRecoveryDiagnostics.Step()]),
        RepairKind.PrintSpoolDirectory => ("Create the missing Windows print spool directory", [PrintSpoolDirectoryRecovery.Step(false), PrintSpoolDirectoryRecovery.Step(true)]),
        _ when ServiceRecovery.ServiceName(kind) is { } service => ("Start " + service, [new("sc.exe", ["start", service], false), new("sc.exe", ["query", service], true)]),
        RepairKind.StorageFileSystem => ("Repair an exact NTFS volume", []),
        RepairKind.WmiProvider => ("Read-only WMI provider check", []),
        RepairKind.DefenderSignatures => ("Refresh Defender signatures", [DefenderRecovery.Step(false), DefenderRecovery.Step(true)]),
        RepairKind.PrintQueues => ("Resume selected paused local print queues", []),
        RepairKind.WmiRepository => ("Salvage WMI repository", [WmiRecovery.Step(false), WmiRecovery.Step(true)]),
        RepairKind.TimeSynchronization => ("Synchronize Windows Time", [TimeRecovery.ServiceStartStep(), TimeRecovery.Step(false), TimeRecovery.Step(true)]),
        RepairKind.TimeSourceConfiguration => ("Configure Windows Time source", []),
        RepairKind.DhcpLease => ("Renew missing or expired DHCP leases", [DhcpRecovery.Step(false), DhcpRecovery.Step(true)]),
        RepairKind.PrinterOffline => ("Clear local printer offline settings", [PrinterOfflineRecovery.Step(false), PrinterOfflineRecovery.Step(true)]),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public static string Preview(RepairKind kind)
    {
        var plan = Plan(kind);
        return $"{plan.Title}\nTARGET: THIS PC ({Environment.MachineName})\n\n{plan.Effects}\n\n" +
            string.Join("\n", plan.Steps.Select(s => s.Tool + " " + string.Join(" ", s.Arguments))) +
            "\n\nAdministrator required. Pending reboot blocks execution. Stop requests cancellation and skips remaining steps. Windows may continue work after interruption; changes are not rolled back. Output is saved locally. This targets only the PC named above.";
    }

    public static Task<RepairResult> RunAsync(RepairKind kind, string journalDirectory, IProgress<string>? progress = null,
        IRepairHost? host = null, RepairRecoveryStore? recoveryStore = null, IReadOnlyList<string>? selectedPrinterQueues = null,
        CancellationToken cancellationToken = default)
        => RunAsync(kind, journalDirectory, TimeSpan.FromMinutes(65), progress, host, recoveryStore, selectedPrinterQueues, cancellationToken: cancellationToken);

    /// <summary>Runs a repair selected by its focused tool. demandStartAuthorized carries that selection to a stopped demand-start service start.</summary>
    public static Task<RepairResult> RunAsync(RepairKind kind, string journalDirectory, bool demandStartAuthorized,
        IProgress<string>? progress = null, IRepairHost? host = null, CancellationToken cancellationToken = default)
        => RunAsync(kind, journalDirectory, TimeSpan.FromMinutes(65), progress, host, null, null, cancellationToken, demandStartAuthorized);

    public static Task<RepairResult> RunAsync(RepairKind kind, string journalDirectory, TimeSpan commandTimeout,
        IProgress<string>? progress = null, IRepairHost? host = null, RepairRecoveryStore? recoveryStore = null,
        IReadOnlyList<string>? selectedPrinterQueues = null, CancellationToken cancellationToken = default)
        => RunAsync(kind, journalDirectory, commandTimeout, progress, host, recoveryStore, selectedPrinterQueues, cancellationToken, false);

    private static async Task<RepairResult> RunAsync(RepairKind kind, string journalDirectory, TimeSpan commandTimeout,
        IProgress<string>? progress, IRepairHost? host, RepairRecoveryStore? recoveryStore,
        IReadOnlyList<string>? selectedPrinterQueues, CancellationToken cancellationToken, bool demandStartAuthorized)
    {
        var commandLimit = commandTimeout;
        if (commandLimit <= TimeSpan.Zero || commandLimit > TimeSpan.FromHours(2))
            throw new ArgumentOutOfRangeException(nameof(commandTimeout));
        progress = progress is null ? null : new DiagnosticProgress(progress);
        var selected = selectedPrinterQueues?.ToArray();
        if (selected is not null && kind is not (RepairKind.PrinterOffline or RepairKind.PrintQueues))
            throw new ArgumentException("Queue selection applies only to selected printer recovery.");
        var selectedPlan = selected is null ? null : kind == RepairKind.PrintQueues
            ? PrintRecovery.Plan(selected) : PrinterOfflineRecovery.Plan(selected);
        if (!await Gate.WaitAsync(0, cancellationToken).ConfigureAwait(false)) throw new InvalidOperationException("A repair is already running.");
        try
        {
            var plan = selectedPlan ?? Plan(kind);
            if (demandStartAuthorized && ServiceRecovery.IsDemandStartKind(kind))
                plan = plan with { Steps = [.. plan.Steps.Select(step => step.Verification ? step : step with { DemandStartAuthorized = true })] };
            if (plan.Steps.Count == 0) throw new InvalidOperationException("This recipe is diagnostic only and has no repair command.");
            using var executionLock = host is null ? AcquireExecutionLock() : null;
            recoveryStore ??= host is null ? RepairRecoveryStore.ForCurrentUser() : null;
            using var nativeStop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            host ??= PlatformProviders.Create<IRepairHostFactory>().Create(kind, selected, nativeStop.Token);
            host.CheckPrerequisites();
            if (selected is not null)
            {
                var diagnosis = await RunCommand(kind == RepairKind.PrintQueues
                    ? PrintRecovery.Step(true, selected) : PrinterOfflineRecovery.Step(true, selected)).ConfigureAwait(false);
                if (kind == RepairKind.PrintQueues)
                {
                    var snapshot = PrintRecovery.ReadIdentities(diagnosis);
                    if (snapshot is null || snapshot.Targets.Length != 0 || snapshot.Names.Length != selected.Length ||
                        snapshot.PausedNames.Length != selected.Length || !selected.All(snapshot.PausedNames.Contains))
                        throw new InvalidOperationException("Selected queues are no longer exact paused local queues. No change started.");
                }
                else
                {
                    var snapshot = PrinterOfflineRecovery.Read(diagnosis);
                    if (snapshot is null || snapshot.Targets.Length != 0 || snapshot.Queues.Count != selected.Length ||
                        !selected.All(snapshot.Queues.ContainsKey) || !snapshot.Queues.Values.Any(offline => offline))
                        throw new InvalidOperationException("Selected queues do not have confirmed offline settings requiring recovery. No change started.");
                }
                host.CheckPrerequisites();
            }
            cancellationToken.ThrowIfCancellationRequested();
            Directory.CreateDirectory(journalDirectory);
            string path = Path.Combine(journalDirectory, "repair-" + Guid.NewGuid().ToString("N") + ".json");
            var results = new List<RepairStepResult>();
            var started = DateTimeOffset.UtcNow;
            string status = "Prepared";
            bool recoveryPrepared = false;
            bool mutationDispatched = false;
            await Save();
            progress?.Report("Repair journal: " + path);
            foreach (var step in plan.Steps)
            {
                if (cancellationToken.IsCancellationRequested) { status = "Stopped before next step; verification may be incomplete"; break; }
                if (recoveryStore is not null && !step.Verification)
                {
                    if (!recoveryPrepared)
                    {
                        await recoveryStore.BeginAsync(path, cancellationToken).ConfigureAwait(false);
                        recoveryPrepared = true;
                    }
                }
                status = "Running: " + step.Tool + " " + string.Join(" ", step.Arguments);
                await Save();
                progress?.Report(status);
                ToolResult result;
                try { result = await RunCommand(step).ConfigureAwait(false); }
                catch (RepairStepSkippedException skipped)
                {
                    results.Add(new(step, skipped.Evidence) { CommandDispatched = false });
                    status = "Repair step skipped before command dispatch: " + skipped.Message;
                    if (recoveryStore is not null && recoveryPrepared && !mutationDispatched)
                    {
                        await recoveryStore.CompleteAsync(CancellationToken.None).ConfigureAwait(false);
                        recoveryPrepared = false;
                    }
                    await Save();
                    continue;
                }
                catch (RepairDispatchDeferredException error)
                {
                    status = mutationDispatched
                        ? "Repair stopped before the next command: " + error.Message
                        : "Repair skipped before command dispatch: " + error.Message;
                    if (recoveryStore is not null && recoveryPrepared && !mutationDispatched)
                    {
                        await recoveryStore.CompleteAsync(CancellationToken.None).ConfigureAwait(false);
                        recoveryPrepared = false;
                    }
                    await Save();
                    return Current();
                }
                catch (TimeoutException)
                {
                    status = "Timed out waiting for command evidence; work may still be running. Remaining steps skipped; reassessment required.";
                    await Save();
                    return Current();
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    status = "Stopped during command execution; machine changes may have occurred. Review the pending recovery record before retrying.";
                    await Save();
                    return Current();
                }
                catch (OperationCanceledException)
                {
                    status = "Execution interrupted by command provider; completion is unverified. Remaining steps skipped; reassessment required.";
                    await Save();
                    return Current();
                }
                catch (Exception e) when (e is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    status = "Execution failed: " + e.Message;
                    if (!step.Verification)
                        status += (status.EndsWith('.') ? "" : ".") + " Machine changes may have occurred; remaining steps skipped; reassessment required.";
                    await Save();
                    return Current();
                }
                results.Add(new(step, result));
                if (!step.Verification) mutationDispatched = true;
                if (result.TimedOut) { status = "Timed out; Windows may still be completing work. Remaining steps skipped; reassessment required"; break; }
                if (result.ExitCode == 3010) { status = "Restart required; verification deferred"; break; }
                if (result.ExitCode != 0) { status = $"Command failed with exit {result.ExitCode}; remaining steps skipped"; break; }
                status = step.Verification ? VerificationStatus(kind, result) : "Repair command completed; verification pending";
                if (step.Verification && kind == RepairKind.DhcpLease)
                    status = DhcpRecovery.Verify(results) ? "Verification reported renewed adapters satisfy their retained address or lease-expiry conditions; connectivity remains untested" : "Renewed adapter lease state remains unverified; review required";
                if (step.Verification && kind == RepairKind.PrinterOffline)
                    status = (selected is null ? PrinterOfflineRecovery.Verify(results) : PrinterOfflineRecovery.VerifySelected(selected, results)) ? "Verification reported changed queues no longer use offline mode; physical printing remains untested" : "Changed queue settings remain unverified; review required";
                if (step.Verification && kind == RepairKind.PrintQueues)
                    status = (selected is not null && PrintRecovery.VerifySelected(selected, results)) ? "Verification reported selected resumed queues remain present and unpaused; physical printing remains untested" : "Selected resumed queues remain unverified; review required";
                if (step.Verification && results.Any(r => r.Result.Truncated))
                    status = "Verification incomplete: command output was truncated. Review the journal and reassess before another repair.";
                await Save();
                if (step.Verification && recoveryStore is not null && recoveryPrepared && IsVerified(Current()))
                {
                    await recoveryStore.CompleteAsync(cancellationToken).ConfigureAwait(false);
                    recoveryPrepared = false;
                }
            }
            await Save();
            progress?.Report(status);
            return Current();

            RepairResult Current() => new(Environment.MachineName, kind, started, status, path, [.. results])
                { SelectedPrinterQueues = selected is null ? null : Array.AsReadOnly(selected) };
            async Task Save()
            {
                await JournalPersistence.WriteAsync(path, JsonSerializer.Serialize(Current(), Capture.JsonOptions), token: CancellationToken.None).ConfigureAwait(false);
            }
            async Task<ToolResult> RunCommand(RepairStep step)
            {
                var pending = host.RunAsync(step, progress) ?? throw new InvalidOperationException("Repair provider returned no command task; execution is unverified.");
                try
                {
                    return await pending.WaitAsync(commandLimit, cancellationToken).ConfigureAwait(false)
                        ?? throw new InvalidOperationException("Repair provider returned no command evidence; execution is unverified.");
                }
                catch (TimeoutException) { nativeStop.Cancel(); throw; }
            }
        }
        finally { Gate.Release(); }
    }

    private static FileStream AcquireExecutionLock()
    {
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KillerBench", "Repairs");
        Directory.CreateDirectory(folder);
        using var pinned = JournalPersistence.PinDirectory(folder);
        return new FileStream(Path.Combine(folder, "execution.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    public static bool IsVerified(RepairResult result)
    {
        if (result is null || !Enum.IsDefined(result.Kind) || result.Steps is null || result.Steps.Any(step =>
            step is null || step.Step is null || step.Result is null || step.Step.Arguments is null || step.Result.Truncated ||
            !string.IsNullOrWhiteSpace(step.Result.Error))) return false;
        if (result.Kind == RepairKind.DnsCache)
        {
            if (result.DnsCacheReconciliation is { Outcome: DnsCacheReconciliationOutcome.Resolved,
                    Pending.Before: { } before, Current.State: DnsLookupState.Resolved, ArchivePath: not null } review)
                return result.DnsCacheRecovery is null && result.Steps.Count == 0 && review.Current.Addresses is { Length: > 0 } &&
                    string.Equals(before.Host, review.Current.Host, StringComparison.OrdinalIgnoreCase);
            return result.DnsCacheReconciliation is null &&
                result.DnsCacheRecovery is { Outcome: DnsCacheRecoveryOutcome.Verified, FlushDispatched: true, Flush: { TimedOut: false, Truncated: false, ExitCode: 0 }, After.State: DnsLookupState.Resolved } recovery &&
                    string.IsNullOrWhiteSpace(recovery.Flush.Error) && recovery.After.Addresses is { Length: > 0 } &&
                    string.Equals(recovery.Host, recovery.After.Host, StringComparison.OrdinalIgnoreCase) &&
                    result.Steps.Count == 1 && result.Steps[0].Step.Tool == DnsCacheRecovery.FlushStep().Tool &&
                    result.Steps[0].Step.Arguments.SequenceEqual(DnsCacheRecovery.FlushStep().Arguments) &&
                    !result.Steps[0].Step.Verification && result.Steps[0].Result == recovery.Flush;
        }
        if (result.SelectedPrinterQueues is not null)
        {
            try
            {
                return result.Kind == RepairKind.PrinterOffline
                    ? PrinterOfflineRecovery.VerifySelected(result.SelectedPrinterQueues, result.Steps)
                    : result.Kind == RepairKind.PrintQueues && PrintRecovery.VerifySelected(result.SelectedPrinterQueues, result.Steps);
            }
            catch (ArgumentException) { return false; }
        }
        var expected = Plan(result.Kind).Steps;
        if (expected.Count == 0) return false;
        if (result.Steps.Count != expected.Count) return false;
        if (!result.Steps.Any(step => !step.Step.Verification && step.CommandDispatched) ||
            result.Steps.Any(step => step.Step.Verification && !step.CommandDispatched)) return false;
        for (int i = 0; i < expected.Count; i++)
        {
            var actual = result.Steps[i];
            if (actual.Result.TimedOut || actual.Result.ExitCode != 0 || !string.IsNullOrWhiteSpace(actual.Result.Error) || actual.Step.Tool != expected[i].Tool ||
                !actual.Step.Arguments.SequenceEqual(expected[i].Arguments) || actual.Step.Verification != expected[i].Verification)
                return false;
        }
        return result.Kind == RepairKind.PrintQueues ? PrintRecovery.Verify(result.Steps) : result.Kind == RepairKind.PrinterOffline ? PrinterOfflineRecovery.Verify(result.Steps) : result.Kind == RepairKind.DhcpLease ? DhcpRecovery.Verify(result.Steps) : VerificationStatus(result.Kind, result.Steps[^1].Result).StartsWith("Verification reported", StringComparison.Ordinal);
    }

    private static string VerificationStatus(RepairKind kind, ToolResult result)
    {
        if (kind == RepairKind.ComponentCleanup)
            return ComponentCleanup.Interpret(result).State == CheckState.Clear ? "Verification reported component-store cleanup no longer recommended; reclaimed space unmeasured" : "Component-store cleanup remains unverified or recommended; review required";
        if (kind == RepairKind.DefenderSignatures)
            return DefenderRecovery.Interpret(result).State == CheckState.Clear ? "Verification reported Defender signatures no longer out of date; malware scan excluded" : "Defender signature verification incomplete; review required";
        if (kind == RepairKind.TimeSynchronization)
            return TimeRecovery.Interpret(result).State == CheckState.Clear ? "Verification reported Windows Time synchronized; absolute accuracy remains unmeasured" : "Time synchronization remains unverified; review required";
        if (kind == RepairKind.WmiRepository)
            return WmiRecovery.Interpret(result).State == CheckState.Clear ? "Verification reported WMI repository consistent; provider operation remains untested" : "WMI repository remains unverified; review required";
        if (kind == RepairKind.PrintQueues)
            return PrintRecovery.Read(result) is { Count: > 0, Paused: 0 } ? "Verification reported local queues unpaused; physical printing remains untested" : "Print queue verification incomplete; review required";
        if (kind == RepairKind.WindowsRecoveryEnvironment)
            return WindowsRecoveryDiagnostics.Interpret(result).State == CheckState.Clear
                ? "Verification reported Windows Recovery Environment enabled; boot and repair operation remain untested"
                : "Windows Recovery Environment remains disabled or unverified; review required";
        if (kind == RepairKind.PrintSpoolDirectory)
            return PrintSpoolDirectoryRecovery.Verify(result)
                ? "Verification reported the Windows default print spool directory present on its fixed drive; write access and physical printing remain untested"
                : "Print spool directory creation remains unverified; review required";
        if (kind == RepairKind.DeliveryOptimization)
            return ServiceRecovery.MatchesService(result, DeliveryOptimizationRecovery.ServiceName) && ServiceRecovery.State(result) == 4
                ? "Verification reported Delivery Optimization running; transfer and update completion remain untested"
                : "Delivery Optimization state remains unverified; review required";
        if (ServiceRecovery.ServiceName(kind) is { } service)
            return ServiceRecovery.MatchesService(result, service) && ServiceRecovery.State(result) == 4
                ? "Verification reported service running; feature operation remains untested" : "Service identity or state remains unverified; review required";
        return Workflows.Interpret(kind, result).State == CheckState.Clear
            ? "Verification reported no corruption in the checked scope; not an overall health verdict"
            : "Verification command completed; review its output for the result";
    }
}
