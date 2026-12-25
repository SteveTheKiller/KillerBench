using KillerBench.Engine.Core.Checks;

namespace KillerBench.Engine.Windows;

/// <summary>What the checks look at that stand in an area with few others, one by one, so that a person knows what to expect of them.
/// Each line says what the check really reads. When a check reads something else, its line changes too.</summary>
internal static class ToolDetails
{
    internal static readonly IReadOnlyDictionary<string, ToolDetail[]> Looks = new Dictionary<string, ToolDetail[]>(StringComparer.Ordinal)
    {
        ["privacy"] =
        [
            new("Location", "Whether apps may ask where this computer is, and whether Find My Device is allowed."),
            new("Sensors", "Whether a rule turns off sensors, such as the ones for light and movement."),
            new("Diagnostic data", "How much Windows may report to Microsoft, and whether crash reports are on."),
            new("Advertising and suggestions", "Whether apps get your advertising ID, and whether Windows suggests apps and offers."),
            new("Camera", "Whether apps may use the camera."),
            new("Microphone", "Whether apps may use the microphone."),
            new("Activity history", "Whether Windows may keep a list of what you did, and send it to Microsoft."),
            new("App activity", "Whether Windows remembers which programs you start."),
            new("Typing and inking", "Whether Windows may learn from what you type and write by hand."),
            new("Clipboard history", "Whether Windows keeps what you copied earlier, so that you can paste it again."),
            new("Clipboard sync", "Whether what you copy also reaches your other devices."),
            new("Feedback prompts", "How often Windows may ask what you think of it."),
            new("Spotlight", "Whether Windows may show changing pictures and tips from the internet."),
            new("Update sharing", "Whether updates also come from other computers and go on to them."),
            new("Online speech", "Whether what you say may go to Microsoft to be turned into text."),
            new("Web search", "Whether the search of Windows also looks on the internet."),
            new("Network privacy", "Whether Windows tests the internet connection, and how it asks for other computers on the network.")
        ],
        ["bitlocker"] =
        [
            new("Encryption", "Whether the drive is encrypted, and how far it has come if that is still running."),
            new("Protection", "Whether protection is on. While it is paused, for example for an update, the drive isn't safe."),
            new("Lock", "Whether the drive is locked right now."),
            new("Recovery keys", "Find recovery protectors lists the keys that the drive has, without showing the keys themselves.")
        ],
        ["depot"] =
        [
            new("Seven programs", "Whether Microsoft 365, OneDrive, Teams, Chrome, Acrobat Reader, Zoom and 7-Zip are installed. It installs none of them."),
            new("Updates, name, browser, privacy and cleanup", "It reminds you of them. Each one has a check of its own."),
            new("Accounts", "It reminds you to add an administrator account, and to look at who else is an administrator."),
            new("Microsoft Edge", "It reminds you to go through the rules that are set for it."),
            new("Taskbar, Start and notifications", "It reminds you to set them up for the account that uses this computer.")
        ],
        ["computer-name"] =
        [
            new("The new name", "Whether Windows takes it. More than 15 characters can cause trouble in a company network."),
            new("The name it has", "What this computer is called now, and whether another name is still waiting for a restart."),
            new("Company network", "Whether this computer belongs to one. Then only the company can change its name."),
            new("Restart", "Whether Windows is waiting for a restart. It has to come before the name can change.")
        ],
        ["cleanup"] =
        [
            new("Temporary files", "What programs and Windows left in their folders for temporary files."),
            new("Caches", "What browsers, Office and the graphics driver keep so that they work faster. They build it again when they need it."),
            new("Small pictures and icons", "The previews of your files and the icons that File Explorer keeps."),
            new("Parts of updates", "What Windows has downloaded and keeps to pass on to other computers."),
            new("Crash reports", "Error reports and memory dumps of programs and of Windows."),
            new("Recycle Bin", "What you have deleted and could still get back.")
        ],
        ["profiles"] =
        [
            new("Last use", "When each account was last used. You choose after how many days one counts as old."),
            new("Accounts in use", "The ones that are signed in or belong to Windows. They never count as old."),
            new("Services and tasks", "Whether a service or a scheduled task still runs under an account."),
            new("Windows' own list", "Whether Windows keeps a second entry for an account, as it does when one couldn't be loaded.")
        ],
        ["tasks"] =
        [
            new("Each task", "Its name, whether it is on, and the account it runs under."),
            new("The last run", "How it ended, and how many runs were missed."),
            new("Broken tasks", "Tasks that have nothing to do, or whose account or times are missing."),
            new("The service behind them", "Whether Task Scheduler itself has failed lately.")
        ],
        ["debloat"] =
        [
            new("Recall and AI", "Whether Recall is installed, and whether rules turn off Copilot and other AI in Windows."),
            new("Reports to Microsoft", "The services, tasks and settings that send them."),
            new("Suggestions and ads", "In the search, in Start, on the taskbar, on the lock screen and as notifications."),
            new("Microsoft Edge", "Which rules are set for its sidebar, its shopping help and its start in the background."),
            new("Power", "Which plan is in use, when the computer goes to sleep, and whether hibernation is on."),
            new("Office languages", "Which languages Office has installed."),
            new("The manufacturer's software", "What HP, Dell, ASUS, Acer or Lenovo put on their own computers."),
            new("Apps that came along", "Which of the usual preinstalled apps are there.")
        ],
        ["storage"] =
        [
            new("Free space", "How full every drive is. Less than 10 percent free counts as too little."),
            new("File system", "Whether Windows has marked the chosen drive as damaged."),
            new("Health", "What the drives report about their temperature, wear and errors."),
            new("Drives and controllers", "Whether Device Manager reports a problem with one."),
            new("Earlier errors", "What Windows wrote down about drives lately."),
            new("Space that Windows uses", "How much shadow copies, such as restore points, and the paging file use."),
            new("Upkeep", "Whether Storage Sense and Disk Cleanup are set up to run."),
            new("Limits", "Whether accounts may only use part of a drive.")
        ],
        ["storage-spaces"] =
        [
            new("Pools", "Whether each group of drives is healthy, and whether it can still be written to."),
            new("Drives made from a pool", "Whether each one is healthy, and how it is protected if a real drive fails."),
            new("Size", "How large pools and their drives are, and how much of the pool they take.")
        ]
    };

    internal static readonly IReadOnlyDictionary<string, ToolDetail[]> Changes = new Dictionary<string, ToolDetail[]>(StringComparer.Ordinal)
    {
        // The settings have their names already, and the window has them in every language.
        ["privacy"] = [new("Clipboard history", ""), .. PrivacyBooleanSettingCatalog.All.Select(setting => new ToolDetail(setting.Title, ""))],
        ["bitlocker"] =
        [
            new("Encrypt the Windows drive", "After its recovery key was saved to a new file. The computer needs a security chip (TPM) that is ready."),
            new("Add a key", "Another recovery password, or the security chip (TPM) for the Windows drive."),
            new("Save the key for your company", "In Active Directory or Microsoft Entra, where your administrators find it."),
            new("Open a drive by itself", "Unlocks another drive of this computer as soon as Windows has started."),
            new("Decrypt", "Takes the encryption away. After that, everybody who has the drive can read it.")
        ]
    };
}
