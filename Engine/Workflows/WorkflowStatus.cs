namespace KillerBench.Engine.Workflows;

/// <summary>How a check ended, as it is saved, compared and printed. A window says it in its own words, so none of these is for a person's eyes there.</summary>
public static class WorkflowStatus
{
    public const string Running = "Running";
    public const string NeedsAttention = "Needs attention";
    public const string NoIssues = "No issues detected in checked scopes";
    public const string RepairsVerified = "Repairs verified in checked scopes";
    public const string RestartRequired = "Restart required; run this workflow again after restarting to verify";
    public const string AdministratorNeeded = "Administrator access required; workflow incomplete";
    public const string UpdatesSearched = "Discovery completed";
    public const string CleanupPreviewed = "Preview completed";
    public const string NoRepairsSelected = "Inspection completed; no recipes selected";
    public const string Stopped = "Stopped; checks or verification may be incomplete";

    /// <summary>What these checks say instead of "no issues", because they only look or can't tell how healthy something is.</summary>
    public static IReadOnlyDictionary<WorkflowKind, string> Clean { get; } = new Dictionary<WorkflowKind, string>
    {
        [WorkflowKind.Privacy] = "Snapshot completed; effective privacy not evaluated",
        [WorkflowKind.BitLocker] = "BitLocker inspection completed; no protection changes",
        [WorkflowKind.Profiles] = "Profile review completed; no profiles removed",
        [WorkflowKind.ComputerName] = "Name review completed; no rename performed",
        [WorkflowKind.Foxit] = "Inventory completed; no changes performed",
        [WorkflowKind.AppPackages] = "Package state and deployment history reviewed; no packages changed",
        [WorkflowKind.InstalledApps] = "Application registrations and stability history reviewed; no applications changed",
        [WorkflowKind.BrowserExtensions] = "Browser extension identities reviewed; no browser or extension changed",
        [WorkflowKind.StartupApplications] = "Startup environment reviewed; no registrations changed",
        [WorkflowKind.BackgroundTransfers] = "Transfer inventory completed; no jobs changed",
        [WorkflowKind.ScheduledTasks] = "Task state and service history reviewed; no tasks changed",
        [WorkflowKind.Certificates] = "Certificate validity and local chain evidence reviewed; no certificates changed",
        [WorkflowKind.WindowsActivation] = "Windows licensing and sanitized activation history reviewed; no activation changes",
        [WorkflowKind.StorageSpaces] = "Storage Spaces pools and virtual disks reviewed; no storage changes",
        [WorkflowKind.StartupPerformance] = "Startup and shutdown history reviewed; no startup changes",
        [WorkflowKind.HardwareErrors] = "Hardware history and current provider evidence reviewed; no hardware changes",
        [WorkflowKind.Applications] = "Application stability history reviewed; current health not evaluated",
        [WorkflowKind.DeviceProblems] = "Device state and setup history reviewed; no device or driver changes"
    };
}

/// <summary>How a repair ended. One that ends with a space goes on with the command or the reason.</summary>
public static class RepairStatus
{
    public const string Prepared = "Prepared";
    public const string Running = "Running: ";
    public const string StoppedBeforeNextStep = "Stopped before next step; verification may be incomplete";
    public const string StepSkipped = "Repair step skipped before command dispatch: ";
    public const string StoppedBeforeCommand = "Repair stopped before the next command: ";
    public const string Skipped = "Repair skipped before command dispatch: ";
    public const string TimedOutWaiting = "Timed out waiting for command evidence; work may still be running. Remaining steps skipped; reassessment required.";
    public const string StoppedWhileRunning = "Stopped during command execution; machine changes may have occurred. Review the pending recovery record before retrying.";
    public const string Interrupted = "Execution interrupted by command provider; completion is unverified. Remaining steps skipped; reassessment required.";
    public const string Failed = "Execution failed: ";
    public const string MayHaveChanged = "Machine changes may have occurred; remaining steps skipped; reassessment required.";
    public const string TimedOut = "Timed out; Windows may still be completing work. Remaining steps skipped; reassessment required";
    public const string RestartRequired = "Restart required; verification deferred";
    public const string CommandCompleted = "Repair command completed; verification pending";
    public const string OutputTruncated = "Verification incomplete: command output was truncated. Review the journal and reassess before another repair.";

    public const string DhcpVerified = "Verification reported renewed adapters satisfy their retained address or lease-expiry conditions; connectivity remains untested";
    public const string DhcpUnverified = "Renewed adapter lease state remains unverified; review required";
    public const string PrinterOfflineVerified = "Verification reported changed queues no longer use offline mode; physical printing remains untested";
    public const string PrinterOfflineUnverified = "Changed queue settings remain unverified; review required";
    public const string SelectedQueuesVerified = "Verification reported selected resumed queues remain present and unpaused; physical printing remains untested";
    public const string SelectedQueuesUnverified = "Selected resumed queues remain unverified; review required";
    public const string QueuesVerified = "Verification reported local queues unpaused; physical printing remains untested";
    public const string QueuesUnverified = "Print queue verification incomplete; review required";
    public const string ComponentCleanupVerified = "Verification reported component-store cleanup no longer recommended; reclaimed space unmeasured";
    public const string ComponentCleanupUnverified = "Component-store cleanup remains unverified or recommended; review required";
    public const string DefenderVerified = "Verification reported Defender signatures no longer out of date; malware scan excluded";
    public const string DefenderUnverified = "Defender signature verification incomplete; review required";
    public const string TimeVerified = "Verification reported Windows Time synchronized; absolute accuracy remains unmeasured";
    public const string TimeUnverified = "Time synchronization remains unverified; review required";
    public const string WmiVerified = "Verification reported WMI repository consistent; provider operation remains untested";
    public const string WmiUnverified = "WMI repository remains unverified; review required";
    public const string RecoveryEnvironmentVerified = "Verification reported Windows Recovery Environment enabled; boot and repair operation remain untested";
    public const string RecoveryEnvironmentUnverified = "Windows Recovery Environment remains disabled or unverified; review required";
    public const string SpoolDirectoryVerified = "Verification reported the Windows default print spool directory present on its fixed drive; write access and physical printing remain untested";
    public const string SpoolDirectoryUnverified = "Print spool directory creation remains unverified; review required";
    public const string DeliveryOptimizationVerified = "Verification reported Delivery Optimization running; transfer and update completion remain untested";
    public const string DeliveryOptimizationUnverified = "Delivery Optimization state remains unverified; review required";
    public const string ServiceVerified = "Verification reported service running; feature operation remains untested";
    public const string ServiceUnverified = "Service identity or state remains unverified; review required";
    public const string NoCorruption = "Verification reported no corruption in the checked scope; not an overall health verdict";
    public const string VerificationCompleted = "Verification command completed; review its output for the result";

    private const string CommandFailedStart = "Command failed with exit ", CommandFailedEnd = "; remaining steps skipped";
    public static string CommandFailed(int exitCode) => CommandFailedStart + exitCode + CommandFailedEnd;

    /// <summary>The exit code in what CommandFailed wrote. Null for any other text.</summary>
    public static int? FailedExitCode(string status)
    {
        ArgumentNullException.ThrowIfNull(status);
        return status.StartsWith(CommandFailedStart, StringComparison.Ordinal) && status.EndsWith(CommandFailedEnd, StringComparison.Ordinal) &&
            int.TryParse(status[CommandFailedStart.Length..^CommandFailedEnd.Length], System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out int code) ? code : null;
    }
}
