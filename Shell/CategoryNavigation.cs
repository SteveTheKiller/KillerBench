using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using KillerBench.Controls;
using KillerBench.Engine;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Windows;

namespace KillerBench.Shell;

public partial class MainWindow
{
    // Id is the fixed English section name; Title and Description come from the active language.
    private sealed class ToolCategory(BenchArea area) : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;
        /// <summary>Everything that shows this area reads it again.</summary>
        internal void Refresh() => PropertyChanged?.Invoke(this, new(""));

        public string Id { get; } = area.Id;
        public WorkflowKind[] Tools { get; } = [.. WindowsBench.Workflows(area).Select(tool => tool.Kind)];
        /// <summary>The repairs that none of its checks has. Each has a page of its own.</summary>
        public BenchTool[] Repairs { get; } = [.. WindowsBench.Repairs(area.Id).Select(WindowsBench.List.Find).OfType<BenchTool>()];
        public string Title => LocalizedText.Get("Str_Category_" + Id);
        public string Description => LocalizedText.Get("Str_Category_" + Id + "_Description");
        public string StateKey { get; set; } = "Str_Workspace_NotChecked";
        public string EvidenceState => LocalizedText.Get(StateKey);
        public bool IsDemo => StateKey == "Str_Mode_DemoDiagnosis";
        public OverviewScore? Score { get; set; }
        // True while a Home part's own check runs; the map pulses the part until the result colors it.
        public bool IsRunning { get; set; }
        public bool Pulses => IsRunning && Anim.Enabled;
        public OverviewTone Tone => Score?.Tone ?? OverviewTone.NotChecked;
        public string Badge => Score is null ? string.Empty
            : Score.NeedsAttention > 0 ? Score.NeedsAttention.ToString(System.Globalization.CultureInfo.CurrentCulture)
            : Score.Tone == OverviewTone.Incomplete ? "?" : string.Empty;

        public string Icon => ((char)(Id switch
        {
            "Diagnostics" => 0xE9D9, // Diagnostic
            "Repair" => 0xE90F, // Repair
            "Updates" => 0xE895, // Sync
            "Devices" => 0xE772, // Devices
            "Network" => 0xE968, // Network
            "Apps" => 0xE71D, // AllApps
            "Maintenance" => 0xEA99, // Broom
            "Onboarding" => 0xE8FA, // AddFriend
            "Security" => 0xEA18, // Shield
            "BitLocker" => 0xE72E, // Lock
            "Privacy" => 0xED1A, // An eye with a line through it
            "Storage" => 0xEDA2, // HardDrive
            _ => 0xE90F
        })).ToString();

        public override string ToString() => Title;
    }

    private static readonly ToolCategory[] ToolCategories = [.. WindowsBench.List.Areas.Select(area => new ToolCategory(area))];

    // Report handoffs keep their original meaning even though tools now live in smaller sections.
    private static readonly WorkflowKind[] RepairWorkflows = [WorkflowKind.CoreWindowsServices, WorkflowKind.SystemFiles, WorkflowKind.WindowsUpdate, WorkflowKind.Printing, WorkflowKind.Audio, WorkflowKind.Search, WorkflowKind.Wmi, WorkflowKind.Installer, WorkflowKind.StorageService, WorkflowKind.OptimizeDrivesService, WorkflowKind.WindowsImageAcquisitionService, WorkflowKind.FunctionDiscoveryProviderHostService, WorkflowKind.FunctionDiscoveryResourcePublicationService, WorkflowKind.HumanInterfaceDeviceService, WorkflowKind.PortableDeviceEnumeratorService, WorkflowKind.WindowsFontCacheService, WorkflowKind.DeviceAssociationService, WorkflowKind.TextInputManagementService, WorkflowKind.DisplayEnhancementService, WorkflowKind.SystemNotifications, WorkflowKind.AppReadinessService, WorkflowKind.StateRepositoryService, WorkflowKind.AppxDeploymentService, WorkflowKind.ClientLicenseService, WorkflowKind.StoreInstallService, WorkflowKind.WindowsLicenseManagerService, WorkflowKind.PushToInstallService, WorkflowKind.UserProfileService, WorkflowKind.TimeService, WorkflowKind.EventLog, WorkflowKind.BackupServices, WorkflowKind.FileSharing, WorkflowKind.TaskSchedulerService, WorkflowKind.WindowsUpdateService, WorkflowKind.DeliveryOptimizationService, WorkflowKind.BitsService, WorkflowKind.CryptographicService, WorkflowKind.ModulesInstallerService, WorkflowKind.WindowsUpdateMedicService, WorkflowKind.UpdateOrchestratorService, WorkflowKind.DiagnosticPolicyService, WorkflowKind.WindowsErrorReportingService, WorkflowKind.WindowsEventCollectorService, WorkflowKind.RemoteAccessConnectionManagerService, WorkflowKind.RemoteDesktopServices, WorkflowKind.WindowsRemoteManagement, WorkflowKind.NetworkConnectionsService, WorkflowKind.WinHttpAutoProxyService, WorkflowKind.WindowsConnectionManagerService, WorkflowKind.NetworkSetupService, WorkflowKind.ShellHardwareDetectionService, WorkflowKind.DeviceInstallService, WorkflowKind.Wireless, WorkflowKind.WiredAuthentication, WorkflowKind.Bluetooth, WorkflowKind.Camera, WorkflowKind.SmartCard, WorkflowKind.Biometric];
    private static readonly WorkflowKind[] MaintenanceWorkflows = [WorkflowKind.Cleanup, WorkflowKind.ComponentCleanup, WorkflowKind.AvailableUpdates, WorkflowKind.Profiles, WorkflowKind.ComputerName, WorkflowKind.Foxit, WorkflowKind.ScheduledTasks, WorkflowKind.AppPackages, WorkflowKind.InstalledApps, WorkflowKind.BrowserExtensions, WorkflowKind.Mace, WorkflowKind.Orca, WorkflowKind.Depot, WorkflowKind.Debloat, WorkflowKind.StartupApplications, WorkflowKind.BackgroundTransfers];
    private static readonly WorkflowKind[] SecurityWorkflows = [WorkflowKind.Defender, WorkflowKind.SecurityCenterService, WorkflowKind.CredentialManagerService, WorkflowKind.WebAccountManagerService, WorkflowKind.MicrosoftAccountSignInService, WorkflowKind.FirewallServices, WorkflowKind.Certificates, WorkflowKind.Privacy, WorkflowKind.BitLocker];

    private static ToolCategory CategoryOf(WorkflowKind kind) => ToolCategories.Single(category => category.Tools.Contains(kind));
    internal static string AreaIcon(WorkflowKind kind) => CategoryOf(kind).Icon;
    internal static string AreaIcon(string area) => ToolCategories.Single(category => category.Id == area).Icon;

    private bool synchronizingNavigation;

    private void InitializeNavigation()
    {
        CategoryList.ItemsSource = ToolCategories;
        CategoryList.SelectedIndex = 0;
    }

    private void OnCategorySelected(object sender, SelectionChangedEventArgs e)
    {
        if (synchronizingNavigation || CategoryList.SelectedItem is not ToolCategory category) return;
        MainAutoRepair.IsChecked = false;
        // Browsing to an area lands on its own tab; it opens no check tab.
        browsingArea = true;
        try { MainWorkflow.SelectedItem = WorkflowCatalog.All.Single(w => w.Kind == category.Tools[0]); }
        finally { browsingArea = false; }
        SynchronizeNavigation();
        if (!workflowOutputActive && readCancellation is null) SetOutputOpen(false);
        OpenSelectedAreaFromSidebar();
    }

    private void OnCategoryWorkflowSelected(object sender, SelectionChangedEventArgs e)
    {
        if (synchronizingNavigation || refreshingLanguage || CategoryWorkflow.SelectedItem is not WorkflowDefinition workflow) return;
        MainAutoRepair.IsChecked = false;
        MainWorkflow.SelectedItem = workflow;
        if (!workflowOutputActive && readCancellation is null) SetOutputOpen(false);
    }

    private void SynchronizeNavigation()
    {
        if (CategoryWorkflow is null || CategoryList.ItemsSource is null || MainWorkflow.SelectedItem is not WorkflowDefinition workflow) return;
        synchronizingNavigation = true;
        try
        {
            var category = ToolCategories.Single(c => c.Tools.Contains(workflow.Kind));
            CategoryList.SelectedItem = category;
            ToolArt.Id = category.Id;
            ShowPageHeading();
            AdvancedTools.Visibility = category.Id == "Updates" ? Visibility.Visible : Visibility.Collapsed;
            KnowledgeTools.Visibility = category.Id is "Diagnostics" or "Devices" ? Visibility.Visible : Visibility.Collapsed;
            CodeLookupLabel.SetResourceReference(TextBlock.TextProperty,
                category.Id == "Devices" ? "Str_Knowledge_DeviceLabel" : "Str_Knowledge_CodeLabel");
            // Swap the rows only when the area changes; a fresh array on every option change rebuilds them and drops focus.
            if (CategoryWorkflow.ItemsSource is not WorkflowDefinition[] current || !current.Select(w => w.Kind).SequenceEqual(category.Tools))
            {
                CategoryWorkflow.ItemsSource = category.Tools.Select(kind => WorkflowCatalog.All.Single(w => w.Kind == kind)).ToArray();
                if (CheckTabs.SelectedItem is CheckTab { IsArea: true }) ShowTabMore();
            }
            CategoryWorkflow.SelectedItem = workflow;
        }
        finally { synchronizingNavigation = false; }
    }

    /// <summary>A check, a problem or a repair is the heading of its own page, with its area under it. On the area's own tab the area is the heading.</summary>
    private void ShowPageHeading()
    {
        if (CurrentArea is not { } area) return;
        string? page = CheckTabs.SelectedItem is CheckTab { IsArea: false } tab ? tab.Title : null;
        CategoryTitle.Text = page ?? area.Title;
        CategoryDescription.Text = page is null ? area.Description : area.Title;
    }

    private void OnLookupErrorCode(object sender, RoutedEventArgs e)
    {
        if (MainWorkflow.SelectedItem is WorkflowDefinition workflow && CategoryOf(workflow.Kind).Id == "Devices")
            OnDeviceCodeLookup(sender, e);
        else
            OnWindowsCodeLookup(sender, e);
    }
}
