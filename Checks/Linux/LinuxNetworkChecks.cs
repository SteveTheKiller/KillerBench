using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Linux;

/// <summary>Network and clock. The forms of ip, ping, getent, timedatectl and systemctl were recorded on Ubuntu 26.04, Fedora 44 and openSUSE Leap 16.1.
/// The addresses are examples, and the broken states and everything about radios are handwritten.</summary>
internal static class LinuxNetworkChecks
{
    internal static async Task RunAsync()
    {
        await ConnectionAsync();
        await RadioAsync();
        await NameLookupAsync();
        await ComputerNameAsync();
        await ClockAsync();
        await FirewallAsync();
        Console.WriteLine("PASS: Linux network and clock: each check finds its problem and stays incomplete when a part can't be read; recorded and handwritten output only.");
    }

    private const string Addresses = "ip -j addr", Route = "ip -j route show default", Route6 = "ip -j -6 route show default", Ping = "ping -c 1 -W 2 192.0.2.1", Again = "ping -c 9 -W 2 192.0.2.1", Neighbor = "ip -j neigh show to 192.0.2.1";
    private const string Loopback = """{"ifindex":1,"ifname":"lo","flags":["LOOPBACK","UP","LOWER_UP"],"operstate":"UNKNOWN","link_type":"loopback","addr_info":[{"family":"inet","local":"127.0.0.1","prefixlen":8,"scope":"host"}]}""";
    private const string Bridge = """{"ifindex":5,"ifname":"docker0","flags":["NO-CARRIER","BROADCAST","MULTICAST","UP"],"operstate":"DOWN","link_type":"ether","addr_info":[]}""";
    private const string Default = """[{"dst":"default","gateway":"192.0.2.1","dev":"eth0","protocol":"dhcp","flags":[]}]""";

    private static string Adapter(string flags, string address) => """{"ifindex":2,"ifname":"eth0","flags":[""" + flags + """],"operstate":"UP","link_type":"ether","addr_info":[""" + (address.Length == 0 ? "" : """{"family":"inet","local":" """.TrimEnd() + address + """ ","prefixlen":24,"scope":"global"}""".TrimStart()) + "]}";

    private static RecordedLinux Computer(string adapter, string route) => new RecordedLinux().File("/sys/class/net/eth0/device/vendor", "0x8086\n").File("/sys/class/net/lo/type", "772\n").File("/sys/class/net/docker0/type", "1\n")
        .Answer(Addresses, "[" + Loopback + "," + adapter + "," + Bridge + "]").Answer(Route, route).Answer(Route6, "[]");

    private static async Task ConnectionAsync()
    {
        const string Id = "network.connection", Up = "\"BROADCAST\",\"MULTICAST\",\"UP\",\"LOWER_UP\"";
        string fine = Adapter(Up, "192.0.2.17");
        LinuxSample.Is(await LinuxSample.CheckAsync(Computer(fine, Default).Answer(Ping, "1 packets transmitted, 1 received, 0% packet loss, time 0ms\n"), Id), CheckStatus.Healthy, "eth0");
        // Some routers never answer a ping. The kernel knows them anyway.
        RecordedLinux Silent(string neighbor) => Computer(fine, Default).Answer(Ping, "1 packets transmitted, 0 received\n", 1).Answer(Again, "9 packets transmitted, 0 received\n", 1).Answer(Neighbor, neighbor);
        LinuxSample.Is(await LinuxSample.CheckAsync(Silent("""[{"dst":"192.0.2.1","dev":"eth0","lladdr":"00:00:5e:00:53:01","state":["REACHABLE"]}]"""), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Silent("""[{"dst":"192.0.2.1","dev":"eth0","state":["FAILED"]}]"""), Id), CheckStatus.Problem, "router doesn't answer");
        LinuxSample.Is(await LinuxSample.CheckAsync(Silent("[]"), Id), CheckStatus.Problem, "router doesn't answer");
        // The kernel remembers a router that has just died and hasn't asked it again yet. Nobody may call that healthy.
        LinuxSample.Is(await LinuxSample.CheckAsync(Silent("""[{"dst":"192.0.2.1","dev":"eth0","lladdr":"00:00:5e:00:53:01","state":["DELAY"]}]"""), Id), CheckStatus.Incomplete, "router");
        LinuxSample.Is(await LinuxSample.CheckAsync(Computer(fine, Default).Answer(Ping, "1 packets transmitted, 0 received\n", 1).Answer(Again, "9 packets transmitted, 7 received\n"), Id), CheckStatus.Healthy);
        // A VPN has a way out without a router.
        LinuxSample.Is(await LinuxSample.CheckAsync(Computer(fine, """[{"dst":"default","dev":"tun0","scope":"link","flags":[]}]"""), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Computer(Adapter("\"NO-CARRIER\",\"BROADCAST\",\"MULTICAST\",\"UP\"", ""), "[]"), Id), CheckStatus.Problem, "eth0: no cable and no wireless network");
        LinuxSample.Is(await LinuxSample.CheckAsync(Computer(Adapter("\"BROADCAST\",\"MULTICAST\"", ""), "[]"), Id), CheckStatus.Problem, "eth0: switched off");
        LinuxSample.Is(await LinuxSample.CheckAsync(Computer(Adapter(Up, ""), "[]"), Id), CheckStatus.Problem, "eth0: got no address");
        LinuxSample.Is(await LinuxSample.CheckAsync(Computer(Adapter(Up, "169.254.7.8"), "[]"), Id), CheckStatus.Problem, "eth0: got no address");
        LinuxSample.Is(await LinuxSample.CheckAsync(Computer(Adapter(Up, "192.0.2.17"), "[]"), Id), CheckStatus.Problem, "eth0: knows no router");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().File("/sys/class/net/lo/type", "772\n").Answer(Addresses, "[" + Loopback + "]").Answer(Route, "[]").Answer(Route6, "[]"), Id), CheckStatus.Problem, "no network adapter");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().File("/sys/class/net/eth0/device/vendor", ""), Id), CheckStatus.Incomplete, "ip isn't installed");
        // NetworkManager's "limited" only means that it doesn't manage this adapter. "portal" is the sign-in page of a hotel.
        const string Manager = "nmcli -t -f CONNECTIVITY general";
        RecordedLinux Hotel(string says, int exit = 0) => Computer(fine, Default).Answer(Ping, "1 received\n").Answer(Manager, says, exit);
        LinuxSample.Is(await LinuxSample.CheckAsync(Hotel("limited\n"), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Hotel("portal\n"), Id), CheckStatus.Problem, "sign in");
        LinuxSample.Is(await LinuxSample.CheckAsync(Hotel("", 8), Id), CheckStatus.Healthy);
    }

    private static async Task RadioAsync()
    {
        const string Id = "network.radio";
        static RecordedLinux Radio(RecordedLinux computer, int number, string type, int soft, int hard) => computer.File($"/sys/class/rfkill/rfkill{number}/type", type + "\n").File($"/sys/class/rfkill/rfkill{number}/soft", soft + "\n").File($"/sys/class/rfkill/rfkill{number}/hard", hard + "\n");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux(), Id), CheckStatus.NotPresent);
        LinuxSample.Is(await LinuxSample.CheckAsync(Radio(Radio(new RecordedLinux(), 0, "bluetooth", 0, 0), 1, "wlan", 0, 0), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Radio(new RecordedLinux(), 0, "bluetooth", 1, 0), Id), CheckStatus.Information, "Bluetooth");
        // Without another way out, that is why nothing works.
        LinuxSample.Is(await LinuxSample.CheckAsync(Radio(new RecordedLinux().Answer(Route, "[]").Answer(Route6, "[]"), 1, "wlan", 1, 0), Id), CheckStatus.Problem, "Wi-Fi");
        LinuxSample.Is(await LinuxSample.CheckAsync(Radio(new RecordedLinux().Answer(Route, Default).Answer(Route6, "[]"), 1, "wlan", 1, 0), Id), CheckStatus.Information, "Wi-Fi");
        var hard = await LinuxSample.CheckAsync(Radio(new RecordedLinux().Answer(Route, "[]").Answer(Route6, "[]"), 1, "wlan", 0, 1), Id);
        LinuxSample.Is(hard, CheckStatus.Problem, "switch or key");
        LinuxSample.Require(hard.Next?.Contains("rfkill", StringComparison.Ordinal) == false, "A command can't undo a real switch.");
    }

    private static async Task NameLookupAsync()
    {
        const string Id = "network.names", Ask = "getent ahosts example.com", File = "/etc/resolv.conf";
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().File(File, "nameserver 192.0.2.53\n").Answer(Ask, "104.20.23.154   STREAM example.com\n"), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().File(File, "nameserver 192.0.2.53\nnameserver 2001:db8::53\n").Answer(Ask, "", 2).Answer(Route, Default).Answer(Route6, "[]"), Id), CheckStatus.Problem, "192.0.2.53, 2001:db8::53");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().File(File, "# nothing here\n").Answer(Ask, "", 2).Answer(Route, Default).Answer(Route6, "[]"), Id), CheckStatus.Problem, "no DNS server");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().File(File, "nameserver 192.0.2.53\n").Answer(Ask, "", 2).Answer(Route, "[]").Answer(Route6, "[]"), Id), CheckStatus.Problem, "isn't connected");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().LostLink(File, "../run/systemd/resolve/stub-resolv.conf").Answer(Ask, "104.20.23.154   STREAM example.com\n"), Id), CheckStatus.Problem, "/etc/resolv.conf points to a file that doesn't exist");
    }

    private static async Task ComputerNameAsync()
    {
        const string Id = "network.host-name", Running = "/proc/sys/kernel/hostname", Saved = "/etc/hostname", Ask = "getent hosts desk";
        static RecordedLinux Named(string saved) => new RecordedLinux().File(Running, "desk\n").File(Saved, saved);
        LinuxSample.Is(await LinuxSample.CheckAsync(Named("desk\n").Answer(Ask, "127.0.1.1       desk\n"), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Named("desk\n").Answer(Ask, "", 2), Id), CheckStatus.Problem, "can't find itself");
        LinuxSample.Is(await LinuxSample.CheckAsync(Named("# new\ntower\n").Answer(Ask, "127.0.1.1       desk\n"), Id), CheckStatus.Information, "next start");
        LinuxSample.Is(await LinuxSample.CheckAsync(Named("desk.example.net\n").Answer(Ask, "127.0.1.1       desk\n"), Id), CheckStatus.Healthy);
        // Fedora leaves the file out, and the name comes from the network.
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().File(Running, "desk\n").Answer(Ask, "127.0.1.1       desk\n"), Id), CheckStatus.Healthy);
        var report = await LinuxSample.CheckAsync(Named("desk\n").Answer(Ask, "", 2), Id);
        LinuxSample.Require(!(report.Detail + report.Next).Contains("desk", StringComparison.Ordinal), "The computer's name stays out of the report.");
    }

    private static async Task ClockAsync()
    {
        const string Id = "network.clock", Ask = "timedatectl show";
        static string Says(string can, string on, string right, string local = "no") => $"Timezone=America/Los_Angeles\nLocalRTC={local}\nCanNTP={can}\nNTP={on}\nNTPSynchronized={right}\nTimeUSec=Wed 2026-12-23 09:44:33 PST\nRTCTimeUSec=Wed 2026-12-23 17:44:34 UTC\n";
        static RecordedLinux Up(double seconds) => new RecordedLinux().File("/proc/uptime", seconds + " 1.0\n");
        LinuxSample.Is(await LinuxSample.CheckAsync(Up(9000).Answer(Ask, Says("yes", "yes", "yes")), Id), CheckStatus.Healthy);
        // WSL and containers have the clock of the computer they run in.
        LinuxSample.Is(await LinuxSample.CheckAsync(Up(9000).File("/proc/sys/kernel/osrelease", "6.18.4.1-microsoft-standard-WSL2\n").Answer(Ask, Says("no", "no", "yes")), Id), CheckStatus.NotPresent);
        LinuxSample.Is(await LinuxSample.CheckAsync(Up(9000).File("/run/systemd/container", "podman").Answer(Ask, Says("yes", "no", "yes")), Id), CheckStatus.NotPresent);
        const string Others = "systemctl show chrony.service chronyd.service ntpsec.service ntpd.service ntp.service ntpd-rs.service openntpd.service phc2sys.service --property=Id,ActiveState";
        static string Runs(string? name) => string.Join("\n", new[] { "chrony", "chronyd", "ntpsec", "ntpd", "ntp", "ntpd-rs", "openntpd", "phc2sys" }.Select(service => $"Id={service}.service\nActiveState={(service == name ? "active" : "inactive")}\n"));
        LinuxSample.Is(await LinuxSample.CheckAsync(Up(9000).Answer(Ask, Says("yes", "no", "no")).Answer(Others, Runs(null)), Id), CheckStatus.Problem, "switched off");
        // Recorded on Fedora: the kernel calls the clock right for hours after the last time server was asked.
        LinuxSample.Is(await LinuxSample.CheckAsync(Up(9000).Answer(Ask, Says("yes", "no", "yes")).Answer(Others, Runs(null)), Id), CheckStatus.Problem, "switched off");
        LinuxSample.Is(await LinuxSample.CheckAsync(Up(9000).Answer(Ask, Says("yes", "no", "yes")).Answer(Others, Runs("ntpsec")), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Up(9000).Answer(Ask, Says("no", "no", "no")).Answer(Others, Runs(null)), Id), CheckStatus.Problem, "No service");
        LinuxSample.Is(await LinuxSample.CheckAsync(Up(9000).Answer(Ask, Says("no", "no", "yes")).Answer(Others, Runs(null)), Id), CheckStatus.Incomplete, "what keeps it right");
        LinuxSample.Is(await LinuxSample.CheckAsync(Up(9000).Answer(Ask, Says("yes", "no", "yes")), Id), CheckStatus.Incomplete);
        LinuxSample.Is(await LinuxSample.CheckAsync(Up(9000).Answer(Ask, Says("yes", "yes", "no")), Id), CheckStatus.Problem, "no time server");
        LinuxSample.Is(await LinuxSample.CheckAsync(Up(60).Answer(Ask, Says("yes", "yes", "no")), Id), CheckStatus.Information, "just started");
        LinuxSample.Is(await LinuxSample.CheckAsync(Up(9000).Answer(Ask, Says("yes", "yes", "yes", "yes")), Id), CheckStatus.Information, "local time");
        LinuxSample.Is(await LinuxSample.CheckAsync(Up(9000).Answer(Ask, "", 1, "Failed to query server: Connection timed out"), Id), CheckStatus.Incomplete);
    }

    private static async Task FirewallAsync()
    {
        const string Id = "network.firewall", Ask = "systemctl show firewalld.service nftables.service --property=Id,ActiveState";
        static string Says(string firewalld, string nftables) => $"Id=firewalld.service\nActiveState={firewalld}\n\nId=nftables.service\nActiveState={nftables}\n";
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Answer(Ask, Says("active", "inactive")), Id), CheckStatus.Information, "firewalld is on");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Answer(Ask, Says("inactive", "active")), Id), CheckStatus.Information, "nftables is on");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Answer(Ask, Says("inactive", "inactive")).File("/etc/ufw/ufw.conf", "# comment\nENABLED=yes\nLOGLEVEL=low\n"), Id), CheckStatus.Information, "ufw is on");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Answer(Ask, Says("inactive", "inactive")).File("/etc/ufw/ufw.conf", "ENABLED=no\n"), Id), CheckStatus.Information, "None of the usual firewalls is on");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux(), Id), CheckStatus.Incomplete);
    }
}
