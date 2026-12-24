using KillerBench.Engine.Core;

namespace KillerBench.Engine.Windows.Packs;

/// <summary>Declarative recipes over registry, BCD and shell primitives. Each recipe states exactly what it observes, changes and proves.</summary>
public static class WindowsSettingsPack
{
    public const string PackId = "windows.settings";

    private const string Fips = @"SYSTEM\CurrentControlSet\Control\Lsa\FIPSAlgorithmPolicy";

    private static Dictionary<string, string> Registry(string hive, string key, string name) => new() { ["hive"] = hive, ["key"] = key, ["name"] = name };

    public static RecipePack Build() => new(RecipePack.CurrentSchemaVersion, PackId, 1, WindowsPrimitiveLibrary.Platform, "Windows settings and boot state",
    [
        new RecipeDefinition("power.fast-startup-disable", 1, "Disable Fast Startup", "Power",
            "Fast Startup is turned off",
            new ProbeSpec("registry.value", Registry("HKLM", @"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled"), new ExpectSpec(
            [
                new ExpectClause("equals", "0", ProbeVerdict.Clear) { Detail = "Fast Startup is off, so Windows starts fresh after every shutdown." },
                new ExpectClause("equals", "1", ProbeVerdict.Repairable) { Detail = "Fast Startup is on. Windows then keeps part of itself from before the shutdown, and a fault can come back with it until you choose Restart." },
                new ExpectClause("absent", "", ProbeVerdict.Information) { Detail = "Fast Startup was never set here, so Windows uses it whenever hibernation is available." },
                new ExpectClause("any", "", ProbeVerdict.Unknown)
            ])) { Name = "Fast Startup setting" })
        {
            Symptoms = ["boot.fast-startup-corruption"],
            Action = new ActionSpec("registry.set-dword", new Dictionary<string, string>(Registry("HKLM", @"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled")) { ["value"] = "0" })
                { Timeout = TimeSpan.FromSeconds(10), Effects = "Turns off Fast Startup, so Windows shuts down completely and starts fresh. Starting can take a little longer. Sleep and hibernation stay as they are.\nSetting: HiberbootEnabled is set to 0" },
            Risk = RecipeRisk.Persistent,
            RequiresElevation = true,
            RequiresExplicitOptions = true,
            Limitations = "It counts from the next shutdown on. KillerBench checks the setting, not how the computer starts.",
            Rollback = new ActionSpec("registry.set-dword", new Dictionary<string, string>(Registry("HKLM", @"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled")) { ["value"] = "1" })
                { Timeout = TimeSpan.FromSeconds(10), Effects = "Turns Fast Startup on again." }
        },
        new RecipeDefinition("boot.safeboot-clear", 1, "Clear a stuck Safe Mode boot flag", "Windows",
            "Windows is no longer set to start in Safe Mode",
            new ProbeSpec("bcd.safeboot", new Dictionary<string, string>(), new ExpectSpec(
            [
                new ExpectClause("absent", "", ProbeVerdict.Clear) { Detail = "Windows is set to start normally." },
                new ExpectClause("matches", "^(Minimal|Network|DsRepair)$", ProbeVerdict.Repairable) { Detail = "Windows is set to start in Safe Mode every time." },
                new ExpectClause("any", "", ProbeVerdict.Unknown)
            ])) { Name = "Safe Mode boot flag" })
        {
            Symptoms = ["boot.safe-mode-stuck"],
            Action = new ActionSpec("bcd.safeboot-clear", new Dictionary<string, string>()) { Timeout = TimeSpan.FromSeconds(15), Effects = "Windows starts normally again from the next restart on. Nothing else about starting up changes.\nCommand: bcdedit /deletevalue {current} safeboot" },
            Risk = RecipeRisk.Persistent,
            RequiresElevation = true,
            MayRequireRestart = true,
            Limitations = "If Windows starts in Safe Mode again, the box Safe boot is still ticked in System Configuration (msconfig), on the tab Boot. Clear it there."
        },
        new RecipeDefinition("profile.temporary-detect", 1, "Detect a temporary-profile registry backup entry", "Applications",
            "Whether Windows has set an account's own profile aside",
            new ProbeSpec("registry.subkeys", new Dictionary<string, string> { ["hive"] = "HKLM", ["key"] = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList" }, new ExpectSpec(
            [
                new ExpectClause("contains", ".bak", ProbeVerdict.Attention) { Detail = "Windows couldn't load an account's own profile and gave it a temporary one. The entry for the real one is still in the registry, under ProfileList, with .bak at the end of its name. Your files are most likely still there, so don't delete anything." },
                new ExpectClause("present", "", ProbeVerdict.Clear) { Detail = "No account's own profile was set aside." },
                new ExpectClause("any", "", ProbeVerdict.Unknown)
            ])) { Name = "ProfileList backup entries" })
        {
            Symptoms = ["profile.temporary"],
            Limitations = "KillerBench only looks for that entry. It doesn't check whether the profile's folder or files are damaged, and it doesn't rename anything."
        },
        new RecipeDefinition("shell.explorer-start", 1, "Start the Windows shell when it is not running", "Windows",
            "Windows Explorer is running",
            new ProbeSpec("process.running", new Dictionary<string, string> { ["name"] = "explorer", ["scope"] = "current-session" }, new ExpectSpec(
            [
                new ExpectClause("equals", "Running", ProbeVerdict.Clear) { Detail = "Windows Explorer, which shows the desktop and the taskbar, is running." },
                new ExpectClause("equals", "NotRunning", ProbeVerdict.Repairable) { Detail = "Windows Explorer isn't running. That is why the desktop and the taskbar are missing." },
                new ExpectClause("any", "", ProbeVerdict.Unknown)
            ])) { Name = "Explorer process" })
        {
            Symptoms = ["display.black-screen-after-login"],
            Action = new ActionSpec("explorer.start", new Dictionary<string, string>()) { Timeout = TimeSpan.FromSeconds(15), Effects = "Starts Windows Explorer, which shows the desktop and the taskbar. No program is closed.\nCommand: explorer.exe" },
            Risk = RecipeRisk.Reversible,
            Limitations = "KillerBench only sees whether Windows Explorer runs, not whether it is frozen. If it is frozen, restart it instead."
        },
        new RecipeDefinition("security.fips-policy-enable", 1, "Enable the FIPS algorithm policy", "Security",
            "The FIPS policy is turned on",
            new ProbeSpec("registry.value", Registry("HKLM", Fips, "Enabled"), new ExpectSpec(
            [
                new ExpectClause("equals", "1", ProbeVerdict.Clear) { Detail = "The FIPS policy is on." },
                new ExpectClause("equals", "0", ProbeVerdict.Repairable) { Detail = "The FIPS policy is off, which is normal. Turn it on only if a rule at work asks for it, for example for BitLocker with a PIN or password. Some programs stop working with it." },
                new ExpectClause("absent", "", ProbeVerdict.Repairable) { Detail = "The FIPS policy was never set, so it is off, which is normal. Turn it on only if a rule at work asks for it, for example for BitLocker with a PIN or password. Some programs stop working with it." },
                new ExpectClause("any", "", ProbeVerdict.Unknown)
            ])) { Name = "FIPS algorithm policy" })
        {
            Symptoms = ["security.fips-required"],
            Preconditions =
            [
                new ProbeSpec("registry.value", Registry("HKLM", Fips, "MDMEnabled"), new ExpectSpec(
                [
                    new ExpectClause("absent", "", ProbeVerdict.Clear),
                    new ExpectClause("equals", "0", ProbeVerdict.Clear),
                    new ExpectClause("any", "", ProbeVerdict.Attention) { Detail = "Your organization manages the FIPS policy on this computer, so it has to be changed there." }
                ])) { Name = "FIPS policy management" }
            ],
            Action = new ActionSpec("registry.set-dword", new Dictionary<string, string>(Registry("HKLM", Fips, "Enabled")) { ["value"] = "1" })
                { Timeout = TimeSpan.FromSeconds(10), Effects = "Windows and programs may then only use encryption that is approved by the U.S. standard FIPS. Some programs and older connections may stop working. If you need a BitLocker PIN that follows the rule, create it after this.\nSetting: FIPSAlgorithmPolicy, Enabled is set to 1" },
            Verify = new ProbeSpec("registry.value", Registry("HKLM", Fips, "Enabled"), ExpectSpec.ClearWhenEquals("1", ProbeVerdict.Attention)) { Name = "FIPS algorithm policy" },
            Rollback = new ActionSpec("registry.set-dword", new Dictionary<string, string>(Registry("HKLM", Fips, "Enabled")) { ["value"] = "0" })
                { Timeout = TimeSpan.FromSeconds(10), Effects = "Turns the FIPS policy off again." },
            Risk = RecipeRisk.Persistent,
            RequiresElevation = true,
            RequiresExplicitOptions = true,
            MayRequireRestart = true,
            Limitations = "Programs follow it only after they have been started again. KillerBench checks the setting, and your organization's rules can turn it off again."
        },
        new RecipeDefinition("security.tpm-initialize", 1, "Prepare the TPM", "Security",
            "The TPM is ready",
            new ProbeSpec("tpm.status", new Dictionary<string, string>(), new ExpectSpec(
            [
                new ExpectClause("equals", "Ready", ProbeVerdict.Clear),
                new ExpectClause("equals", "NotReady", ProbeVerdict.Repairable) { Detail = "This computer has a security chip (TPM), but it isn't ready. BitLocker needs it. Windows can usually prepare it without deleting the keys on it." },
                new ExpectClause("equals", "Absent", ProbeVerdict.Information) { Detail = "Windows sees no security chip (TPM). If this computer has one, turn it on in the firmware settings (BIOS or UEFI)." },
                new ExpectClause("any", "", ProbeVerdict.Unknown)
            ])) { Name = "TPM readiness" })
        {
            Symptoms = ["security.tpm-not-ready"],
            Action = new ActionSpec("tpm.initialize", new Dictionary<string, string>())
                { Timeout = TimeSpan.FromMinutes(2), Effects = "Windows prepares the security chip (TPM) that BitLocker and Windows Hello use. No keys on it are deleted. If it can only be prepared by clearing it, or by pressing a key while the computer starts, KillerBench tells you and changes nothing.\nCommand: Initialize-Tpm" },
            Verify = new ProbeSpec("tpm.status", new Dictionary<string, string>(), ExpectSpec.ClearWhenEquals("Ready", ProbeVerdict.Attention)) { Name = "TPM readiness" },
            Risk = RecipeRisk.Persistent,
            RequiresElevation = true,
            RequiresExplicitOptions = true,
            MayRequireRestart = true,
            Limitations = "KillerBench never clears a TPM. If Windows asks for a restart, the chip can only be checked after it. Whether BitLocker and Windows Hello work with it isn't checked."
        }
    ]);
}
