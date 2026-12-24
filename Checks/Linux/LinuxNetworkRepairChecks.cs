using System.IO;
using KillerBench.Engine.Core.Recipes;
using KillerBench.Engine.Linux;

/// <summary>The repairs of the network. The answers are handwritten in the form that the checks were recorded in.</summary>
internal static class LinuxNetworkRepairChecks
{
    private const string Lookup = "getent ahosts example.com", Route = "ip -j route show default", Route6 = "ip -j -6 route show default", Settings = "/etc/resolv.conf";
    private const string Resolved = "systemctl show --property=ActiveState -- systemd-resolved.service", Stub = "/run/systemd/resolve/stub-resolv.conf";
    private const string Found = "93.184.215.14   STREAM example.com\n";

    internal static async Task RunAsync(string scratch)
    {
        await CacheAsync(scratch);
        await LinkAsync(scratch);
        await ReconnectAsync(scratch);
        await RadioAsync(scratch);
        Console.WriteLine("PASS: the Linux network repairs act only on what they are made for, never cut off someone who is connected from outside, and count only when the network works again; handwritten answers only.");
    }

    private static async Task CacheAsync(string scratch)
    {
        const string Id = "network.dns-cache", Flush = "resolvectl flush-caches";
        await using var desk = new RepairSample(scratch, Id);
        var root = Silent(root: true).Change(Flush, computer => computer.Answer(Lookup, Found));
        await desk.RepairedAsync(Silent(), root, Flush);
        await desk.UnprovenAsync(Silent(), Silent(root: true).Change(Flush, _ => { }), "aren't found");
        LinuxSample.Require((await LinuxSample.CheckAsync(Silent(), "network.names")).Repairs is [Id], "The check names the repair.");
        await desk.NothingAsync(Silent().Answer(Lookup, Found), RecipeRunOutcome.Clear, "Where names are found, there is nothing to do.");
        await desk.NothingAsync(Silent().Answer(Route, "[]"), RecipeRunOutcome.NeedsAttention, "Without a network the cache isn't the cause.");
        await desk.NothingAsync(Silent().Answer(Resolved, "ActiveState=inactive\n"), RecipeRunOutcome.NeedsAttention, "Where another program looks names up, this cache isn't used.");
        await desk.NothingAsync(Silent().File(Settings, "nameserver 192.168.1.1\n").Gone(Stub), RecipeRunOutcome.NeedsAttention, "Where programs ask the router directly, this cache isn't used.");
    }

    private static async Task LinkAsync(string scratch)
    {
        const string Id = "network.dns-link", Put = "ln --symbolic --no-target-directory --backup=simple --suffix=.killerbench-old -- ../run/systemd/resolve/stub-resolv.conf " + Settings;
        RecordedLinux Lost(bool root = false) => Silent(root).Gone(Settings).LostLink(Settings, "/run/NetworkManager/resolv.conf");
        void Leads(RecordedLinux computer) => computer.Gone(Settings).Link(Settings, "../run/systemd/resolve/stub-resolv.conf").File(Settings, "nameserver 127.0.0.53\n");
        void Works(RecordedLinux computer) { Leads(computer); computer.Answer(Lookup, Found); }
        await using var desk = new RepairSample(scratch, Id);
        await desk.RepairedAsync(Lost(), Lost(root: true).Change(Put, Works), Put);
        LinuxSample.Require((await LinuxSample.CheckAsync(Lost(), "network.names")).Repairs is [Id], "The check names this repair and not the cache.");
        LinuxSample.Require(LinuxRepairs.Find(Id)!.Undo!(Lost(), "")!.Contains("/etc/resolv.conf.killerbench-old", StringComparison.Ordinal), "The old link can be put back.");
        // The file is missing altogether. Then there is nothing to put back.
        RecordedLinux Missing(bool root = false) => Silent(root).Gone(Settings);
        await desk.RepairedAsync(Missing(), Missing(root: true).Change(Put, Works), Put);
        LinuxSample.Require(LinuxRepairs.Find(Id)!.Undo!(Missing(), "") is null, "Without an old link, no way back is promised.");
        // The link is right again, but no name is found. The link isn't the proof.
        await desk.UnprovenAsync(Lost(), Lost(root: true).Change(Put, Leads), "aren't found");
        await desk.NothingAsync(Silent(), RecipeRunOutcome.Clear, "A link that leads somewhere is left alone.");
        await desk.NothingAsync(Lost().Answer(Resolved, "ActiveState=inactive\n"), RecipeRunOutcome.NeedsAttention, "Without the service behind it, the link would lead nowhere.");
        await desk.NothingAsync(Lost().Gone(Stub), RecipeRunOutcome.NeedsAttention, "Without the service's file, the link would lead nowhere.");
    }

    private static async Task ReconnectAsync(string scratch)
    {
        const string Id = "network.reconnect", Devices = "nmcli --terse --fields DEVICE,TYPE,STATE device", Sessions = "loginctl list-sessions --no-legend --no-pager", Adapters = "ip -j addr";
        // nmcli takes "--" for the name of an adapter and fails. Seen on Debian 13.
        const string All = "systemctl restart NetworkManager.service", One = "nmcli --wait 30 device connect enp1s0";
        const string Way = """[{"dst":"default","gateway":"192.168.1.1","dev":"enp1s0"}]""", Ping = "ping -c 1 -W 2 192.168.1.1", Reach = "nmcli -t -f CONNECTIVITY general";
        const string Cable = """[{"ifname":"enp1s0","flags":["UP","LOWER_UP"],"addr_info":[]}]""";
        RecordedLinux Cut(bool root = false) => Silent(root).Answer(Reach, "none\n").Answer(Route, "[]").Answer(Adapters, Cable).File("/sys/class/net/enp1s0/device/vendor", "").Answer(Devices, "-x:ethernet:disconnected\nenp1s0:ethernet:disconnected\nwlp2s0:wifi:unavailable\ndocker0:bridge:unmanaged\nlo:loopback:connected (externally)\n")
            .Answer(Sessions, "     2 1000 person seat0 1500 user tty2 no -\n").Answer("loginctl show-session --property=Remote,State -- 2", "Remote=no\nState=active\n");
        void Connects(RecordedLinux computer) => computer.AfterWaiting(2, later => later.Answer(Route, Way).Answer(Ping, "").Answer(Reach, "full\n"));
        void Works(RecordedLinux computer) { Connects(computer); computer.AfterWaiting(4, later => later.Answer(Lookup, Found)); }

        await using var desk = new RepairSample(scratch, Id, "what");
        var preview = await desk.LookAsync(Cut());
        LinuxSample.Require(preview.Choices is [{ Value: "NetworkManager" }, { Value: "enp1s0" }], "The service and each adapter that could be connected can be picked: " + string.Join(", ", (preview.Choices ?? []).Select(item => item.Value)) + preview.Detail);
        LinuxSample.Require((await LinuxSample.CheckAsync(Cut(), "network.connection")).Repairs is [Id], "The check names the repair.");
        await desk.RepairedAsync(Cut(), Cut(root: true).Change(One, Works), One, "enp1s0");
        await desk.RepairedAsync(Cut(), Cut(root: true).Change(All, Works), All, "NetworkManager");
        // Connected, but the names still aren't found.
        await desk.UnprovenAsync(Cut(), Cut(root: true).Change(One, Connects), "aren't found", "enp1s0");
        await desk.UnprovenAsync(Cut(), Cut(root: true).Change(One, _ => { }), "isn't connected", "enp1s0");
        // Someone works on this computer from another one. The repair would cut them off, so root looks for that by itself.
        RecordedLinux Visited(bool root = false) => Cut(root).Answer(Sessions, "     2 1000 person seat0 1500 user tty2 no -\n    14 1000 person - 2500 user pts/0 no -\n").Answer("loginctl show-session --property=Remote,State -- 2 14", "Remote=no\nState=active\n\nRemote=yes\nState=active\n");
        await desk.NothingAsync(Visited(), RecipeRunOutcome.NeedsAttention, "Nobody is cut off.");
        var late = Visited(root: true).Change(One, _ => { });
        var answer = await desk.RepairAsync(Cut(), late, "enp1s0");
        LinuxSample.Require(answer.Repair is { Outcome: not RecipeRunOutcome.Repaired, Uncertain: false } && !late.Asked.Contains(One), "Nor when they came in after the confirmation: " + answer.Text + answer.Repair?.Detail);
        await desk.NothingAsync(Cut().Fail(Sessions, "loginctl said nothing."), RecipeRunOutcome.Unknown, "Not knowing isn't enough.");
        await desk.NothingAsync(Silent().Answer(Adapters, Cable).Answer(Ping, "").Answer(Reach, "full\n"), RecipeRunOutcome.Clear, "A connection that works is left alone.");
        await desk.NothingAsync(Silent().Answer(Adapters, Cable).Answer(Ping, "").Answer(Reach, "portal\n"), RecipeRunOutcome.NeedsAttention, "A sign-in page doesn't go away by connecting again.");
        await desk.NothingAsync(Cut().Answer(Devices, "", 8, "Error: NetworkManager is not running."), RecipeRunOutcome.NeedsAttention, "A network that something else manages is left alone.");
    }

    private static async Task RadioAsync(string scratch)
    {
        const string Id = "network.radio-on", Wireless = "rfkill unblock wifi";
        static RecordedLinux Radio(RecordedLinux computer, int number, string kind, bool soft, bool hard) => computer.File($"/sys/class/rfkill/rfkill{number}/type", kind + "\n").File($"/sys/class/rfkill/rfkill{number}/soft", soft ? "1\n" : "0\n").File($"/sys/class/rfkill/rfkill{number}/hard", hard ? "1\n" : "0\n");
        RecordedLinux Off(bool root = false) => Radio(Radio(Radio(Silent(root), 0, "wlan", true, false), 1, "wlan", true, false), 2, "bluetooth", true, true).Tool("rfkill");

        await using var desk = new RepairSample(scratch, Id, "what");
        var preview = await desk.LookAsync(Off());
        LinuxSample.Require(preview.Choices is [{ Value: "wifi", Label: "Wi-Fi" }], "What a key on the computer switched off can't be picked: " + preview.Detail);
        // The check only notes it, because someone may want it off. It still says how to change it.
        LinuxSample.Require((await LinuxSample.CheckAsync(Off(), "network.radio")).Repairs is [Id], "The check names the repair.");
        await desk.RepairedAsync(Off(), Off(root: true).Change(Wireless, computer => Radio(Radio(computer, 0, "wlan", false, false), 1, "wlan", false, false)), Wireless, "wifi");
        await desk.UnprovenAsync(Off(), Off(root: true).Change(Wireless, computer => Radio(computer, 0, "wlan", false, false)), "still switched off", "wifi");
        await desk.NothingAsync(Radio(Silent(), 0, "wlan", false, false).Tool("rfkill"), RecipeRunOutcome.Clear, "What is on stays as it is.");
        await desk.NothingAsync(Radio(Silent(), 0, "wlan", true, true).Tool("rfkill"), RecipeRunOutcome.NeedsAttention, "A real switch can't be moved from here.");
        await desk.NothingAsync(Radio(Silent(), 0, "wlan", true, false), RecipeRunOutcome.Unknown, "Without the tool nothing is offered.");
    }

    /// <summary>A connected computer that finds no names, with systemd-resolved behind its settings.</summary>
    private static RecordedLinux Silent(bool root = false) => new RecordedLinux { IsRoot = root, UserId = root ? 0u : 1000u, Home = root ? "/root" : "/home/person" }
        .File("/etc/os-release", LinuxRepairChecks.Trixie).Answer(Lookup, "", 2).Answer(Route, """[{"dst":"default","gateway":"192.168.1.1","dev":"enp1s0"}]""").Answer(Route6, "[]")
        .File(Stub, "nameserver 127.0.0.53\n").File(Settings, "nameserver 127.0.0.53\n").Answer(Resolved, "ActiveState=active\n").Tool("resolvectl");
}
