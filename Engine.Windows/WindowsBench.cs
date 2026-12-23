using KillerBench.Engine.Core.Checks;

namespace KillerBench.Engine.Windows;

/// <summary>Everything KillerBench offers on Windows, sorted into the areas that its window shows. A tool has the name it has on the command line.</summary>
public static class WindowsBench
{
    public static BenchList List { get; } = new(
    [
        Area("Diagnostics", WorkflowKind.CommonProblems, WorkflowKind.Vitals, WorkflowKind.ReliabilityHistory, WorkflowKind.StartupPerformance, WorkflowKind.HardwareErrors, WorkflowKind.DriverInstallHistory, WorkflowKind.SystemRestore, WorkflowKind.WindowsRecovery, WorkflowKind.WindowsActivation, WorkflowKind.Services, WorkflowKind.Applications, WorkflowKind.Display, WorkflowKind.Input, WorkflowKind.DeviceProblems),
        Area("Repair", WorkflowKind.CoreWindowsServices, WorkflowKind.SystemFiles, WorkflowKind.Wmi, WorkflowKind.SystemNotifications, WorkflowKind.DiagnosticPolicyService, WorkflowKind.WindowsErrorReportingService, WorkflowKind.WindowsEventCollectorService, WorkflowKind.EventLog, WorkflowKind.TimeService, WorkflowKind.TaskSchedulerService, WorkflowKind.UserProfileService, WorkflowKind.BackupServices),
        Area("Updates", WorkflowKind.ServicingActivity, WorkflowKind.AvailableUpdates, WorkflowKind.WindowsUpdate, WorkflowKind.WindowsUpdateService, WorkflowKind.DeliveryOptimizationService, WorkflowKind.BitsService, WorkflowKind.BackgroundTransfers, WorkflowKind.CryptographicService, WorkflowKind.ModulesInstallerService, WorkflowKind.WindowsUpdateMedicService, WorkflowKind.UpdateOrchestratorService, WorkflowKind.ComponentCleanup),
        Area("Devices", WorkflowKind.Printing, WorkflowKind.Audio, WorkflowKind.Camera, WorkflowKind.Bluetooth, WorkflowKind.SmartCard, WorkflowKind.Biometric, WorkflowKind.HumanInterfaceDeviceService, WorkflowKind.PortableDeviceEnumeratorService, WorkflowKind.WindowsImageAcquisitionService, WorkflowKind.ShellHardwareDetectionService, WorkflowKind.DeviceInstallService, WorkflowKind.DeviceAssociationService, WorkflowKind.DisplayEnhancementService, WorkflowKind.TextInputManagementService, WorkflowKind.WindowsFontCacheService, WorkflowKind.FunctionDiscoveryProviderHostService, WorkflowKind.FunctionDiscoveryResourcePublicationService),
        Area("Network", WorkflowKind.Network, WorkflowKind.Wireless, WorkflowKind.WiredAuthentication, WorkflowKind.NetworkConnectionsService, WorkflowKind.WinHttpAutoProxyService, WorkflowKind.WindowsConnectionManagerService, WorkflowKind.NetworkSetupService, WorkflowKind.FileSharing, WorkflowKind.RemoteAccessConnectionManagerService, WorkflowKind.RemoteDesktopServices, WorkflowKind.WindowsRemoteManagement),
        Area("Apps", WorkflowKind.InstalledApps, WorkflowKind.AppPackages, WorkflowKind.BrowserExtensions, WorkflowKind.StartupApplications, WorkflowKind.Mace, WorkflowKind.Orca, WorkflowKind.Foxit, WorkflowKind.Installer, WorkflowKind.Search, WorkflowKind.AppReadinessService, WorkflowKind.StateRepositoryService, WorkflowKind.AppxDeploymentService, WorkflowKind.ClientLicenseService, WorkflowKind.StoreInstallService, WorkflowKind.WindowsLicenseManagerService, WorkflowKind.PushToInstallService),
        Area("Maintenance", WorkflowKind.Cleanup, WorkflowKind.Profiles, WorkflowKind.ScheduledTasks, WorkflowKind.Debloat),
        Area("Onboarding", WorkflowKind.Depot, WorkflowKind.ComputerName),
        Area("Security", WorkflowKind.Defender, WorkflowKind.SecurityCenterService, WorkflowKind.FirewallServices, WorkflowKind.Certificates, WorkflowKind.CredentialManagerService, WorkflowKind.WebAccountManagerService, WorkflowKind.MicrosoftAccountSignInService),
        Area("BitLocker", WorkflowKind.BitLocker),
        Area("Privacy", WorkflowKind.Privacy),
        Area("Storage", WorkflowKind.Storage, WorkflowKind.StorageSpaces, WorkflowKind.StorageService, WorkflowKind.OptimizeDrivesService)
    ]);

    /// <summary>The checks of an area, as the workflows that run them.</summary>
    public static IReadOnlyList<WorkflowDefinition> Workflows(BenchArea area)
    {
        ArgumentNullException.ThrowIfNull(area);
        return [.. area.Tools.Select(tool => WorkflowCatalog.Find(tool.Id)).OfType<WorkflowDefinition>()];
    }

    private static BenchArea Area(string id, params WorkflowKind[] tools) => new(id, [.. tools.Select(kind => WorkflowCatalog.All.Single(tool => tool.Kind == kind)).Select(tool => new BenchTool(tool.Key, tool.Title))]);
}
