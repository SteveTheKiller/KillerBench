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

    /// <summary>The repairs of an area that have a page of their own. They stand after its checks.</summary>
    public static IReadOnlyList<string> Repairs(string area) => WindowsRepairs.In(area);

    /// <summary>What an area needs from other ones. A look at a new computer only names what is left to set up, and these are the checks that go through it.
    /// And the Windows drive can only be encrypted when the security chip is ready.</summary>
    public static IReadOnlyList<BenchTool> Needs(string area) =>
        [.. (area switch { "Onboarding" => new[] { "updates", "browser-extensions", "debloat", "privacy", "cleanup" }, "BitLocker" => ["security.tpm-initialize"], _ => [] }).Select(List.Find).OfType<BenchTool>()];

    /// <summary>The checks of an area, as the workflows that run them.</summary>
    public static IReadOnlyList<WorkflowDefinition> Workflows(BenchArea area)
    {
        ArgumentNullException.ThrowIfNull(area);
        return [.. area.Tools.Select(tool => WorkflowCatalog.Find(tool.Id)).OfType<WorkflowDefinition>()];
    }

    /// <summary>A number of days, for a page that lets a person choose one.</summary>
    public static string Days(long number) => Plural(number, $"{1} day", $"{number} days");

    /// <summary>The name of the tool that has this repair: the one with the fewest others, because the full scan has them all. Null when no tool has it.</summary>
    public static string? HomeOf(string recipe) => Homes.GetValueOrDefault(recipe);

    /// <summary>The name of the tool that goes on where a problem's own steps end, as its advice says. Null when the advice names none.</summary>
    public static string? ToolFor(Symptom problem, RecipeDesk desk)
    {
        ArgumentNullException.ThrowIfNull(problem);
        return problem.Id switch
        {
            "time.wrong-clock" => "time",
            "update.stuck" => "update",
            "devices.usb-not-detected" or "network.adapter-missing" => "device-problems",
            "store.apps-fail" or "shell.start-menu-broken" => "app-packages",
            "profile.corrupt-cannot-load" or "profile.temporary" => "profiles",
            "perf.high-memory" => "vitals",
            "perf.disk-100-percent" => "storage",
            "network.proxy-wrong" => "network",
            "license.not-activated" => "windows-activation",
            "tasks.not-running" => "tasks",
            "signin.no-user-manager" => "services",
            "display.black-screen-after-login" => "display",
            // What is left to do about these is outside KillerBench, or a repair of their own that stands beside the table.
            "printing.nothing-prints" or "printing.printer-offline" or "network.wifi-missing" or "network.wired-auth" or "network.shares-unreachable" or "network.wifi-drops" or "audio.no-sound" or
            "signin.credential-prompts-repeat" or "signin.group-policy-not-applying" or "signin.entra-join-broken" or "backup.vss-writer-failed" or "devices.problem-code" or
            "storage.usb-drive-not-mounting" or "store.package-corrupt" => null,
            _ => WindowsProblems.Steps(problem, desk) is [var step, ..] ? HomeOf(step.Id) : null
        };
    }

    /// <summary>The name of the area that a problem belongs to.</summary>
    public static string AreaOf(Symptom problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        return problem.Area switch
        {
            "Printing" or "Audio" or "Devices" => "Devices",
            "Network" or "Remote access" => "Network",
            "Applications" or "Installation" => "Apps",
            "Windows Update" => "Updates",
            "Security" => "Security",
            "Storage" => "Storage",
            "Performance" or "Hardware" or "Power" => "Diagnostics",
            _ => "Repair"
        };
    }

    /// <summary>The list of problems from the other side: which ones lead to a check or a repair, and which ones are alike. A problem has to do with
    /// its steps, with the checks that have them, and with the check that its advice names.</summary>
    public static ProblemIndex Problems(RecipeDesk desk)
    {
        ArgumentNullException.ThrowIfNull(desk);
        return new([.. desk.Problems.Symptoms.Select(problem => new ProblemLinks(problem, AreaOf(problem), [.. WindowsProblems.Steps(problem, desk).SelectMany(step => new[] { step.Id, HomeOf(step.Id) })
            .Append(ToolFor(problem, desk)).OfType<string>().Distinct(StringComparer.Ordinal)]))]);
    }

    private static Dictionary<string, string> Homes { get; } = WorkflowCatalog.All.Where(tool => tool.Kind != WorkflowKind.CommonProblems)
        .Select(tool => (tool.Key, Recipes: RecipeCatalog.ForWorkflow(tool.Kind))).SelectMany(tool => tool.Recipes.Select(recipe => (recipe.Id, tool.Key, tool.Recipes.Count)))
        .GroupBy(repair => repair.Id, StringComparer.Ordinal).ToDictionary(repair => repair.Key, repair => repair.MinBy(tool => tool.Count).Key, StringComparer.Ordinal);

    private static BenchArea Area(string id, params WorkflowKind[] tools) => new(id, [.. tools.Select(kind => WorkflowCatalog.All.Single(tool => tool.Kind == kind)).Select(tool => Tool(tool.Key, tool.Title)),
        .. Repairs(id).Select(repair => Tool(repair, WindowsPacks.All().SelectMany(pack => pack.Recipes).Single(recipe => recipe.Id == repair).Title))]);

    private static BenchTool Tool(string id, string title) => new(id, title)
    {
        About = ToolTexts.About.GetValueOrDefault(id, ""), Looks = ToolDetails.Looks.GetValueOrDefault(id, []), Changes = ToolDetails.Changes.GetValueOrDefault(id, [])
    };
}
