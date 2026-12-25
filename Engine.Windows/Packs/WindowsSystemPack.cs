using KillerBench.Engine.Core;

namespace KillerBench.Engine.Windows.Packs;

/// <summary>Identity, performance and hardware triage recipes. Most are diagnostic; every action is an explicit option.</summary>
public static class WindowsSystemPack
{
    public const string PackId = "windows.system";

    private static readonly IReadOnlyDictionary<string, string> None = new Dictionary<string, string>();
    private static readonly IReadOnlyDictionary<string, string> FoxitUpdater = new Dictionary<string, string> { ["hive"] = "HKCU", ["key"] = @"Software\Foxit Software\${product}\plugins\Updater", ["name"] = "UpdateMode" };

    public static RecipePack Build() => new(RecipePack.CurrentSchemaVersion, PackId, 1, WindowsPrimitiveLibrary.Platform, "Windows identity, performance and hardware triage",
    [
        new RecipeDefinition("identity.secure-channel", 1, "Trust between this computer and its domain", "Security",
            "Whether the domain still trusts this computer",
            new ProbeSpec("domain.secure-channel", None, new ExpectSpec(
            [
                new ExpectClause("equals", "True", ProbeVerdict.Clear),
                new ExpectClause("equals", "NotDomainJoined", ProbeVerdict.Information),
                new ExpectClause("equals", "False", ProbeVerdict.Attention) { Detail = "The domain no longer trusts this computer. An administrator of the domain can repair that with Test-ComputerSecureChannel -Repair -Credential, or take the computer out of the domain and add it again." },
                new ExpectClause("any", "", ProbeVerdict.Unknown)
            ])) { Name = "Secure channel" })
        {
            Symptoms = ["signin.domain-trust-broken"],
            Limitations = "You may still be able to sign in although this is broken, because Windows remembers earlier sign-ins. If it is fine, company settings or access to servers can still fail for another reason."
        },
        new RecipeDefinition("identity.entra-token", 1, "Sign-in to your organization (Microsoft Entra)", "Security",
            "Whether the computer belongs to the organization and you are signed in to it",
            new ProbeSpec("entra.status", None, new ExpectSpec(
            [
                new ExpectClause("equals", "YES/YES", ProbeVerdict.Clear),
                new ExpectClause("equals", "YES/NO", ProbeVerdict.Attention) { Detail = "This computer belongs to your organization (Microsoft Entra), but your sign-in to it is missing. Lock the computer and unlock it with your work account. If that doesn't help, check that login.microsoftonline.com can be reached. The error is in dsregcmd /status." },
                new ExpectClause("matches", "^NO/", ProbeVerdict.Information) { Detail = "This computer isn't joined to an organization with Microsoft Entra." },
                new ExpectClause("matches", "^YES/NONE$", ProbeVerdict.Information) { Detail = "This computer belongs to your organization (Microsoft Entra). Whether you are signed in to it only shows when KillerBench runs in your own account." },
                new ExpectClause("any", "", ProbeVerdict.Unknown)
            ])) { Name = "Entra state" })
        {
            Symptoms = ["signin.entra-join-broken"],
            Limitations = "KillerBench only looks at these two things, not at the rest of the registration."
        },
        new RecipeDefinition("identity.group-policy-age", 1, "Company settings (Group Policy)", "Security",
            "When the company's settings for this computer last arrived",
            new ProbeSpec("gpresult.hours-since-applied", None, new ExpectSpec(
            [
                new ExpectClause("equals", "NotDomainJoined", ProbeVerdict.Information),
                new ExpectClause("equals", "NeverApplied", ProbeVerdict.Attention) { Detail = "The company's settings for this computer (Group Policy) never arrived. Check that it reaches the domain controller and its SYSVOL folder, then run gpupdate /force." },
                new ExpectClause("less-than", "24", ProbeVerdict.Clear),
                new ExpectClause("greater-than", "23.99", ProbeVerdict.Attention) { Detail = "The company's settings for this computer (Group Policy) haven't arrived for more than a day. Check that it reaches the domain controller, that names can be looked up (DNS) and that the Group Policy Client service runs. Then run gpupdate /force." },
                new ExpectClause("any", "", ProbeVerdict.Unknown)
            ])) { Name = "Group Policy age" })
        {
            Symptoms = ["signin.group-policy-not-applying"],
            RequiresElevation = true,
            Limitations = "KillerBench only sees when the settings arrived. It doesn't look at what they are, or at the ones for your account."
        },
        new RecipeDefinition("performance.high-cpu", 1, "Busiest program", "Performance",
            "The busiest program during three seconds",
            new ProbeSpec("process.top-cpu", new Dictionary<string, string> { ["seconds"] = "3" }, new ExpectSpec(
            [
                new ExpectClause("greater-than", "60", ProbeVerdict.Attention) { Detail = "One program uses most of the processor. Its name is in the technical details. Virus scans and the search index finish on their own, so find out what the program does before you close it." },
                new ExpectClause("any", "", ProbeVerdict.Clear)
            ])) { Name = "CPU sample" })
        {
            Symptoms = ["perf.high-cpu"],
            Limitations = "KillerBench only watched for three seconds, so it can miss a program that is busy now and then. It can't tell whether a program is busy for a good reason."
        },
        new RecipeDefinition("hardware.memory-diagnostic", 1, "Test the memory at the next start", "Hardware",
            "The memory test ran after the restart",
            new ProbeSpec("bcd.bootsequence", None, new ExpectSpec(
            [
                new ExpectClause("contains", "{memdiag}", ProbeVerdict.Clear) { Detail = "The memory test is already planned for the next restart." },
                new ExpectClause("any", "", ProbeVerdict.Repairable) { Detail = "No memory test is planned. If Windows crashes for no clear reason, let it test the memory." }
            ])) { Name = "Boot sequence" })
        {
            Symptoms = ["hardware.memory-suspect"],
            Action = new ActionSpec("memory-diagnostic.schedule", None) { Timeout = TimeSpan.FromSeconds(15), Effects = "Windows tests the memory (RAM) once, at the next restart and before it starts. You can't use the computer while the test runs, and that can take a while. KillerBench reads the result after it.\nCommand: bcdedit /bootsequence {memdiag}" },
            Risk = RecipeRisk.Persistent,
            RequiresElevation = true,
            RequiresExplicitOptions = true,
            MayRequireRestart = true,
            RestartVerify = new ProbeSpec("memory-diagnostic.result", None, ExpectSpec.ClearWhenEquals("completed", ProbeVerdict.Unknown)),
            Limitations = "The test only finds damaged memory, it can't repair it. If it finds errors, the memory has to be replaced."
        },
        new RecipeDefinition("performance.high-memory", 1, "Program that uses the most memory", "Performance",
            "The program that uses the most memory",
            new ProbeSpec("process.top-memory", None, new ExpectSpec(
            [
                new ExpectClause("greater-than", "40", ProbeVerdict.Attention) { Detail = "One program uses more than 40% of the memory. Its name is in the technical details. That can be normal for a browser or a database. If it needs more and more, close it and open it again, and tell its maker." },
                new ExpectClause("any", "", ProbeVerdict.Clear)
            ])) { Name = "Memory sample" })
        {
            Symptoms = ["perf.high-memory"],
            Limitations = "This only shows one moment and one program. The check Vitals shows how full the memory is altogether."
        },
        new RecipeDefinition("performance.disk-busy", 1, "How busy the disks are", "Performance",
            "How busy the disks were during three seconds",
            new ProbeSpec("disk.busy-percent", new Dictionary<string, string> { ["samples"] = "3" }, new ExpectSpec(
            [
                new ExpectClause("greater-than", "90", ProbeVerdict.Attention) { Detail = "The disks are busy more than 90% of the time. Look at their health first, with the check Storage. The search index, virus scans and Windows Update can also be the cause." },
                new ExpectClause("any", "", ProbeVerdict.Clear)
            ])) { Name = "Disk sample" })
        {
            Symptoms = ["perf.disk-100-percent"],
            Limitations = "KillerBench only watched for three seconds, and it can't tell which program keeps the disks busy."
        },
        new RecipeDefinition("backup.vss-writers", 1, "Readiness for backups (VSS writers)", "Backup",
            "Whether every part of Windows is ready for a backup",
            new ProbeSpec("vss.unstable-writers", None, new ExpectSpec(
            [
                new ExpectClause("equals", "0", ProbeVerdict.Clear),
                new ExpectClause("equals", "InProgress", ProbeVerdict.Information) { Detail = "A backup is running right now. Let it finish, don't stop its services, and look again afterward." },
                new ExpectClause("any", "", ProbeVerdict.Attention) { Detail = "At least one part of Windows reports an error when it gets its files ready for a backup (a VSS writer). The technical details name it. Wait until no backup is running before you restart any service." }
            ])) { Name = "VSS writers" })
        {
            Symptoms = ["backup.vss-writer-failed"],
            RequiresElevation = true,
            Limitations = "KillerBench doesn't restart the service behind it by itself, because other parts of Windows may be using it. It also doesn't test a backup."
        },
        new RecipeDefinition("backup.shadow-storage", 1, "Space for shadow copies", "Backup",
            "How much of the space for shadow copies is used",
            new ProbeSpec("vss.shadowstorage-percent", None, new ExpectSpec(
            [
                new ExpectClause("less-than", "90", ProbeVerdict.Clear),
                new ExpectClause("any", "", ProbeVerdict.Attention) { Detail = "The space for shadow copies is at least 90% full. A new restore point or backup then deletes the oldest ones, or fails. If the drive has enough free space, you can allow more with vssadmin resize shadowstorage." }
            ])) { Name = "Shadow storage" })
        {
            Symptoms = ["backup.shadow-storage-full"],
            RequiresElevation = true,
            Limitations = "KillerBench doesn't change the limit, because only you know how much space the drive can spare."
        },
        new RecipeDefinition("apps.pdf-association", 1, "Program that opens PDF files", "Applications",
            "Which program opens PDFs in your account",
            new ProbeSpec("registry.value", new Dictionary<string, string> { ["hive"] = "HKCU", ["key"] = @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.pdf\UserChoice", ["name"] = "ProgId" }, new ExpectSpec(
            [
                new ExpectClause("present", "", ProbeVerdict.Information),
                new ExpectClause("absent", "", ProbeVerdict.Information) { Detail = "You haven't chosen a program for PDFs yet, so Windows uses its own. You can choose one in Settings, Apps, Default apps." },
                new ExpectClause("any", "", ProbeVerdict.Unknown)
            ])) { Name = "PDF handler" })
        {
            Symptoms = ["apps.file-association-wrong"],
            Limitations = "KillerBench only shows it. Windows doesn't let a program change it, only you can."
        },
        new RecipeDefinition("apps.foxit-auto-update-off", 1, "Turn off Foxit automatic updates", "Applications",
            "Foxit's automatic updates are off for your account",
            new ProbeSpec("registry.value", FoxitUpdater, new ExpectSpec(
            [
                new ExpectClause("equals", "0", ProbeVerdict.Clear) { Detail = "Foxit doesn't download or install updates by itself in your account." },
                new ExpectClause("equals", "1", ProbeVerdict.Repairable) { Detail = "Foxit downloads updates by itself and asks before it installs them. If you turn that off, security updates stop too, until somebody updates Foxit by hand." },
                new ExpectClause("equals", "2", ProbeVerdict.Repairable) { Detail = "Foxit downloads and installs updates by itself. If you turn that off, security updates stop too, until somebody updates Foxit by hand." },
                new ExpectClause("absent", "", ProbeVerdict.Repairable) { Detail = "Nothing is set for your account, so Foxit updates itself. If you turn that off, security updates stop too. It only works if Foxit has already stored its update settings in your account." },
                new ExpectClause("any", "", ProbeVerdict.Unknown)
            ])) { Name = "Foxit UpdateMode" })
        {
            Symptoms = ["apps.foxit-auto-updates"],
            Options = [new RecipeOption("product", "Exact Foxit product key name, such as Foxit PDF Editor 12.0") { Pattern = @"Foxit (PDF Editor|PDF Reader|PhantomPDF|Reader)( [0-9]{1,2}\.[0-9])?" }],
            Preconditions =
            [
                new ProbeSpec("registry.value", new Dictionary<string, string> { ["hive"] = "HKLM", ["key"] = @"SOFTWARE\Policies\Foxit\PDFEditor\Plugins", ["name"] = "Updater" }, new ExpectSpec(
                [
                    new ExpectClause("absent", "", ProbeVerdict.Clear),
                    new ExpectClause("present", "", ProbeVerdict.Attention) { Detail = "Your organization already manages the updates of Foxit PDF Editor, so they have to be changed there." },
                    new ExpectClause("any", "", ProbeVerdict.Unknown)
                ])) { Name = "Foxit updater policy" }
            ],
            Action = new ActionSpec("registry.set-string", new Dictionary<string, string>(FoxitUpdater) { ["value"] = "0" })
                { Timeout = TimeSpan.FromSeconds(15), Effects = "Foxit no longer downloads or installs updates by itself in your account. Security updates stop too, so somebody has to update Foxit by hand. Other accounts stay as they are.\nSetting: UpdateMode is set to 0" },
            Verify = new ProbeSpec("registry.value", FoxitUpdater, ExpectSpec.ClearWhenEquals("0", ProbeVerdict.Attention)) { Name = "Foxit UpdateMode" },
            Risk = RecipeRisk.Persistent,
            RequiresExplicitOptions = true,
            Limitations = "KillerBench can't undo this by itself, but it writes down the old setting. Foxit's own update service and its scheduled tasks stay, and only the company rules for PDF Editor are looked at."
        },
        new RecipeDefinition("apps.http-association", 1, "Default browser", "Applications",
            "Which browser opens links in your account",
            new ProbeSpec("registry.value", new Dictionary<string, string> { ["hive"] = "HKCU", ["key"] = @"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\http\UserChoice", ["name"] = "ProgId" }, new ExpectSpec(
            [
                new ExpectClause("present", "", ProbeVerdict.Information),
                new ExpectClause("absent", "", ProbeVerdict.Information) { Detail = "You haven't chosen a browser yet, so Windows uses its own. You can choose one in Settings, Apps, Default apps." },
                new ExpectClause("any", "", ProbeVerdict.Unknown)
            ])) { Name = "http handler" })
        {
            Symptoms = ["apps.default-apps-reset"],
            Limitations = "KillerBench only shows it. Windows doesn't let a program change it, only you can."
        },
        new RecipeDefinition("shell.explorer-restart", 1, "Restart the desktop and taskbar", "Windows",
            "Windows Explorer is running again",
            new ProbeSpec("process.running", new Dictionary<string, string> { ["name"] = "explorer", ["scope"] = "current-session" }, new ExpectSpec(
            [
                new ExpectClause("equals", "Running", ProbeVerdict.Repairable) { Detail = "Windows Explorer, which shows the desktop and the taskbar, is running. If they don't react, a restart of it can help." },
                new ExpectClause("equals", "NotRunning", ProbeVerdict.Attention) { Detail = "Windows Explorer isn't running, so it can't be restarted. Search for \"black screen\" in KillerBench to start it." },
                new ExpectClause("any", "", ProbeVerdict.Unknown)
            ])) { Name = "Explorer process" })
        {
            Symptoms = ["shell.taskbar-unresponsive"],
            Action = new ActionSpec("explorer.restart", None) { Timeout = TimeSpan.FromSeconds(20), Effects = "Closes Windows Explorer and starts it again. The desktop and the taskbar are gone for a moment, and File Explorer windows that are open close. Your other programs keep running, with everything in them." },
            Verify = new ProbeSpec("process.running", new Dictionary<string, string> { ["name"] = "explorer", ["scope"] = "current-session" }, ExpectSpec.ClearWhenEquals("Running", ProbeVerdict.Attention)),
            Risk = RecipeRisk.Reversible,
            RequiresExplicitOptions = true,
            Limitations = "KillerBench can't tell whether Windows Explorer is frozen, so only restart it if the desktop or the taskbar doesn't react."
        }
    ]);
}
