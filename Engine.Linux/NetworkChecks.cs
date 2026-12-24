using System.Globalization;
using System.Text.Json;

namespace KillerBench.Engine.Linux;

/// <summary>Network and clock.</summary>
internal static class NetworkChecks
{
    private const string Area = "Network and clock";
    /// <summary>A name that is set aside for tests, so a lookup tells nobody anything.</summary>
    private const string TestName = "example.com";
    private const double JustStartedSeconds = 300;

    public static IReadOnlyList<LinuxCheck> All { get; } =
    [
        new("network.connection", Area, "Connection", ConnectionAsync),
        new("network.radio", Area, "Wi-Fi and Bluetooth", RadioAsync),
        new("network.names", Area, "Name lookup", NameLookupAsync),
        new("network.host-name", Area, "Computer name", ComputerNameAsync),
        new("network.clock", Area, "Clock", ClockAsync),
        new("network.firewall", Area, "Firewall", FirewallAsync)
    ];

    internal static async Task<PrimitiveResult> ConnectionAsync(ILinuxSystem system, CancellationToken token)
    {
        using var adapters = JsonDocument.Parse((await system.RunAsync(new("ip", "-j", "addr"), token).ConfigureAwait(false)).Output);
        var ways = await WaysOutAsync(system, token).ConfigureAwait(false);
        if (ways.Count == 0)
        {
            var found = new Evidence();
            // Only adapters with hardware behind them. Containers and virtual machines bring many others.
            foreach (var adapter in adapters.RootElement.EnumerateArray().Where(adapter => system.Exists("/sys/class/net/" + Name(adapter) + "/device")))
                found.Found(Name(adapter), $"{Exact(Name(adapter))}: {Why(adapter)}");
            return found.Count == 0 ? Evidence.Bad($"This computer has no network adapter that works.", $"Look at the check for drivers. A USB network adapter helps until then.")
                : found.Result($"", names => $"This computer isn't connected to a network. {names}.", $"Check the cable, or choose a wireless network. Then restart the router.");
        }
        var (device, router) = ways[0];
        if (router is not null && !await AnswersAsync(system, router, token).ConfigureAwait(false))
            return Evidence.Bad($"{Exact(device)} is connected, but the router doesn't answer.", $"Restart the router. If other devices work, disconnect this computer from the network and connect it again.");
        if (await WantsSignInAsync(system, token).ConfigureAwait(false)) return Evidence.Bad($"{Exact(device)} is connected, but the network wants you to sign in first.", $"Open any page in your browser. The sign-in page of the network appears.");
        return router is null ? Evidence.Good($"{Exact(device)} is connected.") : Evidence.Good($"{Exact(device)} is connected, and the router is there.");

        static string Name(JsonElement adapter) => adapter.GetProperty("ifname").GetString() ?? "";
        static Phrase Why(JsonElement adapter)
        {
            string[] flags = [.. adapter.GetProperty("flags").EnumerateArray().Select(flag => flag.GetString() ?? "")];
            if (!flags.Contains("UP")) return $"switched off";
            if (!flags.Contains("LOWER_UP")) return $"no cable and no wireless network";
            // Addresses that start with 169.254 or fe80 are what an adapter gives itself when nobody answers.
            bool own = adapter.GetProperty("addr_info").EnumerateArray().Select(address => address.GetProperty("local").GetString() ?? "")
                .All(address => address.StartsWith("169.254.", StringComparison.Ordinal) || address.StartsWith("fe80", StringComparison.OrdinalIgnoreCase));
            return own ? (Phrase)$"got no address from the router" : (Phrase)$"knows no router";
        }
    }

    // Everything else that NetworkManager says is left to the other checks, because it doesn't have to manage this adapter.
    internal static async Task<bool> WantsSignInAsync(ILinuxSystem system, CancellationToken token) =>
        system.HasTool("nmcli") && (await system.RunAsync(new("nmcli", "-t", "-f", "CONNECTIVITY", "general") { Expected = [] }, token).ConfigureAwait(false)).Output.Trim() == "portal";

    internal static async Task<IReadOnlyList<(string Device, string? Router)>> WaysOutAsync(ILinuxSystem system, CancellationToken token)
    {
        var ways = new List<(string, string?)>();
        foreach (string[] family in new[] { Array.Empty<string>(), ["-6"] })
        {
            string text = (await system.RunAsync(new("ip", ["-j", .. family, "route", "show", "default"]), token).ConfigureAwait(false)).Output;
            // Older versions say nothing at all where newer ones give an empty list.
            if (string.IsNullOrWhiteSpace(text)) continue;
            using var routes = JsonDocument.Parse(text);
            foreach (var route in routes.RootElement.EnumerateArray())
                if (route.TryGetProperty("dev", out var device)) ways.Add((device.GetString() ?? "", family.Length == 0 && route.TryGetProperty("gateway", out var router) ? router.GetString() : null));
        }
        return ways;
    }

    private static async Task<bool> AnswersAsync(ILinuxSystem system, string router, CancellationToken token)
    {
        // One ping can get lost. Nine take eight seconds, and that is how long the kernel needs to find out by itself that a router is gone.
        foreach (string count in new[] { "1", "9" })
            if ((await system.RunAsync(new("ping", "-c", count, "-W", "2", router) { Expected = [0, 1] }, token).ConfigureAwait(false)).ExitCode == 0) return true;
        // Some routers ignore a ping on purpose. They still have to say where they are, or nothing would work.
        string text = (await system.RunAsync(new("ip", "-j", "neigh", "show", "to", router), token).ConfigureAwait(false)).Output;
        using var neighbors = JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "[]" : text);
        string[] states = [.. neighbors.RootElement.EnumerateArray().SelectMany(neighbor => neighbor.GetProperty("state").EnumerateArray()).Select(state => state.GetString() ?? "")];
        if (states.Any(state => state is "REACHABLE" or "PERMANENT")) return true;
        if (states.All(state => state is "FAILED" or "INCOMPLETE")) return false;
        throw new IncompleteException($"The router doesn't answer a ping, and the kernel hasn't found out yet whether it is still there. Check again in a few seconds.");
    }

    private static async Task<PrimitiveResult> RadioAsync(ILinuxSystem system, CancellationToken token)
    {
        var radios = Radios(system);
        if (radios.Count == 0) return Evidence.Absent($"This computer has no Wi-Fi and no Bluetooth, or their driver is missing.");
        var off = radios.Where(radio => radio.Soft || radio.Hard).ToArray();
        if (off.Length == 0) return Evidence.Good($"Nothing is switched off.");
        string[] kinds = [.. off.Select(radio => radio.Kind).Distinct(StringComparer.Ordinal)];
        bool hard = off.Any(radio => radio.Hard);
        Phrase says = kinds is [var one, var other]
            ? hard ? (Phrase)$"{Exact(one)} and {Exact(other)} is switched off by a switch or key on the computer, or in its firmware settings." : (Phrase)$"{Exact(one)} and {Exact(other)} is switched off by a setting."
            : hard ? (Phrase)$"{Exact(kinds[0])} is switched off by a switch or key on the computer, or in its firmware settings." : (Phrase)$"{Exact(kinds[0])} is switched off by a setting.";
        Phrase next = hard ? (Phrase)$"Look for a switch on the case or an airplane key. A command can't change this." : (Phrase)$"Turn airplane mode off, or run: {Exact("rfkill unblock " + (off.Length > 1 ? "all" : off[0].Kind == "Wi-Fi" ? "wifi" : "bluetooth"))}";
        // Someone may want it off. It is only a problem when the computer has no other connection.
        return off.Any(radio => radio.Kind == "Wi-Fi") && (await WaysOutAsync(system, token).ConfigureAwait(false)).Count == 0 ? Evidence.Bad(says, next) : Evidence.Info(says, next);
    }

    /// <summary>Every Wi-Fi and Bluetooth radio, and whether a setting (soft) or a real switch (hard) has turned it off.</summary>
    internal static IReadOnlyList<(string Kind, bool Soft, bool Hard)> Radios(ILinuxSystem system)
    {
        return [.. system.List("/sys/class/rfkill").Select(name => "/sys/class/rfkill/" + name + "/")
            .Select(folder => (Kind: Read(folder + "type") switch { "wlan" => "Wi-Fi", "bluetooth" => "Bluetooth", _ => "" }, Soft: Read(folder + "soft") == "1", Hard: Read(folder + "hard") == "1")).Where(radio => radio.Kind.Length > 0)];

        string Read(string file) => system.ReadText(file).Trim();
    }

    internal static async Task<PrimitiveResult> NameLookupAsync(ILinuxSystem system, CancellationToken token)
    {
        const string Settings = "/etc/resolv.conf";
        if (system.LinkTarget(Settings) is not null && !system.Exists(Settings))
            return Evidence.Bad($"{Exact(Settings)} points to a file that doesn't exist, so programs don't know which DNS server to ask.", $"Look at the service that writes it, for example: {Exact("systemctl status systemd-resolved")}");
        // A server that is gone costs up to ten seconds, and there can be three of them.
        var answer = await system.RunAsync(new("getent", "ahosts", TestName) { Expected = [0, 2], Limit = TimeSpan.FromSeconds(45) }, token).ConfigureAwait(false);
        if (answer.ExitCode == 0) return Evidence.Good($"Names on the internet are found.");
        if ((await WaysOutAsync(system, token).ConfigureAwait(false)).Count == 0) return Evidence.Bad($"Names on the internet aren't found, because this computer isn't connected to a network.");
        string[] servers = system.Exists(Settings) ? [.. system.ReadText(Settings).Split('\n').Select(line => line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries)).Where(words => words is ["nameserver", _, ..]).Select(words => words[1])] : [];
        return servers.Length == 0 ? Evidence.Bad($"Names on the internet aren't found, because no DNS server is set.", $"Disconnect from the network and connect again, so that the router names its server.")
            : Evidence.Bad($"Names on the internet aren't found. These DNS servers were asked: {List(servers)}.", $"Restart the router. If other devices work, choose another DNS server in the network settings.");
    }

    // The name itself stays out of the result, because results are passed on.
    private static async Task<PrimitiveResult> ComputerNameAsync(ILinuxSystem system, CancellationToken token)
    {
        string running = system.ReadText("/proc/sys/kernel/hostname").Trim();
        if ((await system.RunAsync(new("getent", "hosts", running) { Expected = [0, 2] }, token).ConfigureAwait(false)).ExitCode == 2)
            return Evidence.Bad($"This computer can't find itself by its own name. That makes sudo and other programs slow or fail.", $"Add a line with {Exact("127.0.1.1")} and the computer's name to {Exact("/etc/hosts")}.");
        string? saved = system.Exists("/etc/hostname") ? system.ReadText("/etc/hostname").Split('\n').Select(line => line.Trim()).FirstOrDefault(line => line.Length > 0 && !line.StartsWith('#')) : null;
        return saved is not null && !string.Equals(saved.Split('.')[0], running.Split('.')[0], StringComparison.OrdinalIgnoreCase) ? Evidence.Info($"The name in {Exact("/etc/hostname")} is another one. The computer takes it over at the next start.")
            : Evidence.Good($"This computer finds itself by its own name.");
    }

    internal static async Task<PrimitiveResult> ClockAsync(ILinuxSystem system, CancellationToken token)
    {
        if (LinuxHost.Kind(system) != HostKind.Computer) return Evidence.Absent($"The clock belongs to the computer that this system runs in.");
        var clock = ServiceChecks.Blocks((await system.RunAsync(new("timedatectl", "show"), token).ConfigureAwait(false)).Output).FirstOrDefault() ?? throw new FormatException("timedatectl show.");
        bool right = clock["NTPSynchronized"] == "yes", on = clock["NTP"] == "yes", can = clock["CanNTP"] == "yes";
        // The kernel goes on calling the clock right for hours after nobody asks a time server any more, so its answer alone proves nothing.
        if (!on && !await OtherTimeServiceAsync(system, token).ConfigureAwait(false))
            return can ? Evidence.Fixable($"Setting the clock automatically is switched off.", $"Switch it on with: {Exact("sudo timedatectl set-ntp true")}")
                : right ? throw new IncompleteException($"The clock is right at the moment, but KillerBench doesn't know what keeps it right.")
                : Evidence.Bad($"No service keeps the clock right.", $"Install one. Its name is systemd-timesyncd or chrony.");
        if (!right) return double.Parse(system.ReadText("/proc/uptime").Split(' ')[0], CultureInfo.InvariantCulture) < JustStartedSeconds
            ? Evidence.Info($"The computer has just started and hasn't asked a time server yet.") : Evidence.Bad($"The clock isn't checked, because no time server answered.", $"Look at the connection and at the check for name lookup first.");
        return clock["LocalRTC"] == "yes" ? Evidence.Info($"The clock is right. The clock on the board runs on local time, which can be wrong by an hour after the change to or from daylight saving time.", $"If Windows isn't on this computer, change it with: {Exact("sudo timedatectl set-local-rtc 0")}")
            : Evidence.Good($"The clock is right and is kept right automatically.");
    }

    // timedatectl knows only the services that registered with it. A person can run another one.
    private static async Task<bool> OtherTimeServiceAsync(ILinuxSystem system, CancellationToken token)
    {
        string[] services = ["chrony.service", "chronyd.service", "ntpsec.service", "ntpd.service", "ntp.service", "ntpd-rs.service", "openntpd.service", "phc2sys.service"];
        var states = ServiceChecks.Blocks((await system.RunAsync(new("systemctl", ["show", .. services, "--property=Id,ActiveState"]), token).ConfigureAwait(false)).Output).ToArray();
        if (states.Length != services.Length) throw new FormatException("systemctl show.");
        return states.Any(service => service["ActiveState"] == "active");
    }

    private static async Task<PrimitiveResult> FirewallAsync(ILinuxSystem system, CancellationToken token)
    {
        var services = ServiceChecks.Blocks((await system.RunAsync(new("systemctl", "show", "firewalld.service", "nftables.service", "--property=Id,ActiveState"), token).ConfigureAwait(false)).Output).ToArray();
        if (services.Length != 2) throw new FormatException("systemctl show.");
        string[] on = [.. services.Where(service => service["ActiveState"] == "active").Select(service => service["Id"].Replace(".service", "", StringComparison.Ordinal))];
        // The service of ufw always runs. Its settings say whether it does anything.
        if (system.Exists("/etc/ufw/ufw.conf") && system.ReadText("/etc/ufw/ufw.conf").Split('\n').Any(line => line.Trim().Equals("ENABLED=yes", StringComparison.OrdinalIgnoreCase))) on = [.. on, "ufw"];
        if (on.Length == 0) return Evidence.Info($"None of the usual firewalls is on (firewalld, ufw, nftables). Behind a home router that is common. On other networks, switch one on.");
        // There are three that can be on.
        return Evidence.Info(on switch
        {
            [var one] => (Phrase)$"The firewall {Exact(one)} is on.",
            [var one, var two] => (Phrase)$"The firewall {Exact(one)} and {Exact(two)} is on.",
            _ => (Phrase)$"The firewall {Exact(on[0])} and {Exact(on[1])} and {Exact(on[2])} is on."
        });
    }
}
