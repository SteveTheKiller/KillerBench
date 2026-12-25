using Microsoft.Win32;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using KillerBench.Engine.Core.Texts;
using static KillerBench.Engine.Core.Texts.Wording;

namespace KillerBench.Engine.Services;

public static partial class ServiceRecovery
{
    public sealed record Dependency(string Name, int? Startup);

    [GeneratedRegex(@"(?m)^[\t ]*STATE[\t ]*:[^\r\n]*", RegexOptions.CultureInvariant)]
    private static partial Regex StateLineRegex();

    [GeneratedRegex(@":[\t ]*([1-7])(?:[\t ]+([A-Za-z_]+))?[\t ]*$", RegexOptions.CultureInvariant)]
    private static partial Regex StateValueRegex();

    [GeneratedRegex(@"(?m)^[\t ]*SERVICE_NAME[\t ]*:[\t ]*([^\r\n]*)", RegexOptions.CultureInvariant)]
    private static partial Regex ServiceNameLineRegex();

    [GeneratedRegex(@"(?m)^[\t ]*WIN32_EXIT_CODE[\t ]*:[^\r\n]*", RegexOptions.CultureInvariant)]
    private static partial Regex ExitCodeLineRegex();

    [GeneratedRegex(@":\s*([0-9]+)(?:\s+\(0x([0-9a-fA-F]+)\))?\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex ExitCodeValueRegex();

    private static bool ValidDependencyName(string? name) => !string.IsNullOrWhiteSpace(name) &&
        name.Length <= 256 && name == name.Trim() && !name.Any(c => char.IsControl(c) || c is '\\' or '/');

    [SupportedOSPlatform("windows")]
    private static (bool Delayed, bool Complete) DelayedAutoStart(RegistryKey? key, int? startup)
    {
        if (startup != 2) return (false, true);
        object? configured = key?.GetValue("DelayedAutoStart", null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        return configured switch
        {
            null => (false, true),
            int value when value == 0 => (false, true),
            int value when value == 1 => (true, true),
            _ => (false, false)
        };
    }

    [SupportedOSPlatform("windows")]
    private static bool DelayedStartWindowElapsed(RegistryKey root)
    {
        using var control = root.OpenSubKey(@"SYSTEM\CurrentControlSet\Control");
        object? configured = control?.GetValue("AutoStartDelay", null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        long delayMilliseconds = configured switch
        {
            null => 120_000,
            int value when value >= 0 && value <= 86_400_000 => value,
            _ => -1
        };
        return delayMilliseconds >= 0 && Environment.TickCount64 >= delayMilliseconds + 30_000;
    }

    public static WorkflowCheck AssessDependencies(WorkflowCheck check, IReadOnlyList<Dependency> dependencies, bool complete)
    {
        ArgumentNullException.ThrowIfNull(check);
        ArgumentNullException.ThrowIfNull(dependencies);
        if (check.State != CheckState.Repairable) return check;
        if (!complete || dependencies.Count > 64 || dependencies.Any(d => d is null || !ValidDependencyName(d.Name) || d.Startup is not (0 or 1 or 2 or 3 or 4)))
            return check with { State = CheckState.Unknown, Repair = null, Detail = (Phrase)$"The service isn't running, and KillerBench can't see every other service it needs. So KillerBench doesn't start it." };
        string? target = check.Repair is { } repair ? ServiceName(repair) : null;
        if (target is null || dependencies.Any(d => string.Equals(d.Name, target, StringComparison.OrdinalIgnoreCase)) ||
            dependencies.Select(d => d.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != dependencies.Count)
            return check with { State = CheckState.Unknown, Repair = null, Detail = (Phrase)$"The service isn't running, and the list of other services it needs is damaged. So KillerBench doesn't start it." };
        var disabled = dependencies.Where(d => d.Startup == 4).Select(d => d.Name).ToArray();
        return disabled.Length == 0 ? check : check with
        {
            State = CheckState.Attention, Repair = null,
            Detail = (Phrase)$"The service can't start, because it needs a service that is disabled: {List(disabled)}. Somebody may have disabled it on purpose, so KillerBench doesn't change that."
        };
    }

    public static string? ServiceName(RepairKind kind) => kind switch
    {
        RepairKind.PrintSpooler => "Spooler",
        RepairKind.WindowsTime => "W32Time",
        RepairKind.WindowsInstaller => "msiserver",
        RepairKind.DhcpClient => "Dhcp",
        RepairKind.DnsClient => "Dnscache",
        RepairKind.Workstation => "LanmanWorkstation",
        RepairKind.UpdateService => "wuauserv",
        RepairKind.BackgroundTransfer => "BITS",
        RepairKind.CryptographicServices => "CryptSvc",
        RepairKind.ModulesInstaller => "TrustedInstaller",
        RepairKind.WindowsUpdateMedicService => "WaaSMedicSvc",
        RepairKind.UpdateOrchestrator => "UsoSvc",
        RepairKind.AudioEndpoints => "AudioEndpointBuilder",
        RepairKind.WindowsAudio => "Audiosrv",
        RepairKind.WindowsSearch => "WSearch",
        RepairKind.WindowsManagement => "winmgmt",
        RepairKind.WindowsEventLog => "EventLog",
        RepairKind.VolumeShadowCopy => "VSS",
        RepairKind.SoftwareShadowProvider => "swprv",
        RepairKind.WindowsBackupService => "SDRSVC",
        RepairKind.BlockLevelBackupEngineService => "wbengine",
        RepairKind.BaseFilteringEngine => "BFE",
        RepairKind.WindowsFirewall => "MpsSvc",
        RepairKind.WirelessAutoConfig => "WlanSvc",
        RepairKind.WiredAutoConfig => "dot3svc",
        RepairKind.NetworkLocationAwareness => "NlaSvc",
        RepairKind.NetworkListService => "netprofm",
        RepairKind.IpHelper => "iphlpsvc",
        RepairKind.BluetoothSupport => "bthserv",
        RepairKind.CameraFrameServer => "FrameServer",
        RepairKind.SmartCardService => "SCardSvr",
        RepairKind.BiometricService => "WbioSrvc",
        RepairKind.ServerService => "LanmanServer",
        RepairKind.TaskSchedulerService => "Schedule",
        RepairKind.DiagnosticPolicyService => "DPS",
        RepairKind.WindowsErrorReportingService => "WerSvc",
        RepairKind.WindowsEventCollectorService => "Wecsvc",
        RepairKind.RemoteAccessConnectionManagerService => "RasMan",
        RepairKind.RemoteDesktopServices => "TermService",
        RepairKind.WindowsRemoteManagement => "WinRM",
        RepairKind.SecurityCenterService => "wscsvc",
        RepairKind.NetworkConnectionsService => "Netman",
        RepairKind.WinHttpAutoProxyService => "WinHttpAutoProxySvc",
        RepairKind.WindowsConnectionManagerService => "Wcmsvc",
        RepairKind.NetworkSetupService => "NetSetupSvc",
        RepairKind.AppReadinessService => "AppReadiness",
        RepairKind.StateRepositoryService => "StateRepository",
        RepairKind.UserProfileService => "ProfSvc",
        RepairKind.CredentialManagerService => "VaultSvc",
        RepairKind.ShellHardwareDetectionService => "ShellHWDetection",
        RepairKind.DeviceInstallService => "DeviceInstall",
        RepairKind.AppxDeploymentService => "AppXSvc",
        RepairKind.ClientLicenseService => "ClipSVC",
        RepairKind.StoreInstallService => "InstallService",
        RepairKind.WindowsLicenseManagerService => "LicenseManager",
        RepairKind.PushToInstallService => "PushToInstall",
        RepairKind.WebAccountManagerService => "TokenBroker",
        RepairKind.MicrosoftAccountSignInService => "wlidsvc",
        RepairKind.StorageService => "StorSvc",
        RepairKind.OptimizeDrivesService => "defragsvc",
        RepairKind.WindowsImageAcquisitionService => "stisvc",
        RepairKind.FunctionDiscoveryProviderHostService => "fdPHost",
        RepairKind.FunctionDiscoveryResourcePublicationService => "FDResPub",
        RepairKind.HumanInterfaceDeviceService => "hidserv",
        RepairKind.PortableDeviceEnumeratorService => "WPDBusEnum",
        RepairKind.WindowsFontCacheService => "FontCache",
        RepairKind.DeviceAssociationService => "DeviceAssociationService",
        RepairKind.TextInputManagementService => "TextInputManagementService",
        RepairKind.DisplayEnhancementService => "DisplayEnhancementService",
        RepairKind.ComPlusEventSystem => "EventSystem",
        RepairKind.SystemEventNotificationService => "SENS",
        RepairKind.PowerService => "Power",
        RepairKind.PlugAndPlayService => "PlugPlay",
        RepairKind.UserManagerService => "UserManager",
        RepairKind.GroupPolicyClientService => "gpsvc",
        RepairKind.NetworkStoreInterfaceService => "nsi",
        RepairKind.RpcEndpointMapperService => "RpcEptMapper",
        RepairKind.RemoteProcedureCallService => "RpcSs",
        RepairKind.DcomServerProcessLauncherService => "DcomLaunch",
        RepairKind.BackgroundTasksInfrastructureService => "BrokerInfrastructure",
        RepairKind.CoreMessagingService => "CoreMessagingRegistrar",
        _ => null
    };

    public static int? State(ToolResult result)
    {
        if (result.ExitCode != 0 || result.Truncated || result.TimedOut || !string.IsNullOrWhiteSpace(result.Error)) return null;
        var lines = StateLineRegex().Matches(result.Output);
        if (lines.Count != 1) return null;
        var match = StateValueRegex().Match(lines[0].Value);
        if (!match.Success) return null;
        int state = int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        string? label = match.Groups[2].Success ? match.Groups[2].Value : null;
        string expected = state switch
        {
            1 => "STOPPED", 2 => "START_PENDING", 3 => "STOP_PENDING", 4 => "RUNNING",
            5 => "CONTINUE_PENDING", 6 => "PAUSE_PENDING", 7 => "PAUSED", _ => ""
        };
        return label is null || string.Equals(label, expected, StringComparison.Ordinal) ? state : null;
    }

    public static bool MatchesService(ToolResult result, string expectedService)
    {
        if (!ValidDependencyName(expectedService)) throw new ArgumentException("Invalid service name.", nameof(expectedService));
        if (result.ExitCode != 0 || result.TimedOut || result.Truncated || !string.IsNullOrWhiteSpace(result.Error)) return false;
        var names = ServiceNameLineRegex().Matches(result.Output);
        return names.Count == 1 && string.Equals(names[0].Groups[1].Value.Trim(), expectedService, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsDemandStartKind(RepairKind kind) =>
        kind is RepairKind.WindowsTime or RepairKind.WinHttpAutoProxyService or RepairKind.WindowsUpdateMedicService;

    /// <summary>A stopped demand-start service may be started only when its focused tool selected the repair and carried that selection into the step.</summary>
    public static bool DispatchAuthorizesDemandStart(RepairKind kind, RepairStep step)
    {
        ArgumentNullException.ThrowIfNull(step);
        return step.DemandStartAuthorized && !step.Verification && IsDemandStartKind(kind);
    }

    public static WorkflowCheck Interpret(RepairKind kind, ToolResult result, int? startup, bool demandStartAuthorized = false)
    {
        demandStartAuthorized &= IsDemandStartKind(kind);
        string? expected = ServiceName(kind);
        if (expected is null || !MatchesService(result, expected))
            return new(kind.ToString(), CheckState.Unknown, NotAnswered, Evidence: result);
        if (startup is not (2 or 3))
            return new(kind.ToString(), CheckState.Attention, (Phrase)$"The service is missing or disabled, or its settings can't be read. Somebody may have disabled it on purpose, so KillerBench doesn't change that.", Evidence: result);
        if (startup == 3 && State(result) == 1 && !demandStartAuthorized)
            return new(kind.ToString(), CheckState.Information,
                (Phrase)$"The service isn't running. That can be normal, because Windows only starts it when something needs it. So KillerBench doesn't start it by itself.", Evidence: result);
        if (State(result) == 1)
        {
            var fields = ExitCodeLineRegex().Matches(result.Output);
            if (fields.Count > 0)
            {
                var field = ExitCodeValueRegex().Match(fields[0].Value);
                if (fields.Count != 1 || !field.Success ||
                    !uint.TryParse(field.Groups[1].Value, out uint code) ||
                    (field.Groups[2].Success && (!uint.TryParse(field.Groups[2].Value, System.Globalization.NumberStyles.HexNumber,
                        System.Globalization.CultureInfo.InvariantCulture, out uint hex) || hex != code)))
                    return new(kind.ToString(), CheckState.Unknown, (Phrase)$"The service isn't running, and what Windows says about the reason can't be read. So KillerBench doesn't start it.", Evidence: result);
                if (code == 1077)
                    return new WorkflowCheck(kind.ToString(), CheckState.Repairable,
                        demandStartAuthorized ? NeededNow :
                        (Phrase)$"The service should run, but nothing has started it since Windows started (1077). KillerBench can start it without changing any settings.", kind, result)
                        { DemandStartAuthorized = demandStartAuthorized };
                Phrase? review = code switch
                {
                    2 or 3 => $"A file or folder of the service can't be found. Repair or reinstall the program it belongs to. Don't download single files for it from the Internet.",
                    5 => $"Windows denied the service access to something. Look at the account it runs with, and at what that account may do.",
                    193 => $"The program file of the service is damaged or made for another kind of Windows. Repair or reinstall the program it belongs to.",
                    1053 or 1070 => $"The service took too long to start. The computer may be very busy, or another service it needs isn't ready. The Windows event log says more.",
                    1064 or 1067 => $"The service crashed. The Windows event log says more. Think of what was installed or updated lately, and keep the crash files for whoever looks into it.",
                    1057 or 1069 => $"The service couldn't sign in with its account. The password may have changed, or the account is locked or may not run services.",
                    1058 => $"The service or a device it belongs to is disabled. Somebody may have done that on purpose.",
                    1059 => $"The service needs another service that in turn needs this one, so neither can start. Ask the maker of the program it belongs to.",
                    1068 => $"Another service that this one needs didn't start. Look at that one first.",
                    1072 => $"The service is about to be removed. Let the installer finish, or restart Windows, and look again.",
                    1075 => $"Another service that this one needs is missing or about to be removed.",
                    1079 => $"The service runs with another account than the services it shares a process with. Ask the maker of the program it belongs to.",
                    1066 => $"The service gave a reason of its own. Its number is in the technical details, and the program's own log may explain it.",
                    0 => null,
                    _ => $"The Windows event log and the program's own log may say why."
                };
                if (review is not null)
                    return new(kind.ToString(), CheckState.Attention,
                        (Phrase)$"The service isn't running, and the last thing it reported was error {Exact(code.ToString(System.Globalization.CultureInfo.InvariantCulture))}. {review} KillerBench doesn't start it before somebody has looked into this.", Evidence: result);
            }
        }
        return State(result) switch
        {
            4 => new(kind.ToString(), CheckState.Clear, (Phrase)$"The service is running. Whether everything that needs it works isn't checked here.", Evidence: result),
            1 => new WorkflowCheck(kind.ToString(), CheckState.Repairable,
                demandStartAuthorized ? NeededNow :
                (Phrase)$"The service should run, but it has stopped. KillerBench can start it without changing any settings.", kind, result)
                { DemandStartAuthorized = demandStartAuthorized },
            2 or 3 or 5 or 6 or 7 => new(kind.ToString(), CheckState.Attention, (Phrase)$"The service is paused, or it is starting or stopping right now. Wait a moment and look again.", Evidence: result),
            _ => new(kind.ToString(), CheckState.Unknown, (Phrase)$"What Windows says about this service can't be read, so nobody knows whether it runs.", Evidence: result)
        };
    }

    private static Phrase NotAnswered => $"Windows didn't answer about this service, so nobody knows whether it runs.";
    private static Phrase NeededNow => $"The service isn't running, and what you are looking into needs it. KillerBench can start it without changing any settings.";

    internal static Task<WorkflowCheck> CheckAsync(RepairKind kind, CancellationToken token) =>
        CheckAsync(kind, false, token: token);

    internal static async Task<WorkflowCheck> CheckAsync(RepairKind kind, bool demandStartAuthorized, CancellationToken token)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        string service = ServiceName(kind) ?? throw new ArgumentException("Unsupported service.");
        using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var key = root.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + service);
        var result = await BoundedTool.RunAsync(new("sc.exe", ["query", service], true), TimeSpan.FromSeconds(15), token: token).ConfigureAwait(false);
        if (!MatchesService(result, service))
            return new(kind.ToString(), CheckState.Unknown, NotAnswered, Evidence: result);
        var check = Interpret(kind, result, key?.GetValue("Start") as int?, demandStartAuthorized);
        if (check.State != CheckState.Repairable || key is null) return check;
        var graph = ServiceDependencyGraph.Read(service, dependency =>
        {
            if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
            using var dependencyKey = root.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + dependency);
            object? configured = dependencyKey?.GetValue("DependOnService");
            object? groups = dependencyKey?.GetValue("DependOnGroup");
            int? startup = dependencyKey?.GetValue("Start") as int?;
            var (delayed, delayedComplete) = DelayedAutoStart(dependencyKey, startup);
            return new(startup, configured as string[] ?? [],
                delayedComplete && dependencyKey is not null && configured is null or string[] && (groups is null || groups is string[] { Length: 0 }),
                delayed);
        }, token);
        if (graph.TargetDelayedAutoStart)
            graph = graph with { DelayedStartWindowElapsed = DelayedStartWindowElapsed(root) };
        return AssessGraph(check, graph);
    }

    public static WorkflowCheck AssessGraph(WorkflowCheck check, ServiceDependencyGraphResult graph)
    {
        ArgumentNullException.ThrowIfNull(check);
        ArgumentNullException.ThrowIfNull(graph);
        var snapshot = graph with { Dependencies = [.. graph.Dependencies], Issues = [.. graph.Issues] };
        check = check with { ServiceDependencies = snapshot };
        var assessed = check.State == CheckState.Repairable && graph.TargetStartup != 2 && !(graph.TargetStartup == 3 && check.DemandStartAuthorized)
            ? check with { State = CheckState.Unknown, Repair = null,
                Detail = (Phrase)$"The settings of the service changed while KillerBench looked at them, or can't be read. So KillerBench doesn't start it." }
            : check.State == CheckState.Repairable && graph.TargetDelayedAutoStart && !graph.DelayedStartWindowElapsed
            ? check with { State = CheckState.Attention, Repair = null,
                Detail = (Phrase)$"Windows starts this service a little later than the others, and its startup window isn't over yet. Look again in a few minutes." }
            : AssessDependencies(check, snapshot.Dependencies, snapshot.Complete);
        return graph.Issues.Count == 0 ? assessed : assessed with { Detail = (Phrase)$"{Phrase.From(assessed.Detail)}\n{Exact(string.Join("\n", graph.Issues))}" };
    }

    public static bool CanStart(RepairKind kind, WorkflowCheck check) => ServiceName(kind) is { } service &&
        check.State == CheckState.Repairable && check.Repair == kind && check.Evidence is { } evidence &&
        MatchesService(evidence, service) && State(evidence) == 1 &&
        check.ServiceDependencies is { Complete: true, Dependencies: not null, Issues.Count: 0 } graph &&
        (graph.TargetStartup == 2 || graph.TargetStartup == 3 && check.DemandStartAuthorized) &&
        (!graph.TargetDelayedAutoStart || graph.DelayedStartWindowElapsed) &&
        Interpret(kind, evidence, graph.TargetStartup, check.DemandStartAuthorized).State == CheckState.Repairable &&
        AssessDependencies(check, graph.Dependencies, graph.Complete).State == CheckState.Repairable;

    public static bool CanStart(RepairKind kind, WorkflowCheck check, ServiceStartRegistrationEvidence registration) =>
        CanStart(kind, check) && ServiceStartPrerequisite.Assess(kind, check, registration).State == CheckState.Repairable;

    public static ToolResult DeferredStart(WorkflowCheck check)
    {
        ArgumentNullException.ThrowIfNull(check);
        var evidence = check.Evidence ?? new ToolResult(-1, "", "", false);
        return evidence with { ExitCode = -1, Error = "Service start deferred: " + check.Detail +
            (string.IsNullOrEmpty(evidence.Error) ? "" : "\n" + evidence.Error) };
    }

    internal static async Task<ToolResult> ExecuteAsync(RepairStep step, IProgress<string>? progress, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            if (!step.Verification)
            {
                var kind = Enum.GetValues<RepairKind>().Where(k => ServiceName(k) is not null &&
                    step.Arguments.Length == 2 && step.Arguments[0] == "start" &&
                    string.Equals(ServiceName(k), step.Arguments[1], StringComparison.OrdinalIgnoreCase)).Cast<RepairKind?>().SingleOrDefault()
                    ?? throw new ArgumentException("Unsupported service start command.", nameof(step));
                progress?.Report("Rechecking service state, dependencies and executable registration before start...");
                var check = await CheckAsync(kind, DispatchAuthorizesDemandStart(kind, step), token: timeout.Token).ConfigureAwait(false);
                if (check is { State: CheckState.Clear, Evidence: { } seen })
                    throw new RepairStepSkippedException("The selected service is already running. No start command was run.", seen);
                if (!CanStart(kind, check))
                    throw new RepairDispatchDeferredException("Service start was deferred because fresh exact eligibility was not available. " + check.Detail);
                if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
                var registration = ServiceStartPrerequisite.Read(step.Arguments[1]);
                var registered = ServiceStartPrerequisite.Assess(kind, check, registration);
                if (!CanStart(kind, check, registration))
                    throw new RepairDispatchDeferredException("Service start was deferred because fresh executable registration eligibility was not available. " + registered.Detail);
            }
            if (step.Verification)
            {
                if (step.Arguments.Length != 2 || step.Arguments[0] != "query")
                    throw new ArgumentException("Unsupported service verification command.", nameof(step));
                return await ObserveRunningAsync(step.Arguments[1],
                    token => NativeTool.RunAsync(step.Tool, step.Arguments, progress: progress, token: token), token: timeout.Token).ConfigureAwait(false);
            }
            var result = await NativeTool.RunAsync(step.Tool, step.Arguments, progress: progress, token: timeout.Token).ConfigureAwait(false);
            // A concurrent start is harmless; still require the separate verification query.
            return !step.Verification && result.ExitCode == 1056 ? result with { ExitCode = 0 } : result;
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { return new(-1, "", "Service command timed out. State is unverified.", false) { TimedOut = true }; }
    }

    public static async Task<ToolResult> ObserveRunningAsync(string service, Func<CancellationToken, Task<ToolResult>> query, TimeSpan? observationTimeout = null, CancellationToken token = default)
    {
        if (!ValidDependencyName(service)) throw new ArgumentException("Invalid service name.", nameof(service));
        ArgumentNullException.ThrowIfNull(query);
        var limit = observationTimeout ?? TimeSpan.FromSeconds(20);
        if (limit <= TimeSpan.Zero || limit > TimeSpan.FromSeconds(20)) throw new ArgumentOutOfRangeException(nameof(observationTimeout));
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(limit);
        bool previouslyRunning = false;
        ToolResult? lastObservation = null;
        try
        {
            while (true)
            {
                deadline.Token.ThrowIfCancellationRequested();
                Task<ToolResult>? pending = query(deadline.Token);
                if (pending is null) return ObservationProviderFailure(lastObservation);
                ToolResult? result = await pending.WaitAsync(deadline.Token).ConfigureAwait(false);
                if (result is null) return ObservationProviderFailure(lastObservation);
                lastObservation = result;
                if (!MatchesService(result, service))
                    return result with { ExitCode = -1, Error = result.Error + "\nService verification did not identify the requested service." };
                int? state = State(result);
                if (state == 4 && previouslyRunning) return result;
                if (previouslyRunning || state is not (2 or 4))
                    return result with { ExitCode = -1, Error = result.Error + "\nService did not remain running across verification observations. Idle shutdown can be normal; feature operation remains unverified." };
                previouslyRunning = state == 4;
                await Task.Delay(500, deadline.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            var retained = lastObservation ?? new ToolResult(-1, "", "", false);
            return retained with { ExitCode = -1, TimedOut = true,
                Error = retained.Error + "\nService observation timed out. Last observation retained; current state is unverified." };
        }
        catch (Exception error) when (error is not OperationCanceledException and not OutOfMemoryException)
        {
            return ObservationProviderFailure(lastObservation);
        }
    }

    private static ToolResult ObservationProviderFailure(ToolResult? lastObservation)
    {
        var retained = lastObservation ?? new ToolResult(-1, "", "", false);
        return retained with { ExitCode = -1,
            Error = retained.Error + "\nService observation provider failed. Last observation retained; current state is unverified." };
    }
}
