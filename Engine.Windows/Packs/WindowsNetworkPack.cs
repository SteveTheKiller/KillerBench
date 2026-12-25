using KillerBench.Engine.Core;

namespace KillerBench.Engine.Windows.Packs;

/// <summary>Network adapter recipes that go beyond service state.</summary>
public static class WindowsNetworkPack
{
    public const string PackId = "windows.network";

    private static readonly RecipeOption AdapterOption = new("adapter", "Exact adapter name as Network Connections shows it") { Pattern = WindowsNetAdapterPrimitives.AdapterNamePattern };
    private static readonly Dictionary<string, string> AdapterTarget = new() { ["name"] = "${adapter}" };

    public static RecipePack Build() => new(RecipePack.CurrentSchemaVersion, PackId, 1, WindowsPrimitiveLibrary.Platform, "Windows network adapters",
    [
        new RecipeDefinition("network.disabled-adapters", 1, "Network adapters that are turned off", "Network",
            "Whether each network adapter is turned on, not whether it connects",
            new ProbeSpec("netadapter.disabled-physical", new Dictionary<string, string>(), new ExpectSpec(
            [
                new ExpectClause("equals", "0", ProbeVerdict.Clear),
                new ExpectClause("any", "", ProbeVerdict.Attention) { Detail = "At least one network adapter is turned off. Somebody may have done that on purpose. If not, turn it on again here or in Network Connections." }
            ])) { Name = "Physical adapters" })
        {
            Symptoms = ["network.adapter-missing"],
            Limitations = "An adapter can be turned off on purpose, so KillerBench only turns one on when you choose it."
        },
        new RecipeDefinition("network.adapter-enable", 1, "Turn on a network adapter", "Network",
            "The adapter is turned on",
            new ProbeSpec("netadapter.admin-status", AdapterTarget, new ExpectSpec(
            [
                new ExpectClause("equals", "Up", ProbeVerdict.Clear),
                new ExpectClause("equals", "Down", ProbeVerdict.Repairable),
                new ExpectClause("any", "", ProbeVerdict.Unknown)
            ])) { Name = "Adapter status" })
        {
            Symptoms = ["network.adapter-missing"],
            Options = [AdapterOption],
            Action = new ActionSpec("netadapter.enable", AdapterTarget) { Timeout = TimeSpan.FromSeconds(30), Effects = "Turns on the network adapter you choose. If it is already on, nothing happens.\nCommand: Enable-NetAdapter" },
            Verify = new ProbeSpec("netadapter.admin-status", AdapterTarget, ExpectSpec.ClearWhenEquals("Up", ProbeVerdict.Attention)) { Name = "Adapter status" },
            Risk = RecipeRisk.Reversible,
            RequiresElevation = true,
            RequiresExplicitOptions = true,
            Limitations = "KillerBench only checks that the adapter is on. Whether it connects can also depend on its driver, the cable or the Wi-Fi network."
        },
        new RecipeDefinition("network.wifi-power-saving", 1, "Stop Wi-Fi from saving power", "Network",
            "Windows keeps the adapter powered",
            new ProbeSpec("netadapter.power-saving", AdapterTarget, new ExpectSpec(
            [
                new ExpectClause("equals", "Disabled", ProbeVerdict.Clear),
                new ExpectClause("equals", "Enabled", ProbeVerdict.Repairable),
                new ExpectClause("equals", "Unsupported", ProbeVerdict.Information),
                new ExpectClause("any", "", ProbeVerdict.Unknown)
            ])) { Name = "Adapter power saving" })
        {
            Symptoms = ["network.wifi-drops"],
            Options = [AdapterOption with { Default = "Wi-Fi", Required = false }],
            Action = new ActionSpec("netadapter.power-saving-disable", AdapterTarget)
                { Timeout = TimeSpan.FromSeconds(30), Effects = "Windows no longer turns this adapter off to save power. The battery of a laptop may last a little less long.\nSetting: AllowComputerToTurnOffDevice is set to Disabled" },
            Risk = RecipeRisk.Persistent,
            RequiresElevation = true,
            RequiresExplicitOptions = true,
            Limitations = "Wi-Fi can also drop because of the driver, the router or the distance to it, and KillerBench doesn't check those."
        },
        new RecipeDefinition("network.winhttp-proxy-reset", 1, "Reset the proxy of Windows services", "Network",
            "Windows services connect without a proxy server",
            new ProbeSpec("winhttp.proxy", new Dictionary<string, string>(), new ExpectSpec(
            [
                new ExpectClause("equals", "Direct", ProbeVerdict.Clear),
                new ExpectClause("equals", "Proxy", ProbeVerdict.Repairable) { Detail = "Windows services go through a proxy server that is set for the whole computer. A company or school may have set it on purpose, so only remove it if you know that it's wrong. Write down its name from the technical details first, because you need it to set it again with netsh winhttp set proxy." },
                new ExpectClause("any", "", ProbeVerdict.Unknown)
            ])) { Name = "WinHTTP proxy" })
        {
            Symptoms = ["network.proxy-wrong"],
            Action = new ActionSpec("winhttp.proxy-reset", new Dictionary<string, string>())
                { Timeout = TimeSpan.FromSeconds(30), Effects = "Windows services, such as Windows Update, connect directly instead of through a proxy server. In a network that needs the proxy, they can't connect anymore. The proxy settings of your browser and your account stay as they are.\nCommand: netsh winhttp reset proxy" },
            Verify = new ProbeSpec("winhttp.proxy", new Dictionary<string, string>(), ExpectSpec.ClearWhenEquals("Direct", ProbeVerdict.Attention)) { Name = "WinHTTP proxy" },
            Risk = RecipeRisk.Persistent,
            RequiresElevation = true,
            RequiresExplicitOptions = true,
            Limitations = "KillerBench can't undo this by itself, but it writes down which proxy server was set before."
        }
    ]);
}
