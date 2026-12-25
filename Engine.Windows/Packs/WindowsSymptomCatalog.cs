using KillerBench.Engine.Core;

namespace KillerBench.Engine.Windows.Packs;

/// <summary>
/// The built-in Windows symptom catalog. Each tree walks the service recipes that can explain a symptom in dependency
/// order, rules each one out or repairs it, and ends at a human hand-off with concrete guidance. Trees only reference
/// recipes in the built-in packs, which the fixtures enforce.
/// </summary>
public static class WindowsSymptomCatalog
{
    public const string CatalogId = "windows.symptoms";

    public static SymptomCatalog Build()
    {
        var symptoms = new List<Symptom>();
        var trees = new List<TriageTree>();
        var available = WindowsPacks.RecipeIds();

        Add("printing.nothing-prints", "Nothing prints", "Printing",
            "Nothing comes out of the printer, or documents stay in the list of waiting documents.",
            ["can't print", "printer not printing", "print queue stuck", "printing does not work", "print jobs"],
            ServiceChain("printing.spooler"),
            "KillerBench only checks the print service here. If it runs, open the printer's list of waiting documents and make sure the printer isn't paused or offline. Then print a test page from its properties, and look at the printer's own display and its network connection.");

        Add("printing.printer-offline", "Printer shows offline", "Printing",
            "Windows says the printer is offline although it is switched on.",
            ["printer offline", "offline printer"],
            ServiceChain("printing.spooler"),
            "Open the printer's list of waiting documents and make sure Use Printer Offline isn't ticked in its menu. For a network printer, compare the IP address on its display with the one in its port settings, and check that it answers a ping.");

        Add("network.no-internet", "No Internet access", "Network",
            "Windows says there is no Internet, or web pages don't load although the computer is connected.",
            ["no internet", "can't browse", "web pages won't load", "limited connectivity"],
            ServiceChain("network.dhcp-client", "network.dns-client", "network.location-awareness", "network.list-service", "network.ip-helper"),
            "Try another device on the same network. If it has no Internet either, the router or the provider is the cause. If only this computer is affected, the check Network looks at its address, the router and the name servers.");

        Add("network.wifi-missing", "Wi-Fi networks are missing", "Network",
            "Windows lists no Wi-Fi networks, or the Wi-Fi switch is gone.",
            ["no wifi", "wifi missing", "wireless not showing", "no wireless networks"],
            ServiceChain("network.wireless"),
            "Make sure Wi-Fi is on and airplane mode is off. Some laptops have a switch or a key for that. Then check in Device Manager whether the Wi-Fi adapter is turned on and shows no problem.");

        Add("network.wired-auth", "Wired connection will not authenticate", "Network",
            "The network at work or school asks computers to sign in, and the cable connection gets stuck at Authenticating or Identifying.",
            ["802.1x", "wired authentication", "dot3svc"],
            ServiceChain("network.wired-authentication"),
            "Ask whoever runs the network to check the network profile and the certificate on this computer. Both are needed to sign in.");

        Add("network.shares-unreachable", "Network shares are unreachable", "Network",
            "Shared folders or mapped drives can't be opened although the Internet works.",
            ["mapped drive", "network share", "unc path", "can't access share", "smb"],
            ServiceChain("network.workstation", "network.dns-client"),
            "Try the shared folder with the other computer's IP address instead of its name. If that works, only the name can't be found. Otherwise make sure your account may open the folder. An old server may only speak SMB1, which Windows no longer uses because it isn't safe.");

        Add("network.firewall-off", "Firewall reports it is off or cannot start", "Security",
            "Windows Security says the firewall is off, or its settings won't open.",
            ["firewall off", "firewall won't start", "windows firewall error"],
            ServiceChain("firewall.filtering-engine", "firewall.service"),
            "If both services run, the check Firewall services shows for which networks the firewall is on, and whether your organization manages it.");

        Add("audio.no-sound", "No sound", "Audio",
            "No program plays any sound, or the speaker icon shows an error.",
            ["no sound", "no audio", "audio not working", "speakers not working"],
            ServiceChain("audio.endpoints", "audio.service"),
            "Click the speaker icon and make sure the right speakers or headphones are chosen and not muted. Then check in Device Manager whether the sound device shows a problem.");

        Add("search.no-results", "Windows Search returns nothing", "Windows services",
            "The search in the Start menu or File Explorer finds nothing or doesn't react.",
            ["search broken", "start menu search", "search not working", "no search results", "search index"],
            ServiceChain("search.service"),
            "If the service runs, the check Windows Search shows how far Windows is with its search index. The index can be built again from there, but only if you choose it.");

        Add("update.stuck", "Windows Update is stuck or failing", "Windows Update",
            "Updates end with an error, stop at a percentage, or the update page shows an error.",
            ["windows update stuck", "update failed", "update error", "updates won't install"],
            ServiceChain("update.service", "update.transfers", "update.cryptography", "update.modules-installer", "update.orchestrator", "update.medic-service"),
            "The check Windows Update shows the error code, whether Windows waits for a restart, and what can be repaired.");

        Add("time.wrong-clock", "Clock is wrong", "Time",
            "The clock shows the wrong time, and signing in or opening websites can fail because of it.",
            ["wrong time", "clock wrong", "time sync", "certificate date error"],
            null,
            "The check Windows Time service shows where Windows gets the time and when it last did, and it can set the clock again. It only changes the source if you choose that. Also look at the time zone. If the clock is wrong every time the computer has been without power, the small battery inside it is dead.");

        Add("backup.fails", "Backup fails", "Backup",
            "Windows Backup, File History or another backup program ends with an error about a snapshot, a shadow copy or VSS.",
            ["backup failed", "vss error", "shadow copy error", "file history error"],
            ServiceChain("backup.vss", "backup.software-provider", "backup.windows-backup", "backup.block-level-engine"),
            "If the services run, the check Backup services shows which part of Windows stops the backup, and the latest errors about it.");

        Add("installer.msi-fails", "Programs will not install or uninstall", "Installation",
            "Installing or removing a program ends with error 1719 or a message about the Windows Installer service.",
            ["error 1719", "windows installer service could not be accessed", "can't install program", "uninstall fails", "msi"],
            ServiceChain("installer.service"),
            "If the service runs, the check Windows Installer service looks at its settings, at your organization's rules and at the latest errors.");

        Add("remote.rdp-fails", "Remote Desktop cannot connect", "Remote access",
            "Other computers can't connect to this one with Remote Desktop although the network works.",
            ["rdp not working", "remote desktop fails", "can't remote in"],
            ServiceChain("remote.desktop-services", "firewall.filtering-engine", "firewall.service"),
            "If the services run, the check Remote Desktop Services shows whether this computer waits for connections, who may connect, and whether the firewall lets them in.");

        Add("devices.usb-not-detected", "USB devices are not detected", "Devices",
            "Nothing happens when you plug in a USB device, or it comes and goes.",
            ["usb not working", "usb not detected", "device not recognized"],
            ServiceChain("core.plug-and-play-service", "devices.install-service"),
            "Try another USB port and another cable first. The check Device problems shows which devices report a problem and which drivers were installed lately.");

        Add("store.apps-fail", "Store apps will not open or install", "Applications",
            "Apps from the Microsoft Store close right away, or installing them never ends.",
            ["store not working", "apps won't open", "appx error", "store install stuck"],
            ServiceChain("applications.appx-deployment-service", "applications.readiness-service", "applications.state-repository-service", "applications.store-install-service", "applications.client-license-service"),
            "If the services run, the check App packages shows which apps are damaged and which installations failed.");

        Add("bluetooth.missing", "Bluetooth is missing or will not pair", "Devices",
            "The Bluetooth switch is gone, or devices can't be paired.",
            ["bluetooth missing", "bluetooth not working", "can't pair"],
            ServiceChain("devices.bluetooth-support"),
            "If the service runs, the check Bluetooth support shows whether Windows sees the Bluetooth adapter and the devices.");

        // Single-service and short-chain symptoms. Each maps to service recipes in the pack; the hand-off names the focused check.
        Service("profile.corrupt-cannot-load", "Profile will not load at sign-in", "Applications", "Signing in ends with a message about the User Profile Service, or you get an empty desktop that isn't yours.", ["user profile service failed", "temporary profile", "profile cannot load"], "The check Profiles shows whether Windows has set your own profile aside. Don't delete anything, because your files are most likely still there. Putting the profile back means changing the registry by hand, so leave that to somebody who knows how.", "profiles.user-profile-service");
        Service("signin.credential-prompts-repeat", "Credential prompts keep repeating", "Security", "Office, OneDrive or Windows keep asking for a password although it is right.", ["password prompt loop", "keeps asking for password", "credential prompt"], "Open Credential Manager in the Control Panel and look for old entries of this account. If you remove one, the program asks for the password once more and saves it again.", "security.credential-manager-service", "accounts.web-account-manager-service", "accounts.microsoft-account-sign-in-service");
        Service("signin.group-policy-not-applying", "Group Policy is not applying", "Security", "This computer belongs to a company network, and the settings that the company sends out (Group Policy) don't arrive.", ["gpupdate fails", "group policy not applying", "policy not updating"], "Whoever looks after the network can see with gpresult /h which settings arrived, and check whether this computer reaches the domain controller and its SYSVOL folder.", "core.group-policy-client-service", "identity.secure-channel", "identity.group-policy-age");
        Service("signin.domain-trust-broken", "Trust relationship with the domain failed", "Security", "Signing in ends with the message that the trust relationship between this computer and the domain failed.", ["trust relationship failed", "secure channel broken", "domain trust", "primary domain"], "An administrator of the domain can repair the connection with Test-ComputerSecureChannel -Repair -Credential, or take the computer out of the domain and add it again. Make sure first that you can sign in with a local administrator, or you can lock yourself out.", "identity.secure-channel");
        Service("signin.entra-join-broken", "Work account sign-in or single sign-on fails", "Security", "Microsoft 365 programs keep asking you to sign in, or say that this device isn't registered.", ["dsregcmd", "azure ad joined", "entra joined", "prt missing", "sso not working"], "Lock the computer and unlock it with your work account, which often helps. If it doesn't, check that login.microsoftonline.com can be reached. Whoever looks after the account can find the cause with dsregcmd /status, and should do that before the computer leaves the organization and joins again.", "identity.entra-token", "accounts.web-account-manager-service", "accounts.microsoft-account-sign-in-service");
        Service("perf.high-cpu", "PC is slow with high CPU use", "Performance", "The fan keeps running, everything is slow, and Task Manager shows the CPU near 100%.", ["high cpu", "cpu 100", "computer slow", "fan loud"], "Look at which program is the busiest. Virus scans, the search index and Windows Update finish on their own. If another program stays that busy, close it, update it or ask its maker.", "performance.high-cpu");
        Service("hardware.memory-suspect", "Random crashes that point at memory", "Hardware", "Windows or programs crash again and again, each time with a different error. Damaged memory (RAM) can cause that.", ["memory test", "ram test", "memtest", "random crashes", "bug check"], "Windows can test the memory at the next restart. It only happens if you choose it, and you can't use the computer while the test runs. The result shows up after you have signed in again.", "hardware.memory-diagnostic");
        Service("perf.high-memory", "PC is slow and memory is full", "Performance", "Task Manager shows the memory near 100%, or programs say they have too little of it.", ["high memory", "out of memory", "memory full", "memory leak"], "If one program needs more and more memory, close it and open it again, and tell its maker. The check Vitals shows how full the memory is altogether.", "performance.high-memory");
        Service("perf.disk-100-percent", "Disk is at 100% and everything waits", "Performance", "Task Manager shows the disk near 100% for minutes, and everything waits for it.", ["disk 100", "disk usage 100", "slow disk", "hdd 100%"], "Look at the health of the disk first, with the check Storage, because a dying disk looks just like this. Back up your files if it isn't healthy. The search index, virus scans and Windows Update can also keep a disk busy, but they finish on their own.", "performance.disk-busy", "storage.service");
        Service("backup.vss-writer-failed", "Backup reports a VSS writer error", "Backup", "The backup log says that a VSS writer failed or timed out. That is a part of Windows or of a program that gets its files ready for the backup.", ["vss writer failed", "writer error", "vss writer state"], "Restart the service that the writer belongs to, for example Windows Search for the Search writer, and run the backup again. Wait until no backup is running before you do that.", "backup.vss", "backup.software-provider", "backup.vss-writers");
        Service("backup.shadow-storage-full", "Shadow copies fail or disappear", "Backup", "Backups fail because there is too little space for shadow copies, or restore points disappear.", ["shadow storage", "insufficient storage for shadow copy", "restore points disappear"], "Free up space on the drive. If there is enough, you can give the shadow copies more of it with vssadmin resize shadowstorage.", "backup.shadow-storage");
        Service("apps.file-association-wrong", "Files open in the wrong program", "Applications", "PDFs or other files suddenly open in another program, often after an update or an installation.", ["wrong program opens", "file association", "opens in edge", "default pdf"], "Choose the program in Settings, Apps, Default apps. Only you can do that, because Windows doesn't let other programs change it.", "apps.pdf-association");
        Service("apps.default-apps-reset", "Default browser keeps resetting", "Applications", "Links open in another browser than the one you chose.", ["default browser reset", "links open in edge", "default apps reset"], "Choose your browser in Settings, Apps, Default apps, and make sure it is set for http, https and .htm.", "apps.http-association");
        Service("apps.foxit-auto-updates", "Foxit keeps updating itself", "Applications", "Foxit PDF Editor or Reader downloads or installs updates by itself, and you want to decide that.", ["foxit updates", "foxit auto update", "stop foxit updating", "foxit updater"], "KillerBench can turn off Foxit's automatic updates for your account (symptom run apps.foxit-auto-updates --repair --explicit --option product=NAME). Foxit then gets no security updates by itself either, so somebody has to install them by hand. In a company, use Foxit's own policy instead.", "apps.foxit-auto-update-off");
        Service("network.adapter-missing", "Network adapter is missing or disabled", "Network", "The network adapter isn't in Network Connections, or it is turned off there.", ["adapter missing", "adapter disabled", "no network adapter", "ethernet missing"], "If the adapter is only turned off, turn it on here (symptom run network.adapter-missing --repair --explicit --option adapter=NAME) or in Network Connections. If it isn't listed at all, the check Device problems shows whether its driver is the cause.", "network.disabled-adapters", "network.adapter-enable");
        Service("network.wifi-drops", "Wi-Fi keeps dropping", "Network", "Wi-Fi disconnects after a pause or after sleep and comes back by itself.", ["wifi drops", "wifi disconnects", "wireless keeps dropping", "wifi after sleep"], "Windows may turn off the Wi-Fi adapter to save power. KillerBench can stop that, if you choose it. If Wi-Fi still drops, move closer to the router to see whether the signal is the cause, and look for a newer driver.", "network.wireless", "network.wifi-power-saving");
        Service("shell.quick-access-broken", "Quick Access or jump lists are broken", "Windows", "Quick Access in File Explorer or the lists on the taskbar show old entries or none, or what you pinned doesn't open.", ["quick access broken", "jump list broken", "recent files missing", "pinned items not working"], "KillerBench can empty these lists so that Windows builds new ones, but only if you choose it. What you pinned to Quick Access has to be pinned again.", "shell.quick-access-reset");
        Service("printing.spooler-crashes", "Print Spooler keeps stopping", "Printing", "The print service stops again soon after it starts, often because of one document that is stuck.", ["spooler crashes", "spooler keeps stopping", "print spooler stops", "stuck document crashes spooler"], "KillerBench can remove every document that is waiting to be printed, but only if you choose it. They have to be printed again. If the service still stops, the check Printing shows which printer driver is the cause.", "printing.spooler", "printing.spool-clear");
        Service("network.mtu-black-hole", "Some sites or VPN traffic hang", "Network", "Small pages work, but large pages, a VPN or some websites hang. Then the packets that this computer sends may be too large for the connection (MTU).", ["mtu", "large pages hang", "vpn traffic hangs", "black hole", "ipv6 sites hang"], "KillerBench can set the size of the packets, but only if you choose it. Ask your VPN or internet provider for the right number first, because a wrong one makes it worse.", "network.mtu-set");
        Service("devices.problem-code", "A device shows a problem code", "Devices", "Device Manager shows a yellow mark on a device, or it reports code 10, 28, 43 or a similar one.", ["code 10", "code 43", "code 28", "device problem", "yellow exclamation device manager"], "KillerBench can restart the device, if you choose it. If the code comes back, install the driver from the maker of the device.", "core.plug-and-play-service", "devices.install-service", "devices.problem-devices", "devices.restart-device");
        Service("storage.usb-drive-not-mounting", "External drive does not appear", "Storage", "Windows notices an external or second drive, but File Explorer doesn't show it.", ["usb drive not showing", "drive missing", "no drive letter", "external drive not appearing"], "The drive may only lack a drive letter. KillerBench can give it one, if you choose it. If the drive isn't on the list, open Disk Management: it may be offline or not formatted. Formatting deletes everything on it.", "core.plug-and-play-service", "storage.service", "storage.unlettered-volumes", "storage.assign-letter");
        Service("store.package-corrupt", "One Store app is broken", "Applications", "One app from the Store doesn't open or says it needs a repair, while others work.", ["app won't open", "store app broken", "reset app", "appx package corrupt"], "KillerBench can set the app up again from the files on this computer, if you choose it. If those files are damaged, install the app again from the Store.", "applications.appx-deployment-service", "applications.state-repository-service", "apps.package-reregister");
        Service("power.battery-drains", "Battery drains in sleep", "Power", "The laptop wakes up by itself, or its battery is drained after sleep.", ["battery drains in sleep", "wakes by itself", "wake timers", "battery drain"], "Look at what is set to wake the computer. For a scheduled task, turn that off in Task Scheduler, on the tab Conditions of the task. You can also turn off all wake timers in the advanced power settings, but then planned updates and backups no longer wake the computer.", "power.wake-timers");
        Service("shell.taskbar-unresponsive", "Taskbar or desktop is frozen", "Windows", "The taskbar or the desktop doesn't react, or icons are missing.", ["taskbar frozen", "taskbar not responding", "restart explorer", "desktop frozen"], "KillerBench can restart Windows Explorer, which shows the desktop and the taskbar, but only if you choose it. File Explorer windows that are open close. Your other programs keep running.", "shell.explorer-restart");
        Service("signin.no-user-manager", "Sign-in hangs at Welcome", "Windows services", "Signing in stays at Welcome, or programs don't start afterward, because the User Manager service isn't running.", ["stuck at welcome", "user manager service"], "If the service can't be started, the check Windows services shows how it failed before.", "core.user-manager-service");
        Service("update.medic-tampered", "Windows Update Medic is disabled", "Windows Update", "The service that repairs Windows Update is missing or turned off, often because of a tweaking tool.", ["waasmedic", "update medic disabled"], "The check Windows Update Medic Service shows whether the service is still set up right, or whether your organization's rules turn it off.", "update.medic-service");
        Service("storage.storage-service-down", "Storage settings will not open", "Storage", "The storage settings stay empty or don't open because the Storage Service isn't running.", ["storage service", "storage settings blank", "disk management"], "If the service can't be started, the check Storage Service shows more about it.", "storage.service");
        Service("storage.optimize-service-down", "Optimize Drives will not run", "Storage", "Defragment and Optimize Drives says that its service isn't running.", ["optimize drives service", "defrag service"], "If the service can't be started, the check Optimize Drives service shows more about it.", "storage.optimize-drives-service");
        Service("network.file-sharing-inbound-fails", "Other PCs cannot reach this PC's shares", "Network", "Other computers can't open the folders that this computer shares, although its own network connection works.", ["can't access my shares", "file sharing not working", "server service"], "If the services run, the check File sharing (SMB) shows what is shared, whether the firewall allows it, and whether other computers can find this one.", "network.smb-server", "network.function-discovery-provider-host", "network.function-discovery-resource-publication");
        Service("network.vpn-fails", "VPN will not connect", "Network", "A VPN that is set up in Windows doesn't connect, or the VPN page shows an error.", ["vpn not connecting", "vpn error", "rasman"], "If the service runs, the check Remote Access Connection Manager shows how the VPN is set up.", "network.remote-access-service");
        Service("network.proxy-wrong", "Proxy settings are wrong or stuck", "Network", "The browser shows a proxy error, or Windows never finishes looking for a proxy server.", ["proxy error", "proxy stuck", "wpad"], "The check Network shows which proxy settings are in use. KillerBench can remove a wrong proxy server that is set for the whole computer (symptom run network.proxy-wrong --repair --explicit). The one in your browser or your account you change yourself, in Settings, Network and Internet, Proxy.", "network.winhttp-autoproxy-service", "network.winhttp-proxy-reset");
        Service("network.ipv6-broken", "IPv6 or tunnel adapters are broken", "Network", "Connections over IPv6 don't work, or ports that you forwarded in Windows don't.", ["ipv6 not working", "ip helper", "teredo", "port proxy"], "If the service runs, the check Network shows how the network adapters are set up.", "network.ip-helper");
        Service("network.discovery-off", "Network discovery is off or devices are missing", "Network", "Other computers and printers don't show up under Network.", ["network discovery", "can't see other computers"], "Windows only looks for other devices on a private network. Change the network to private in Settings only if you trust everybody on it. The check Network Connections shows more about the service behind it.", "network.connections-service", "network.function-discovery-provider-host", "network.function-discovery-resource-publication");
        Service("security.fips-required", "FIPS mode is required but off", "Security", "A rule at work asks for FIPS mode, usually for BitLocker with a PIN, and it is off on this computer.", ["fips", "fips mode", "fips compliance", "fips 140"], "Turn on FIPS mode only if a rule asks for it (symptom run security.fips-required --repair --explicit). Create the BitLocker PIN after that. Some programs stop working in FIPS mode and need a replacement.", "security.fips-policy-enable");
        Service("security.tpm-not-ready", "TPM is not ready", "Security", "BitLocker or Windows Hello says that the security chip of this computer (TPM) isn't ready or can't be used.", ["tpm not ready", "tpm", "trusted platform module", "bitlocker tpm"], "KillerBench can get the chip ready without deleting the keys on it (symptom run security.tpm-not-ready --repair --explicit). If the chip has to be cleared, that is your decision: without the BitLocker recovery key you can then lose access to your files.", "security.tpm-initialize");
        Service("security.center-blank", "Windows Security shows nothing", "Security", "Windows Security is empty or says that its service isn't running.", ["windows security blank", "security center service"], "If the service runs, the check Windows Security Center shows which antivirus program Windows knows about.", "security.center-service");
        Service("security.smart-card-not-read", "Smart card is not read", "Security", "The computer doesn't read your smart card, or says that the service for it isn't available.", ["smart card not working", "scardsvr"], "If the service runs, the check Smart card support shows whether Windows sees the card reader.", "devices.smart-card-service");
        Service("security.biometric-missing", "Fingerprint or face sign-in is missing", "Security", "Windows Hello doesn't offer to sign in with your fingerprint or face.", ["fingerprint missing", "face recognition missing", "biometric service"], "If the service runs, the check Biometric support shows whether Windows sees the sensor. If it doesn't, the sensor needs its driver from the maker of the computer.", "devices.biometric-service");
        Service("display.fonts-broken", "Fonts render wrong or are missing", "Devices", "Text shows boxes or the wrong font, or programs complain about fonts.", ["fonts broken", "font cache", "missing fonts"], "Windows keeps a store of font data, and that can be damaged. The check Windows Font Cache Service looks at it, and can build it again if you choose that.", "display.font-cache-service");
        Service("display.enhancement-service-down", "Brightness or night light controls are missing", "Devices", "The slider for the brightness or the switch for the night light is gone.", ["brightness slider missing", "night light missing"], "If the service runs, the check Display Enhancement Service shows more about it. A missing graphics driver can also be the cause.", "display.enhancement-service");
        Service("input.keyboard-mouse-dead", "Keyboard or mouse does not work", "Devices", "The keyboard or mouse has power but doesn't react.", ["keyboard not working", "mouse not working", "hid service"], "Try another USB port, or new batteries. The check Human Interface Device Service shows whether the device reports a problem.", "devices.human-interface-service");
        Service("input.touch-keyboard-missing", "Touch keyboard or handwriting is missing", "Devices", "The keyboard on the screen doesn't appear, or writing by hand doesn't work.", ["touch keyboard missing", "text input service"], "If the service runs, the check Text Input Management Service shows more about it.", "input.text-management-service");
        Service("devices.camera-not-working", "Camera does not work", "Devices", "Programs find no camera, or it doesn't start.", ["camera not working", "webcam not detected", "frame server"], "Check in Settings, Privacy and security, Camera, whether programs may use the camera. Some laptops also have a cover or a key for it. The check Camera support shows whether Windows sees it.", "devices.camera-frame-server");
        Service("devices.scanner-not-found", "Scanner is not found", "Devices", "Scanning programs don't find the scanner.", ["scanner not working", "wia service"], "Make sure the scanner is switched on and connected. The check Windows Image Acquisition shows whether Windows sees it.", "devices.image-acquisition-service");
        Service("devices.phone-not-detected", "Phone or camera storage is not detected", "Devices", "A phone or camera that is plugged in doesn't appear in File Explorer.", ["phone not showing", "mtp not working"], "Unlock the phone and allow the transfer of files on it, and try another cable, because some can only charge. The check Portable Device Enumerator Service shows more about the service.", "devices.portable-device-enumerator");
        Service("devices.autoplay-broken", "AutoPlay does not appear", "Devices", "Windows doesn't ask what to do when you put in a disc or a USB drive.", ["autoplay not working", "shell hardware detection"], "Check in Settings, Bluetooth and devices, AutoPlay, whether it is on. The check Shell Hardware Detection shows more about the service behind it.", "devices.shell-hardware-detection-service");
        Service("devices.pairing-service-down", "Devices will not pair", "Devices", "Pairing a wireless device fails right away.", ["pairing fails", "device association service"], "If the service runs, the check Device Association Service shows more about it.", "devices.association-service");
        Service("power.service-down", "Power settings are unavailable", "Power", "The power settings don't open, or the power plan can't be changed.", ["power service", "power options missing"], "If the service can't be started, the check Core Windows services shows more about it.", "core.power-service");
        Service("license.not-activated", "Windows is not activated", "Windows", "Windows says that it isn't activated, or activating it ends with an error.", ["not activated", "activation error", "license"], "If the services run, the check Windows activation shows the state of the license and the latest errors.", "applications.license-manager-service", "applications.client-license-service");
        Service("remote.winrm-fails", "Remote PowerShell or WinRM fails", "Remote access", "Nobody can manage this computer from another one with PowerShell (WinRM).", ["winrm not working", "remote powershell fails", "enter-pssession"], "If the service runs, the check Windows Remote Management shows whether this computer waits for connections, and the latest errors.", "remote.winrm-service");
        Service("eventlog.stopped", "Event Viewer is empty or fails", "Windows services", "Event Viewer is empty or says that its service isn't available.", ["event log service", "event viewer empty"], "If the service can't be started, the check Windows Event Log shows more about it.", "eventlog.service");
        Service("eventlog.collector-down", "Event forwarding stopped", "Windows services", "This computer collects events from other ones, and no new ones arrive.", ["event collector", "event forwarding", "event subscriptions"], "If the service can't be started, the check Windows Event Collector shows more about it.", "events.collector-service");
        Service("wmi.broken", "WMI queries fail", "Windows management", "Programs that look after computers report WMI errors or an invalid class.", ["wmi error", "invalid class", "winmgmt"], "The check WMI repository shows whether the database behind it is damaged. It can be repaired there, but only if you choose it.", "wmi.service");
        Service("wer.not-reporting", "Error reporting is not working", "Windows services", "Programs crash, and Windows keeps no error report about it.", ["error reporting", "wer service"], "If the service can't be started, the check Windows Error Reporting shows more about it.", "diagnostics.error-reporting-service");
        Service("diagnostics.policy-service-down", "Troubleshooters will not run", "Windows services", "The troubleshooters of Windows say that the Diagnostic Policy Service isn't running.", ["diagnostic policy service", "troubleshooter error"], "If the service can't be started, the check Diagnostic Policy Service shows more about it.", "diagnostics.policy-service");
        Service("tasks.not-running", "Scheduled tasks do not run", "Windows services", "Scheduled tasks don't start, or Task Scheduler can't connect.", ["task scheduler", "scheduled task not running"], "If the service runs, the check Scheduled tasks shows which tasks are turned off, failed or missed their time.", "tasks.scheduler-service");
        Service("core.rpc-failures", "RPC server is unavailable", "Windows services", "Programs say that the RPC server is unavailable, or report DCOM errors.", ["rpc server unavailable", "dcom error", "rpc error"], "Windows can't work without these services, so restart the computer if one of them doesn't run. The check Core Windows services shows more about them. If the message is about another computer, that one may be off or its firewall in the way.", "core.rpc-endpoint-mapper", "core.remote-procedure-call", "core.dcom-launcher");
        Service("core.background-broker-down", "Apps and notifications fail to start", "Windows services", "Apps and notifications don't work because services that they need aren't running.", ["broker infrastructure", "coremessaging"], "If a service can't be started, restart the computer. The check Core Windows services shows more about them.", "core.background-tasks-infrastructure", "core.messaging");
        Service("core.network-store-down", "Networking is completely broken", "Windows services", "No network adapter works, and the network services don't start.", ["nsi service", "network store interface"], "If the service can't be started, restart the computer. The check Core Windows services shows more about it.", "core.network-store-interface-service");
        Service("notifications.broken", "Notifications and COM events fail", "Windows services", "Notifications never appear, or programs report errors with the COM+ Event System.", ["notifications not working", "com+ event system"], "If the services run, the check Windows system notifications shows more about them.", "notifications.com-event-system", "notifications.system-event-notification");
        Service("shell.start-menu-broken", "Start menu does not open", "Windows services", "The Start menu, the search box or Settings don't open.", ["start menu broken", "start menu not opening"], "If the service runs, the check App packages shows whether the Start menu's own files are damaged.", "applications.state-repository-service");

        // Settings pack symptoms.
        Service("boot.fast-startup-corruption", "Problems that only a full restart fixes", "Windows", "A problem stays when you shut the computer down and start it again, but Restart clears it. Fast Startup can cause that, because Windows then keeps part of itself for the next start.", ["fast startup", "restart fixes it but shutdown doesn't", "hiberboot"], "KillerBench can turn off Fast Startup, if you choose it. Windows then shuts down completely every time, and starting can take a little longer.", "power.fast-startup-disable");
        Service("boot.safe-mode-stuck", "Windows keeps booting into Safe Mode", "Windows", "Windows starts in Safe Mode every time although nobody chose it.", ["stuck in safe mode", "boots to safe mode", "safeboot"], "If Windows still starts in Safe Mode after the repair, open msconfig and clear the box Safe boot on the tab Boot.", "boot.safeboot-clear");
        Service("profile.temporary", "Signed in with a temporary profile", "Applications", "Windows says that you are signed in with a temporary profile, and the files on your desktop are gone.", ["temporary profile", "temp profile", "signed in with a temporary profile", "files missing after sign in"], "Don't save anything in the temporary profile, because Windows deletes it when you sign out. Your own files are most likely still there. The check Profiles shows which entry belongs to your account. Putting it back means renaming the entry that ends in .bak in the registry, so leave that to somebody who knows how.", "profile.temporary-detect");
        Service("display.black-screen-after-login", "Black screen with a cursor after sign-in", "Devices", "You can sign in, but then there is only a black screen without a desktop or taskbar.", ["black screen after login", "no desktop", "no taskbar", "explorer not starting"], "If Windows Explorer runs and the screen is still black, a second screen may be set as the main one. Press Windows+P to change that. The check Display devices shows whether the graphics driver is the cause.", "shell.explorer-start");

        return new SymptomCatalog(SymptomCatalog.CurrentSchemaVersion, CatalogId, 1, WindowsPrimitiveLibrary.Platform, "Windows symptoms", symptoms, trees);

        void Service(string id, string title, string area, string description, string[] aliases, string guidance, params string[] recipeIds) =>
            Add(id, title, area, description, aliases, ServiceChain(recipeIds), guidance);

        void Add(string id, string title, string area, string description, string[] aliases, (IReadOnlyList<TriageNode> Nodes, string Root)? chain, string guidance)
        {
            if (chain is { } tree)
            {
                trees.Add(new TriageTree(id, tree.Root, tree.Nodes) { Title = title });
                symptoms.Add(new Symptom(id, title, area, description) { Aliases = aliases, TreeId = id, Guidance = guidance });
            }
            else symptoms.Add(new Symptom(id, title, area, description) { Aliases = aliases, Guidance = guidance });
        }

        (IReadOnlyList<TriageNode> Nodes, string Root)? ServiceChain(params string[] recipeIds)
        {
            var unknown = recipeIds.Where(id => !available.Contains(id)).ToArray();
            if (unknown.Length > 0) throw new InvalidOperationException("Symptom catalog references recipes outside the built-in packs: " + string.Join(", ", unknown));
            var known = recipeIds;
            var nodes = new List<TriageNode>();
            for (int i = 0; i < known.Length; i++)
            {
                string nodeId = "r" + (i + 1);
                string next = i + 1 < known.Length ? "r" + (i + 2) : "handoff";
                nodes.Add(new TriageNode(nodeId, TriageNodeKind.Recipe)
                {
                    RecipeId = known[i],
                    Next = new Dictionary<string, string>
                    {
                        [nameof(RecipeRunOutcome.Clear)] = next,
                        [nameof(RecipeRunOutcome.Repaired)] = next,
                        [nameof(RecipeRunOutcome.RepairAvailable)] = "authorize",
                        [nameof(RecipeRunOutcome.RestartRequired)] = "restart",
                        ["default"] = next
                    },
                    Guidance = "Checks whether " + known[i] + " explains the symptom."
                });
            }
            nodes.Add(new TriageNode("authorize", TriageNodeKind.Terminal) { Terminal = TriageTerminal.NeedsHuman, Guidance = "This can be repaired. Run it again and allow repairs to do that. A repair that you have to choose also needs your confirmation and its values." });
            nodes.Add(new TriageNode("restart", TriageNodeKind.Terminal) { Terminal = TriageTerminal.NeedsHuman, Guidance = "Restart Windows, then run this symptom again." });
            nodes.Add(new TriageNode("handoff", TriageNodeKind.Terminal) { Terminal = TriageTerminal.NeedsHuman, Guidance = "KillerBench found nothing here that it can repair." });
            return (nodes, "r1");
        }
    }
}
