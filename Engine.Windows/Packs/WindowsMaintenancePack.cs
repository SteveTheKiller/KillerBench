using KillerBench.Engine.Core;

namespace KillerBench.Engine.Windows.Packs;

/// <summary>Procedures and targeted repairs that need explicit confirmation and, mostly, an option naming the exact target.</summary>
public static class WindowsMaintenancePack
{
    public const string PackId = "windows.maintenance";

    private static readonly IReadOnlyDictionary<string, string> None = new Dictionary<string, string>();
    private static readonly IReadOnlyDictionary<string, string> SelectedPartition = new Dictionary<string, string>
        { ["disk"] = "${disk}", ["partition"] = "${partition}", ["fingerprint"] = "${fingerprint}" };

    public static RecipePack Build() => new(RecipePack.CurrentSchemaVersion, PackId, 1, WindowsPrimitiveLibrary.Platform, "Windows maintenance procedures and targeted repairs",
    [
        new RecipeDefinition("shell.quick-access-reset", 1, "Reset Quick Access history", "Windows",
            "The stored lists are gone, and Windows builds new ones",
            new ProbeSpec("file.count", new Dictionary<string, string> { ["folder"] = "recent-automatic-destinations" }, new ExpectSpec(
            [
                new ExpectClause("equals", "0", ProbeVerdict.Clear) { Detail = "Windows has stored no lists of recent files, so there is nothing to reset." },
                new ExpectClause("any", "", ProbeVerdict.Repairable) { Detail = "Windows has stored lists of recent files. KillerBench can't tell whether they are damaged, so reset them only if Quick Access or the lists on the taskbar don't work." }
            ])) { Name = "Jump-list files" })
        {
            Symptoms = ["shell.quick-access-broken"],
            Action = new ActionSpec("file.retain-folder", new Dictionary<string, string> { ["folder"] = "recent-automatic-destinations" })
                { Timeout = TimeSpan.FromSeconds(30), Effects = "Empties Quick Access and the lists of recent files on the taskbar, for your account only. What you pinned to Quick Access is gone too and has to be pinned again. Your files stay, and KillerBench keeps the old lists in its own folder." },
            Risk = RecipeRisk.Persistent,
            RequiresExplicitOptions = true,
            Limitations = "KillerBench can't tell beforehand whether the lists are damaged."
        },
        new RecipeDefinition("printing.spool-clear", 1, "Delete all waiting print jobs", "Printing",
            "No document is waiting anymore, and the print service runs",
            new ProbeSpec("file.count", new Dictionary<string, string> { ["folder"] = "spool-printers" }, new ExpectSpec(
            [
                new ExpectClause("equals", "0", ProbeVerdict.Clear) { Detail = "No document is waiting to be printed." },
                new ExpectClause("any", "", ProbeVerdict.Repairable) { Detail = "Documents are waiting to be printed. KillerBench can't tell whether one of them is stuck, so clear the list only if printing doesn't work." }
            ])) { Name = "Spool files" })
        {
            Symptoms = ["printing.spooler-crashes"],
            Action = new ActionSpec("spooler.clear-spool", None)
                { Timeout = TimeSpan.FromSeconds(60), Effects = "Removes every document that is waiting to be printed, for all printers and all people on this computer. They have to be printed again. The print service stops for a moment, and KillerBench keeps the removed print files in its own folder." },
            Verify = new ProbeSpec("service.running", new Dictionary<string, string> { ["name"] = "Spooler" }, ExpectSpec.ClearWhenEquals("Running", ProbeVerdict.Attention)) { Name = "Spooler running" },
            Risk = RecipeRisk.Persistent,
            RequiresElevation = true,
            RequiresExplicitOptions = true,
            Limitations = "If a printer driver makes the print service stop, it will do so again with the next document. The check Printing can show which driver it is."
        },
        new RecipeDefinition("network.mtu-set", 1, "Set the packet size of a connection (MTU)", "Network",
            "The network connection has the new MTU",
            new ProbeSpec("netip.mtu", new Dictionary<string, string> { ["name"] = "${interface}", ["family"] = "${family}" }, new ExpectSpec(
            [
                new ExpectClause("less-than", "1280", ProbeVerdict.Repairable) { Detail = "The largest packet this connection sends (its MTU) is under 1280 bytes. IPv6 and many VPNs don't work with that." },
                new ExpectClause("any", "", ProbeVerdict.Repairable) { Detail = "The largest packet this connection sends (its MTU) can be changed. Only do that if large pages or a VPN hang, and ask your VPN or internet provider for the right number." }
            ])) { Name = "Interface MTU" })
        {
            Symptoms = ["network.mtu-black-hole"],
            Options =
            [
                new RecipeOption("interface", "Exact interface alias") { Pattern = WindowsNetAdapterPrimitives.AdapterNamePattern },
                new RecipeOption("family", "IPv6 or IPv4") { Pattern = "IPv6|IPv4", Default = "IPv6", Required = false },
                new RecipeOption("mtu", "MTU in bytes, 1280 through 9000") { Pattern = "12[8-9][0-9]|1[3-9][0-9]{2}|[2-8][0-9]{3}|9000", Default = "1500", Required = false }
            ],
            Action = new ActionSpec("netip.mtu-set", new Dictionary<string, string> { ["name"] = "${interface}", ["family"] = "${family}", ["mtu"] = "${mtu}" })
                { Timeout = TimeSpan.FromSeconds(30), Effects = "Changes the size of the largest packet (MTU) that this connection sends, now and after every restart. With a wrong number, pages and downloads can hang." },
            Verify = new ProbeSpec("netip.mtu", new Dictionary<string, string> { ["name"] = "${interface}", ["family"] = "${family}" }, ExpectSpec.ClearWhenEquals("${mtu}", ProbeVerdict.Attention)) { Name = "Interface MTU" },
            Risk = RecipeRisk.Persistent,
            RequiresElevation = true,
            RequiresExplicitOptions = true,
            Limitations = "KillerBench can't tell whether the number fits your network. It can't undo the change by itself, but it writes down the number that was set before."
        },
        new RecipeDefinition("devices.problem-devices", 1, "Devices with a problem", "Devices",
            "Whether Windows reports a problem with a connected device",
            new ProbeSpec("pnp.problem-devices", None, new ExpectSpec(
            [
                new ExpectClause("equals", "0", ProbeVerdict.Clear),
                new ExpectClause("any", "", ProbeVerdict.Attention) { Detail = "Windows reports a problem with at least one device. Restarting the device loads its driver again and often helps. If the problem stays, install the driver from the maker of the device." }
            ])) { Name = "Problem devices" })
        {
            Symptoms = ["devices.problem-code"],
            Limitations = "Devices that are hidden or not connected aren't on the list."
        },
        new RecipeDefinition("devices.restart-device", 1, "Restart a device", "Devices",
            "Windows reports no problem with the device",
            new ProbeSpec("pnp.device-status", new Dictionary<string, string> { ["instance"] = "${instance}" }, new ExpectSpec(
            [
                new ExpectClause("equals", "OK", ProbeVerdict.Clear),
                new ExpectClause("any", "", ProbeVerdict.Repairable) { Detail = "Windows reports a problem with this device. A restart of the device loads its driver again." }
            ])) { Name = "Device status" })
        {
            Symptoms = ["devices.problem-code"],
            Options = [new RecipeOption("instance", "Exact device instance id") { Pattern = WindowsDeviceStatusProbe.InstancePattern }],
            Action = new ActionSpec("pnp.restart-device", new Dictionary<string, string> { ["instance"] = "${instance}" })
                { Timeout = TimeSpan.FromSeconds(60), Effects = "Turns the device you choose off and on again. It is gone for a moment, and Windows may ask for a restart.\nCommand: pnputil /restart-device" },
            Verify = new ProbeSpec("pnp.device-status", new Dictionary<string, string> { ["instance"] = "${instance}" }, ExpectSpec.ClearWhenEquals("OK", ProbeVerdict.Attention)) { Name = "Device status" },
            Risk = RecipeRisk.Reversible,
            RequiresElevation = true,
            RequiresExplicitOptions = true,
            MayRequireRestart = true,
            Limitations = "Save your work first and choose carefully: the screen goes dark while a graphics card restarts, and open files can be lost when a drive does."
        },
        new RecipeDefinition("storage.unlettered-volumes", 1, "Drives without a drive letter", "Storage",
            "Whether every drive with files on it has a letter",
            new ProbeSpec("volume.unlettered", None, new ExpectSpec(
            [
                new ExpectClause("equals", "0", ProbeVerdict.Clear),
                new ExpectClause("any", "", ProbeVerdict.Attention) { Detail = "A drive has no drive letter, so File Explorer doesn't show it. Give it one, and it appears." }
            ])) { Name = "Unlettered volumes" })
        {
            Symptoms = ["storage.usb-drive-not-mounting"],
            Limitations = "Parts of a disk that Windows hides on purpose, such as the recovery partition, aren't on the list. Neither is a disk that was never formatted."
        },
        new RecipeDefinition("storage.assign-letter", 1, "Assign a drive letter", "Storage",
            "The drive has the letter you chose",
            new ProbeSpec("volume.partition-letter", SelectedPartition, new ExpectSpec(
            [
                new ExpectClause("equals", "none", ProbeVerdict.Repairable) { Detail = "This drive has no drive letter, so File Explorer doesn't show it. Somebody may have hidden it on purpose." },
                new ExpectClause("any", "", ProbeVerdict.Clear) { Detail = "This drive already has a letter." }
            ])) { Name = "Selected partition letter" })
        {
            Symptoms = ["storage.usb-drive-not-mounting"],
            Options =
            [
                new RecipeOption("disk", "Disk number from the unlettered volumes evidence") { Pattern = "[0-9]{1,3}" },
                new RecipeOption("partition", "Partition number from the unlettered volumes evidence") { Pattern = "[0-9]{1,3}" },
                new RecipeOption("fingerprint", "Partition fingerprint from the unlettered volumes evidence") { Pattern = "[0-9A-F]{12}" },
                new RecipeOption("letter", "Free drive letter D through Z, uppercase") { Pattern = "[D-Z]" }
            ],
            Action = new ActionSpec("volume.assign-letter", new Dictionary<string, string> { ["disk"] = "${disk}", ["partition"] = "${partition}", ["fingerprint"] = "${fingerprint}", ["letter"] = "${letter}" })
                { Timeout = TimeSpan.FromSeconds(30), Effects = "Gives the drive you choose a letter, so that it appears in File Explorer. Your files on it stay as they are. Right before the change KillerBench checks that it is still the same drive, and it never takes a letter that is in use.\nCommand: Set-Partition -NewDriveLetter" },
            Verify = new ProbeSpec("volume.partition-letter", SelectedPartition, new ExpectSpec(
            [
                new ExpectClause("equals", "${letter}", ProbeVerdict.Clear) { Detail = "The drive has the letter you chose." },
                new ExpectClause("any", "", ProbeVerdict.Attention) { Detail = "The drive doesn't have the letter you chose." }
            ])) { Name = "Selected partition letter" },
            Risk = RecipeRisk.Reversible,
            RequiresElevation = true,
            RequiresExplicitOptions = true,
            Limitations = "Only the drive you choose is changed. KillerBench doesn't check whether its files can be opened."
        },
        new RecipeDefinition("apps.package-reregister", 1, "Set up a Store app again", "Applications",
            "Windows reports no fault with the app",
            new ProbeSpec("appx.status", new Dictionary<string, string> { ["package"] = "${package}" }, new ExpectSpec(
            [
                new ExpectClause("equals", "Ok", ProbeVerdict.Repairable) { Detail = "Windows reports no fault with this app. If it still doesn't open, setting it up again can help." },
                new ExpectClause("any", "", ProbeVerdict.Repairable) { Detail = "Windows reports a fault with this app. Setting it up again from the files that are already here can repair it." }
            ])) { Name = "Package status" })
        {
            Symptoms = ["store.package-corrupt"],
            Options = [new RecipeOption("package", "Exact package full name from Get-AppxPackage") { Pattern = WindowsAppxStatusProbe.FullNamePattern }],
            Action = new ActionSpec("appx.reregister", new Dictionary<string, string> { ["package"] = "${package}" })
                { Timeout = TimeSpan.FromMinutes(2), Effects = "Windows sets the app you choose up again for your account, from the files that are already on this computer. Nothing is downloaded or replaced.\nCommand: Add-AppxPackage -Register AppxManifest.xml" },
            Verify = new ProbeSpec("appx.status", new Dictionary<string, string> { ["package"] = "${package}" }, ExpectSpec.ClearWhenEquals("Ok", ProbeVerdict.Attention)) { Name = "Package status" },
            Risk = RecipeRisk.Persistent,
            RequiresExplicitOptions = true,
            Limitations = "This only applies to your account. If the app's files are damaged, it has to be installed again from the Store. Open the app afterward to see whether it works."
        },
        new RecipeDefinition("power.wake-timers", 1, "What can wake the computer", "Power",
            "Whether something is set to wake the computer",
            new ProbeSpec("powercfg.wake-timers", None, new ExpectSpec(
            [
                new ExpectClause("equals", "0", ProbeVerdict.Clear),
                new ExpectClause("any", "", ProbeVerdict.Attention) { Detail = "Something is set to wake the computer from sleep, and that drains the battery. The technical details name it. Usually it is a scheduled task or Windows Update." }
            ])) { Name = "Wake timers" })
        {
            Symptoms = ["power.battery-drains"],
            RequiresElevation = true,
            Limitations = "Other things can drain the battery too. The battery report of Windows shows more.\nCommand: powercfg /batteryreport"
        }
    ]);
}
