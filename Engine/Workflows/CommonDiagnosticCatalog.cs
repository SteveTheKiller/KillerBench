namespace KillerBench.Engine.Workflows;

/// <param name="Description">What is looked at, for a person who wants to choose. A sentence that a check's own page already has stands here in the same words.</param>
public sealed record DiagnosticArea(CommonDiagnosticScope Scope, string Title, string Description);

public static class CommonDiagnosticCatalog
{
    private static readonly HashSet<CommonDiagnosticScope> SummaryScopes =
    [
        CommonDiagnosticScope.ServicingTransitions,
        CommonDiagnosticScope.NetworkPathReadiness,
        CommonDiagnosticScope.StorageReadiness,
        CommonDiagnosticScope.PrintingReadiness,
        CommonDiagnosticScope.InstallationReadiness,
        CommonDiagnosticScope.ServiceReadiness,
        CommonDiagnosticScope.WindowsUpdateReadiness,
        CommonDiagnosticScope.BackupReadiness,
        CommonDiagnosticScope.SystemStabilityReadiness,
        CommonDiagnosticScope.SecurityReadiness,
        CommonDiagnosticScope.ApplicationDeploymentReadiness
    ];

    public static IReadOnlyList<DiagnosticArea> All { get; } = Array.AsReadOnly(new DiagnosticArea[]
    {
        new(CommonDiagnosticScope.DeviceProblems, "Device faults", "Looks for every device that Device Manager marks with a problem code."),
        new(CommonDiagnosticScope.Vitals, "Memory and disk health", "Looks at the free memory, and asks the drives how healthy they are."),
        new(CommonDiagnosticScope.PrinterDrivers, "Printer drivers", "Checks whether every printer's driver is still installed."),
        new(CommonDiagnosticScope.Security, "Security state", "Checks whether the security chip (TPM), Secure Boot and the memory protection of Windows are on."),
        new(CommonDiagnosticScope.TimeConfiguration, "Time configuration", "Shows where the clock gets its time from, and whether your organization decides that."),
        new(CommonDiagnosticScope.StorageHistory, "Storage history", "Reads recent warnings and errors about drives. They don't prove that a drive is bad now."),
        new(CommonDiagnosticScope.InstallerHistory, "Installer history", "Reads which programs were installed or removed lately, and whether that worked."),
        new(CommonDiagnosticScope.PrintingHistory, "Printing history", "Reads recent errors about printing, and the log of finished print jobs if Windows keeps one."),
        new(CommonDiagnosticScope.NetworkConfiguration, "Network configuration", "Shows the network adapters with their addresses, gateways and DNS servers."),
        new(CommonDiagnosticScope.ProxyConfiguration, "Proxy configuration", "Shows whether a proxy server is set, and which one."),
        new(CommonDiagnosticScope.ApplicationHistory, "Application history", "Reads which programs had errors lately. How they run now isn't tested."),
        new(CommonDiagnosticScope.ServiceHistory, "Service failure history", "Reads which services failed lately. That doesn't mean that they are down now."),
        new(CommonDiagnosticScope.TimeHistory, "Clock service history", "Reads what the service Windows Time recorded lately."),
        new(CommonDiagnosticScope.SystemVolumeCapacity, "System volume capacity", "Looks at the free space on the drive that Windows is on."),
        new(CommonDiagnosticScope.ShutdownHistory, "Unexpected shutdown history", "Reads when Windows went down unexpectedly. It can't say why."),
        new(CommonDiagnosticScope.BackupHistory, "Backup history", "Reads what Windows recorded lately about shadow copies, which backups need."),
        new(CommonDiagnosticScope.VssWriters, "VSS writer state", "Asks the programs that take part in backups whether they are ready. No backup is tested."),
        new(CommonDiagnosticScope.BackgroundTransfers, "Background transfers", "Lists the downloads that are waiting in the background."),
        new(CommonDiagnosticScope.PrinterPorts, "Printer port registrations", "Checks whether every printer's port is still there. Whether the printer can be reached isn't tested."),
        new(CommonDiagnosticScope.AppPackages, "Registered app packages", "Checks whether your Store apps are in order. None is started or removed."),
        new(CommonDiagnosticScope.ScheduledTasks, "Scheduled tasks", "Lists the scheduled tasks, and whether each one is on. Whether they work isn't tested."),
        new(CommonDiagnosticScope.PrintJobs, "Print job status", "Looks for documents that are stuck or need somebody at the printer. Their names aren't shown."),
        new(CommonDiagnosticScope.StorageReliability, "Storage reliability", "Reads the temperature, the wear and the read errors that the drives report."),
        new(CommonDiagnosticScope.WindowsLicensing, "Windows licensing", "Checks whether Windows is activated, without reading the product key."),
        new(CommonDiagnosticScope.EventChannels, "Event channel health", "Checks whether the most important event logs are on, and whether they are full."),
        new(CommonDiagnosticScope.ReliabilityHistory, "Reliability history", "Reads which programs crashed or stopped responding, and when Windows went down unexpectedly."),
        new(CommonDiagnosticScope.HardwareErrorHistory, "Hardware error history", "Reads which hardware errors Windows recorded lately."),
        new(CommonDiagnosticScope.DriverInstallHistory, "Driver installation history", "Reads which driver installs failed, and whether those devices are still there."),
        new(CommonDiagnosticScope.CrashEvidence, "Crash evidence", "Reads when Windows crashed, and looks for the files (dumps) that it wrote then."),
        new(CommonDiagnosticScope.FirewallProfiles, "Firewall profiles", "Checks whether the Windows firewall is on for company, private and public networks."),
        new(CommonDiagnosticScope.WindowsUpdateContext, "Windows Update context", "Shows where Windows gets its updates from, which rules are set for them, and which ones were installed lately."),
        new(CommonDiagnosticScope.SystemVolumeDirtyBit, "Windows volume dirty bit", "Checks whether Windows has marked its own drive as damaged. No repair is planned."),
        new(CommonDiagnosticScope.InstallerActivity, "Installer activity", "Checks whether something is being installed right now, without getting in its way."),
        new(CommonDiagnosticScope.SearchHealth, "Windows Search health", "Checks whether Windows Search runs and keeps its index up to date."),
        new(CommonDiagnosticScope.SystemRestore, "System Restore points", "Lists the restore points that Windows can go back to."),
        new(CommonDiagnosticScope.WindowsRecovery, "Windows Recovery Environment", "Checks whether the recovery environment is on. Windows needs it to repair itself when it doesn't start."),
        new(CommonDiagnosticScope.Certificates, "Certificate expiration", "Looks for personal certificates that have expired, soon will, or don't count yet."),
        new(CommonDiagnosticScope.RestartState, "Pending restart state", "Checks whether Windows is waiting for a restart. None is started."),
        new(CommonDiagnosticScope.ServicingTransitions, "Servicing transitions", "Looks for updates and parts of Windows that need a restart before they are finished."),
        new(CommonDiagnosticScope.NetworkPathReadiness, "Network path readiness", "Goes through everything that a connection needs, such as adapters, addresses, DNS, proxy, firewall and services, and sums it up."),
        new(CommonDiagnosticScope.StorageReadiness, "Storage readiness", "Goes through the drives, their free space, their health and recent errors, and sums it up."),
        new(CommonDiagnosticScope.PrintingReadiness, "Printing readiness", "Goes through the print service, the printers, their drivers and ports and the waiting documents, and sums it up."),
        new(CommonDiagnosticScope.InstallationReadiness, "Installation readiness", "Goes through what Windows needs to install programs and apps, and what failed lately, and sums it up."),
        new(CommonDiagnosticScope.ServiceReadiness, "Service readiness", "Goes through the services that should run, what they need and which ones failed lately, and sums it up."),
        new(CommonDiagnosticScope.WindowsUpdateReadiness, "Windows Update readiness", "Goes through what Windows Update needs, such as its services, free space and the network, and sums it up. It doesn't search for updates."),
        new(CommonDiagnosticScope.BackupReadiness, "Backup readiness", "Goes through Windows Backup, File History, shadow copies and restore points, and sums it up. No backup is started."),
        new(CommonDiagnosticScope.SystemStabilityReadiness, "System stability readiness", "Goes through memory, drives, devices, crashes and hardware errors, and sums up how stable this computer is."),
        new(CommonDiagnosticScope.SecurityReadiness, "Security readiness", "Goes through security hardware, antivirus programs, certificates and activation, and sums it up."),
        new(CommonDiagnosticScope.ApplicationDeploymentReadiness, "Application deployment readiness", "Goes through the installed programs and apps, and the ones that failed lately, and sums it up. None is started or changed."),
    });

    public static IReadOnlyList<DiagnosticArea> SummaryAreas { get; } =
        Array.AsReadOnly(All.Where(area => SummaryScopes.Contains(area.Scope)).ToArray());

    public static DiagnosticArea Get(CommonDiagnosticScope scope) => All.FirstOrDefault(area => area.Scope == scope)
        ?? throw new ArgumentOutOfRangeException(nameof(scope));
}
