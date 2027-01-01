using KillerBench.Engine.Core.Texts;
using static KillerBench.Engine.Core.Texts.Wording;

namespace KillerBench.Engine.Workflows;

/// <summary>
/// What a repair changes and what can go wrong with it, for the person who has to confirm it. The commands are in the plan's steps.
/// Every sentence is whole, so that it can be translated by itself.
/// </summary>
internal static class RepairEffects
{
    private const string NeverAlone = " It never runs by itself.";

    public static Phrase Of(RepairKind kind)
    {
        if (Service(kind) is { } service)
            return $"Starts the service {Phrase.From(service.Name)} and the services it needs. {Phrase.From(service.Then)} KillerBench changes no settings, and afterward it only checks that the service keeps running. {Phrase.From(service.Try)}";
        return Sentences(Pieces(kind));
    }

    /// <summary>What a translation needs for <see cref="Of"/>: the texts that it is put together from.</summary>
    public static IEnumerable<string> Pieces(RepairKind kind)
    {
        if (Service(kind) is { } service) return [service.Name, service.Then, service.Try];
        // The first sentence also stands alone, and the last one ends many of them. So each is translated once.
        string all = Other(kind);
        bool alone = all.EndsWith(NeverAlone, StringComparison.Ordinal);
        if (alone) all = all[..^NeverAlone.Length];
        string first = FirstSentence(all);
        return [first, .. first.Length < all.Length ? [all[(first.Length + 1)..]] : Array.Empty<string>(), .. kind == RepairKind.MsiProduct ? [NoWayBack] : Array.Empty<string>(), .. alone ? [NeverAlone[1..]] : Array.Empty<string>()];
    }

    /// <summary>A repair's name and what it is good for in a line or two, for a page that only lists it. Before anyone confirms it,
    /// <see cref="Of"/> says everything, also what can go wrong. Null for one that only checks.</summary>
    public static (string Title, string About)? InShort(RepairKind kind) => kind switch
    {
        RepairKind.WmiProvider => null,
        RepairKind.DnsCache => (Repairs.Plan(kind).Title, "Windows forgets the names it has remembered, and looks up the one you entered again."),
        _ => (Repairs.Plan(kind).Title, Service(kind)?.Then ?? FirstSentence(Other(kind)))
    };

    private static string FirstSentence(string text) => text.IndexOf(". ", StringComparison.Ordinal) is > 0 and var end ? text[..(end + 1)] : text;

    /// <summary>The name of the service that a repair starts, as Windows shows it. Null for a repair that isn't a plain service start.</summary>
    public static string? ServiceName(RepairKind kind) => Service(kind)?.Name;

    /// <summary>What starting a service sets off, and how a person can see whether it helped. Null for a repair that isn't a plain service start.</summary>
    private static (string Name, string Then, string Try)? Service(RepairKind kind) => kind switch
    {
        // Printing, sound and search
        RepairKind.PrintSpooler => ("Print Spooler", "Documents that are waiting can start printing.", "Print a page to see whether printing works."),
        RepairKind.AudioEndpoints => ("Windows Audio Endpoint Builder", "Windows can find speakers, headphones and microphones again.", "Play something to see whether the sound is back."),
        RepairKind.WindowsAudio => ("Windows Audio", "Programs can play sound again.", "Play something to see whether the sound is back."),
        RepairKind.WindowsSearch => ("Windows Search", "Windows goes on building its search index, which can keep the disk busy for a while.", "Search for a file to see whether it works."),

        // Updates and installing
        RepairKind.UpdateService => ("Windows Update", "Updates that are already planned can go on. KillerBench doesn't choose or install any.", "Look for updates in Settings to see whether it works."),
        RepairKind.BackgroundTransfer => ("Background Intelligent Transfer Service (BITS)", "Downloads that Windows does in the background can go on.", "Try the update or download again."),
        RepairKind.CryptographicServices => ("Cryptographic Services", "Windows can check signatures and certificates again.", "Try the update or installation again."),
        RepairKind.ModulesInstaller => ("Windows Modules Installer", "Windows can install and remove its updates and features again.", "Try the update again."),
        RepairKind.WindowsUpdateMedicService => ("Windows Update Medic Service", "Windows may repair parts of Windows Update by itself, and that can start updates.", "Look for updates in Settings to see whether it works."),
        RepairKind.UpdateOrchestrator => ("Update Orchestrator", "Windows may download or install updates that were already approved.", "Look for updates in Settings to see whether it works."),
        RepairKind.WindowsInstaller => ("Windows Installer", "Programs can be installed and removed again.", "Try the installation again."),

        // Network
        RepairKind.DhcpClient => ("DHCP Client", "The computer can ask the router for its network address again.", "Open a web page to see whether the connection works."),
        RepairKind.DnsClient => ("DNS Client", "Windows can look up and remember the names of websites and computers again.", "Open a web page to see whether the connection works."),
        RepairKind.Workstation => ("Workstation", "Programs may connect to shared folders again. Passwords, mapped drives and the security settings for shared folders stay as they are.", "Open a shared folder to see whether it works."),
        RepairKind.NetworkLocationAwareness => ("Network Location Awareness", Location, "Open a web page to see whether the connection works."),
        RepairKind.NetworkListService => ("Network List Service", Location, "Open a web page to see whether the connection works."),
        RepairKind.IpHelper => ("IP Helper", "IPv6 tunnels and forwarded ports that are already set up can become active again.", "Try the connection again to see whether it works."),
        RepairKind.WirelessAutoConfig => ("WLAN AutoConfig", "The computer may connect to a Wi-Fi network it knows, which can change the network it is on. Saved networks and their passwords stay.", "Look at the list of Wi-Fi networks to see whether it works."),
        RepairKind.WiredAutoConfig => ("Wired AutoConfig", "The computer may sign in to the wired network again, which can change what it can reach. Certificates and passwords stay.", "Try the connection again to see whether it works."),
        RepairKind.NetworkConnectionsService => ("Network Connections", "Windows can show and set up network connections again.", "Open Network Connections to see whether it works."),
        RepairKind.WinHttpAutoProxyService => ("WinHTTP Web Proxy Auto-Discovery", "Programs can look for the network's proxy server by themselves again.", "Try the program again to see whether it connects."),
        RepairKind.WindowsConnectionManagerService => ("Windows Connection Manager", "Windows chooses between cable, Wi-Fi and mobile data by itself again, which can change the network it is on.", "Open a web page to see whether the connection works."),
        RepairKind.NetworkSetupService => ("Network Setup Service", "Windows can finish setting up a network adapter if that was still waiting.", "Look at the network connections to see whether it helped."),
        RepairKind.NetworkStoreInterfaceService => ("Network Store Interface", "Programs hear from Windows again when the network changes.", "Open a web page to see whether the connection works."),
        RepairKind.RemoteAccessConnectionManagerService => ("Remote Access Connection Manager", "VPN and dial-up connections can be made again. KillerBench doesn't start one.", "Connect the VPN again to see whether it works."),
        RepairKind.FunctionDiscoveryProviderHostService => ("Function Discovery Provider Host", "Programs can find devices and computers on the network again.", "Open Network in File Explorer to see whether it works."),
        RepairKind.FunctionDiscoveryResourcePublicationService => ("Function Discovery Resource Publication", "Other computers may see this one on the network, if network discovery is on and the firewall allows it.", "Look for this computer from another one to see whether it works."),
        RepairKind.ServerService => ("Server", "Folders and printers that this computer shares can be reached by others right away, with the permissions they already have.", "Open a shared folder from another computer to see whether it works."),

        // Security, sign-in and remote access
        RepairKind.BaseFilteringEngine => ("Base Filtering Engine", Firewall, "Look at the firewall in Windows Security to see whether it is on."),
        RepairKind.WindowsFirewall => ("Windows Defender Firewall", Firewall, "Look at the firewall in Windows Security to see whether it is on."),
        RepairKind.SecurityCenterService => ("Security Center", "Windows can show the state of antivirus and firewall again, and warn you about them. No scan is started.", "Open Windows Security to see whether it works."),
        RepairKind.SmartCardService => ("Smart Card", "Programs can find a card in the reader again. Certificates and PINs stay as they are.", "Put in the card to see whether it is read."),
        RepairKind.BiometricService => ("Windows Biometric Service", "Windows Hello can ask for your fingerprint or face again. What you set up for it stays.", "Lock the computer and sign in to see whether it works."),
        RepairKind.CredentialManagerService => ("Credential Manager", "Programs can use saved passwords again. KillerBench doesn't read or change any of them.", "Open the program that kept asking to see whether it helped."),
        RepairKind.WebAccountManagerService => ("Web Account Manager", "Programs can use the accounts you are signed in with again. KillerBench doesn't read or change any of them.", "Open the program that kept asking to see whether it helped."),
        RepairKind.MicrosoftAccountSignInService => ("Microsoft Account Sign-in Assistant", "Windows and programs can sign in with a Microsoft account again. KillerBench doesn't read or change any account.", "Sign in again to see whether it works."),
        RepairKind.UserManagerService => ("User Manager", "Windows can sign people in and start their apps again. Accounts stay as they are.", "Sign out and in again to see whether it works."),
        RepairKind.UserProfileService => ("User Profile Service", "Windows can load the personal files and settings of an account at sign-in again. No profile is changed or deleted.", "Sign out and in again to see whether it works."),
        RepairKind.GroupPolicyClientService => ("Group Policy Client", "Rules that your organization or this computer has set can be applied again.", "Run gpupdate to see whether it works."),
        RepairKind.RemoteDesktopServices => ("Remote Desktop Services", "Other computers may be able to connect to this one right away, if Remote Desktop is turned on and the firewall allows it.", "Connect from another computer to see whether it works."),
        RepairKind.WindowsRemoteManagement => ("Windows Remote Management", "Other computers may be able to manage this one right away, if that is set up and the firewall allows it.", "Connect from another computer to see whether it works."),

        // Backup and drives
        RepairKind.VolumeShadowCopy => ("Volume Shadow Copy", Snapshots, "Start the backup again to see whether it works."),
        RepairKind.SoftwareShadowProvider => ("Microsoft Software Shadow Copy Provider", Snapshots, "Start the backup again to see whether it works."),
        RepairKind.WindowsBackupService => ("Windows Backup", Backups, "Look at the next backup to see whether it works."),
        RepairKind.BlockLevelBackupEngineService => ("Block Level Backup Engine Service", Backups, "Look at the next backup to see whether it works."),
        RepairKind.StorageService => ("Storage Service", "Work on drives that Windows has already planned can go on. No drive or file is changed by KillerBench.", "Open the storage settings to see whether it works."),
        RepairKind.OptimizeDrivesService => ("Optimize Drives", "Drives can be optimized again at the times that Windows has planned. KillerBench doesn't optimize one now.", "Open Optimize Drives to see whether it works."),

        // Devices
        RepairKind.BluetoothSupport => ("Bluetooth Support Service", "Devices that are already paired may connect again. All pairings stay.", "Connect a device to see whether it works."),
        RepairKind.CameraFrameServer => ("Windows Camera Frame Server", "A program that is waiting for the camera, and is allowed to use it, can turn it on. Your privacy settings for the camera stay.", "Open the Camera app to see whether it works."),
        RepairKind.WindowsImageAcquisitionService => ("Windows Image Acquisition", "Programs can find scanners again, and a scan that was waiting can start.", "Scan a page to see whether it works."),
        RepairKind.HumanInterfaceDeviceService => ("Human Interface Device Service", "Volume buttons and other special keys can work again.", "Press a volume key to see whether it works."),
        RepairKind.PortableDeviceEnumeratorService => ("Portable Device Enumerator Service", "Phones, cameras and players that are plugged in can be found again. No files are copied.", "Look in File Explorer to see whether the device is there."),
        RepairKind.DeviceAssociationService => ("Device Association Service", "Pairing that was waiting can go on. Devices that are already paired stay.", "Pair the device again to see whether it works."),
        RepairKind.DeviceInstallService => ("Device Install Service", "Windows can finish installing a device that was still waiting. KillerBench doesn't choose a driver.", "Plug in the device again to see whether it works."),
        RepairKind.PlugAndPlayService => ("Plug and Play", "Windows can notice and set up devices again.", "Plug in the device again to see whether it works."),
        RepairKind.ShellHardwareDetectionService => ("Shell Hardware Detection", "Windows can react again when you plug in a drive or put in a disc.", "Plug in a drive to see whether it works."),
        RepairKind.TextInputManagementService => ("Text Input Management Service", "The touch keyboard, handwriting and the emoji window can open again. Nothing you type is recorded.", "Open the touch keyboard to see whether it works."),
        RepairKind.DisplayEnhancementService => ("Display Enhancement Service", "Windows can adjust the brightness and colors of the screen again.", "Change the brightness to see whether it works."),
        RepairKind.WindowsFontCacheService => ("Windows Font Cache Service", "Programs can use the stored fonts again. No font is added or removed.", "Open the program again to see whether the text looks right."),
        RepairKind.PowerService => ("Power", "Windows can use its power settings again. Power plans and timers stay as they are.", "Open the power settings to see whether it works."),

        // Apps and the Store
        RepairKind.AppReadinessService => ("App Readiness", "Windows can finish setting up apps, for example for a new account.", "Open the app again to see whether it works."),
        RepairKind.StateRepositoryService => ("State Repository Service", "The Start menu and Store apps can use their list of installed apps again. No app is changed or removed.", "Open the Start menu to see whether it works."),
        RepairKind.AppxDeploymentService => ("AppX Deployment Service", "Installs and updates of Store apps that were waiting can go on.", "Open the app again to see whether it works."),
        RepairKind.ClientLicenseService => ("Client License Service", "Store apps can check their licenses again. No license is changed.", "Open the app again to see whether it works."),
        RepairKind.StoreInstallService => ("Microsoft Store Install Service", "Downloads and installs from the Store that were waiting can go on.", "Look at the downloads in the Store to see whether it works."),
        RepairKind.WindowsLicenseManagerService => ("Windows License Manager Service", "Apps can check their licenses again. No license is changed.", "Open the app again to see whether it works."),
        RepairKind.PushToInstallService => ("Windows PushToInstall Service", "An app that somebody already sent to this computer from the Store on another device can be installed now.", "Look at the downloads in the Store to see whether it works."),
        RepairKind.BackgroundTasksInfrastructureService => ("Background Tasks Infrastructure Service", "Apps can do their work in the background again.", "Open the app again to see whether it works."),
        RepairKind.CoreMessagingService => ("CoreMessaging", "Parts of Windows can pass messages to each other again.", "Open the app again to see whether it works."),

        // Windows itself
        RepairKind.WindowsTime => ("Windows Time", "Windows can set the clock again from the time server that is already chosen.", "Look at the clock to see whether it is right."),
        RepairKind.TaskSchedulerService => ("Task Scheduler", "Scheduled tasks can start right away, also those that were missed while the service was off. No task is changed.", "Look at the task's last run to see whether it works."),
        RepairKind.WindowsManagement => ("Windows Management Instrumentation (WMI)", "Programs can ask Windows about this computer again.", "Try the program again to see whether it works."),
        RepairKind.WindowsEventLog => ("Windows Event Log", "Windows writes down what happens on this computer again.", "Open Event Viewer to see whether it works."),
        RepairKind.WindowsEventCollectorService => ("Windows Event Collector", "This computer can collect events from other computers again, as it is already set up to.", "Look at the forwarded events to see whether it works."),
        RepairKind.DiagnosticPolicyService => ("Diagnostic Policy Service", "The troubleshooters in Windows can work again. KillerBench doesn't start one.", "Start a troubleshooter to see whether it works."),
        RepairKind.WindowsErrorReportingService => ("Windows Error Reporting Service", "Crash reports that are waiting can be sent to Microsoft, if your settings allow it. No report is deleted.", "Look at the reports after the next crash."),
        RepairKind.ComPlusEventSystem => ("COM+ Event System", "Programs can hear from Windows again, for example when somebody signs in or the network changes.", "Open the program again to see whether it works."),
        RepairKind.SystemEventNotificationService => ("System Event Notification Service", "Programs can hear from Windows again, for example when somebody signs in or the network changes. The service COM+ Event System has to run first.", "Open the program again to see whether it works."),
        RepairKind.RpcEndpointMapperService => ("RPC Endpoint Mapper", Core, CoreTry),
        RepairKind.RemoteProcedureCallService => ("Remote Procedure Call (RPC)", Core, CoreTry),
        RepairKind.DcomServerProcessLauncherService => ("DCOM Server Process Launcher", Core, CoreTry),
        _ => null
    };

    private const string Location = "Windows works out again which network it is on. It may then use another firewall profile, such as Public instead of Private.";
    private const string Firewall = "The firewall rules that are already set take effect again, which can interrupt network or remote access.";
    private const string Snapshots = "It normally runs only while a backup needs it. Your shadow copies and backup plans stay as they are.";
    private const string Backups = "A backup that was planned or cut off may go on, and then it reads your drives and can write to the place it is set to. Your backup plans stay as they are.";
    private const string Core = "Many parts of Windows need it to talk to each other, and what was waiting for it can go on.";
    private const string CoreTry = "Try the program that reported the error again.";

    private static string Other(RepairKind kind) => kind switch
    {
        // Windows' own files
        RepairKind.ComponentStore => "Windows checks the store of files it repairs itself from, and replaces damaged ones. It may download them from Windows Update or from the place your organization has set. The computer doesn't restart by itself, and this can't be undone.",
        RepairKind.SystemFiles => "Windows checks its protected system files, replaces the damaged ones where it can, and checks them once more. You may have to restart afterward. This can't be undone.",
        RepairKind.ComponentCleanup => "Removes old versions of Windows files that updates have replaced, right away instead of after the usual waiting time. The option that makes installed updates permanent isn't used. The computer doesn't restart by itself, and this can't be undone.",
        RepairKind.WindowsRecoveryEnvironment => "Turns on the recovery tools that Windows starts when it can't start itself. It uses the copy that is already on this computer and downloads nothing. The computer doesn't restart. Afterward they are on, but KillerBench can't tell whether they would really start.",
        RepairKind.WmiRepository => "Rebuilds the damaged database that programs use to ask Windows about this computer, and keeps every part of it that can still be read. Such programs may stop for a moment, and some may have to be installed again. This can't be undone.",
        RepairKind.WmiProvider => "This only checks. Nothing is repaired.",
        RepairKind.DefenderSignatures => "Downloads the newest virus definitions for Microsoft Defender, from the place that is already set. It only does this while Defender protects this computer. No scan is started, and your settings and exclusions stay as they are. This can't be undone.",
        RepairKind.DeliveryOptimization => "Lets the service Delivery Optimization go on, if it is paused. It helps Windows download updates and Store apps. Its settings and the files it has already downloaded stay as they are. Afterward KillerBench only checks that the service runs, not whether a download finishes.",

        // Network and time
        RepairKind.DnsCache => "Looks up the name you entered once more. If it still isn't found, Windows forgets all the names it has remembered and looks this one up again. Your network settings stay as they are.",
        RepairKind.DhcpLease => "Asks the router for a new network address, for each connected adapter that has none or whose address has expired. The address and other network settings can change, and connections can break off. An address that you set by hand stays as it is.",
        RepairKind.FirewallProfiles => "You choose which firewall profiles to turn on: Domain, Private or Public. Only those that are off and aren't managed by your organization are turned on. The firewall rules stay as they are, so programs without a rule can lose their connection." + NeverAlone,
        RepairKind.TimeSynchronization => "Sets the clock from the time server that is already chosen, and starts the service Windows Time for that if it has to. The time can jump, and that can't be undone. Which server is used stays as it is.",
        RepairKind.TimeSourceConfiguration => "You choose where the clock gets its time from: your organization's domain or a time server that you name. Windows saves that and sets the clock right away. A source that your organization manages isn't changed. KillerBench can't tell whether the source you choose can be trusted." + NeverAlone,

        // Printing
        RepairKind.PrintQueues => "Lets paused printers print again, if they are set up on this computer and documents are waiting. Those documents start printing. A paused printer with nothing waiting stays paused, and printers on other computers aren't touched. KillerBench can't tell whether paper comes out.",
        RepairKind.PrinterOffline => "Turns off \"Use Printer Offline\" for printers that are set up on this computer, also where somebody turned it on on purpose. Documents that are waiting may start printing, and none is deleted. Printers on other computers aren't touched. KillerBench can't tell whether the printer itself is on.",
        RepairKind.PrintSpoolDirectory => "Creates the folder in which Windows keeps documents that are waiting to be printed, if it is missing. It has to be on a built-in drive with at least 1 GiB free. Printers, drivers and settings stay as they are. Print a page afterward to see whether printing works.",
        RepairKind.DefaultPrinter => "You choose the printer that Windows uses unless you pick another. This only runs when no printer is the default one, or when Windows contradicts itself about which one it is." + NeverAlone,
        RepairKind.PrintJobCancellation => "You choose one document that is stuck, and it is removed from the list. You have to print it again. All other documents stay, and so do the printer's settings." + NeverAlone,

        // Installing and updating
        RepairKind.InstallerRegistration => "Registers the service Windows Installer again, so that programs can be installed and removed. It needs administrator rights and only runs after you confirm it, while nothing is being installed and no restart is waiting. Your programs and files stay as they are." + NeverAlone,
        RepairKind.MsiProduct => "You choose one damaged program, and its own installer repairs it. That can replace the program's files and may change its settings and data, so back up what matters first. It needs administrator rights and only runs while nothing else is being installed and no restart is waiting." + NeverAlone,
        RepairKind.UpdateDataStoreReset => "Gives Windows Update a new, empty database when the old one is damaged, and looks for updates again. The old one is kept under another name. The update services stop for a moment, and the list of installed updates in Settings starts out empty. Installed updates stay. It needs administrator rights and only runs after you confirm it." + NeverAlone,
        RepairKind.BitsJobRetry => "You choose one background download of yours that failed, and Windows tries it once more. Other downloads stay as they are. KillerBench can't tell whether it will finish." + NeverAlone,

        // Drives and restore points
        RepairKind.StorageFileSystem => "You choose a drive with errors, and whether only the known ones are repaired or the whole drive is searched first. Programs can't use the drive meanwhile, so close files that are open on it. The drive that Windows runs from is repaired at the next restart. Back up what matters first, because this can't be undone." + NeverAlone,
        RepairKind.VolumeOptimization => "You choose a built-in drive and how to optimize it: what Windows recommends, telling an SSD which space is free, or defragmenting. It can take long and keep the drive busy. Your files and the times that Windows has planned stay as they are." + NeverAlone,
        RepairKind.SystemRestorePoint => "You enter a description, and Windows creates one restore point. Restore points that are already there stay, unless Windows needs their space. KillerBench can't tell whether going back to it would work." + NeverAlone,
        RepairKind.PreviousWindowsInstallationRemoval => "Removes the earlier version of Windows that is kept to go back to. After this you can't go back to it, and that can't be undone. Copy anything you still need from the folder Windows.old first. Windows may delete the rest of the files later. It only runs after you confirm it." + NeverAlone,
        RepairKind.SearchIndexRebuild => "Windows Search stops for a moment and starts again with an empty index. The old one is kept. Until the new one is complete, which can take hours, a search finds only part of your files. Which folders are searched stays as it is. It only runs after you confirm it." + NeverAlone,

        // The computer, BitLocker and power
        RepairKind.ComputerRename => "You enter the computer's new name. It counts after the next restart, which you start yourself. This is only for computers that don't belong to a domain. Shared folders, shortcuts and programs that use the old name may stop working, and KillerBench can't tell whether another computer already has the new one." + NeverAlone,
        RepairKind.BitLockerProtectionResume => "You choose an encrypted drive whose protection is paused, and it is turned on again. The keys stay the same. Make sure that you have the recovery key, because the computer may ask for it when it starts." + NeverAlone,
        RepairKind.BitLockerRecoveryBackup => "You choose a drive and where to save its recovery key. The key is written to a new file that only you and administrators can open, and no file is overwritten. Keep it somewhere else than on this computer, because it opens the drive." + NeverAlone,
        RepairKind.HighPerformancePowerPlan => "Switches to the power plan High performance. The computer uses more power, and a battery empties faster. The other plans stay, so you can switch back. It only runs after you confirm it, and not when your organization manages the power settings." + NeverAlone,
        RepairKind.HibernationDisable => "Turns off hibernation and deletes the large file it uses. Fast Startup may then be gone too, so starting can take longer. An open session is no longer saved to the disk, and a laptop with an empty battery loses it. It only runs after you confirm it, and not when your organization manages the power settings." + NeverAlone,
        RepairKind.PowerTimers => "You choose after how many minutes the screen turns off and the computer goes to sleep, with and without the power cable. Zero means never, which empties a battery. It isn't changed when your organization manages the power settings." + NeverAlone,

        // Programs and the event log
        RepairKind.OrcaCacheReset => "Moves the files that Outlook stores to work faster (its cache) aside, so that it builds new ones. Close Outlook first. Your mail, accounts and settings stay, and the old files are kept. It only runs after you confirm it." + NeverAlone,
        RepairKind.EventChannelEnable => "You choose one of the logs that Windows keeps but doesn't write to, and it is turned on. Events are recorded from then on and take up some space. All other logs stay as they are, and one that your organization manages isn't changed." + NeverAlone,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
}
