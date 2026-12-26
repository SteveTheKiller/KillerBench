namespace KillerBench.Engine.Linux;

/// <summary>Repairs of the network. The clock has a file of its own.</summary>
internal static class NetworkRepairs
{
    private const string Settings = "/etc/resolv.conf", OldSettings = Settings + ".killerbench-old", Stub = "run/systemd/resolve/stub-resolv.conf";
    private const string Service = "NetworkManager";
    private const TestedSystems Machines = TestedSystems.Debian13 | TestedSystems.Ubuntu2604;
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(2);

    internal static IReadOnlyList<LinuxRepair> All { get; } =
    [
        new("network.dns-link", "network.names", "Put the DNS settings link back", "Links " + Settings + " to the DNS service that is running. A VPN program may have changed it on purpose.",
            "a name on the internet is found", PackageRepairs.Everywhere,
            new(LinkAsync, (_, _) => new("ln", "--symbolic", "--no-target-directory", "--backup=simple", "--suffix=.killerbench-old", "--", "../" + Stub, Settings), NamesAsync))
        {
            InContainers = true,
            Undo = (system, _) => system.LinkTarget(Settings) is null ? null : "sudo mv --no-target-directory " + OldSettings + " " + Settings,
            // The b keeps what was there before, with a ~ behind its name.
            ByHand = (_, _) => "sudo ln -sTb ../" + Stub + " " + Settings
        },
        new("network.dns-cache", "network.names", "Clear the DNS cache", "Forgets all looked-up names. Each one is asked for again when it is needed.",
            "a name on the internet is found", PackageRepairs.Everywhere, new(CacheAsync, (_, _) => new("resolvectl", "flush-caches"), NamesAsync)) { InContainers = true, ByHand = (_, _) => "sudo resolvectl flush-caches" },
        new("network.reconnect", "network.connection", "Reconnect the network", "Connects the adapter that you pick again, or all of them. The connection is gone for a few seconds. No settings change.",
            "the router answers and a name on the internet is found", Machines,
            // nmcli doesn't know "--". No name on the list can be taken for an option, because none may start with a dash.
            new(ConnectionAsync, (_, what) => what == Service ? new("systemctl", "restart", "NetworkManager.service") : new("nmcli", "--wait", "30", "device", "connect", what), ConnectedAsync))
        {
            Choice = new("what", "The name of the network adapter, or " + Service + " for all of them", @"[A-Za-z0-9_][A-Za-z0-9_.-]{0,14}"),
            ByHand = (_, what) => what == Service ? "sudo systemctl restart " + Service : "sudo nmcli device connect " + ShellText.Quote(what),
            Patience = TimeSpan.FromMinutes(10)
        },
        new("network.radio-on", "network.radio", "Turn Wi-Fi or Bluetooth back on", "Clears the switch in the software. It can't move a real switch or key on the computer.",
            "the kernel reports it as switched on", Machines, new(RadioAsync, (_, what) => new("rfkill", "unblock", what), RadioOnAsync))
        {
            Choice = new("what", "wifi or bluetooth", "wifi|bluetooth"),
            Undo = (_, what) => "sudo rfkill block " + what,
            ByHand = (_, what) => "sudo rfkill unblock " + what
        }
    ];

    private static async Task<PrimitiveResult> LinkAsync(ILinuxSystem system, CancellationToken token)
    {
        if (system.Exists(Settings)) return Evidence.Good($"{Exact(Settings)} leads to a file that is there.");
        return system.Exists("/" + Stub) && await ResolvedRunsAsync(system, token).ConfigureAwait(false)
            ? Evidence.Fixable($"{Exact(Settings)} is missing or points to a file that doesn't exist, and the DNS service systemd-resolved is running.")
            : Evidence.Bad($"{Exact(Settings)} is missing or points to a file that doesn't exist. The DNS service systemd-resolved isn't running, so something else has to write it.");
    }

    // Only when programs really ask this service. Otherwise its cache has nothing to do with it.
    private static async Task<PrimitiveResult> CacheAsync(ILinuxSystem system, CancellationToken token)
    {
        var names = await NetworkChecks.NameLookupAsync(system, token).ConfigureAwait(false);
        if (names.Value != Evidence.Problem || !system.HasTool("resolvectl") || !system.Exists(Settings) || !system.ReadText(Settings).Contains("nameserver 127.0.0.5", StringComparison.Ordinal)) return names;
        if ((await NetworkChecks.WaysOutAsync(system, token).ConfigureAwait(false)).Count == 0 || !await ResolvedRunsAsync(system, token).ConfigureAwait(false)) return names;
        return Evidence.Fixable(Phrase.From(names.Detail ?? ""));
    }

    private static async Task<bool> ResolvedRunsAsync(ILinuxSystem system, CancellationToken token) =>
        (await system.RunAsync(new("systemctl", "show", "--property=ActiveState", "--", "systemd-resolved.service"), token).ConfigureAwait(false)).Output.Trim() == "ActiveState=active";

    private static async Task<PrimitiveResult> NamesAsync(ILinuxSystem system, string nothing, CancellationToken token)
    {
        var names = await NetworkChecks.NameLookupAsync(system, token).ConfigureAwait(false);
        for (int look = 1; look < 5 && names.Value != Evidence.Healthy; look++)
        {
            await system.WaitAsync(Pause, token).ConfigureAwait(false);
            names = await NetworkChecks.NameLookupAsync(system, token).ConfigureAwait(false);
        }
        return names;
    }

    private static async Task<PrimitiveResult> ConnectionAsync(ILinuxSystem system, CancellationToken token)
    {
        var connection = await NetworkChecks.ConnectionAsync(system, token).ConfigureAwait(false);
        if (connection.Value != Evidence.Problem || !system.HasTool("nmcli") || await NetworkChecks.WantsSignInAsync(system, token).ConfigureAwait(false)) return connection;
        // Without a running NetworkManager, another program takes care of the network.
        var devices = await system.RunAsync(new("nmcli", "--terse", "--fields", "DEVICE,TYPE,STATE", "device") { Expected = [0, 8] }, token).ConfigureAwait(false);
        string[] names = [.. devices.Lines.Select(line => line.Split(':')).Where(words => words is [_, "ethernet" or "wifi", var state] && state is not ("unavailable" or "unmanaged")).Select(words => words[0])];
        if (devices.ExitCode == 8 || names.Length == 0) return connection;
        Phrase said = Phrase.From(connection.Detail ?? "");
        if (await SomeoneIsConnectedAsync(system, token).ConfigureAwait(false)) return Evidence.Bad(Sentences(said, $"Someone uses this computer from another one, and connecting again would cut them off."));
        return Evidence.Fixable(said, [new(Service, (Phrase)$"All adapters") { Detail = (Phrase)$"Restarts the service {Exact(Service)}." }, .. names.Select(name => new ProbeChoice(name, name))]);
    }

    private static async Task<bool> SomeoneIsConnectedAsync(ILinuxSystem system, CancellationToken token)
    {
        string[] sessions = [.. (await system.RunAsync(new("loginctl", "list-sessions", "--no-legend", "--no-pager"), token).ConfigureAwait(false)).Lines.Select(line => line.Split(' ')[0])];
        if (sessions.Length == 0) return false;
        string about = (await system.RunAsync(new("loginctl", ["show-session", "--property=Remote,State", "--", .. sessions]), token).ConfigureAwait(false)).Output;
        return ServiceChecks.Blocks(about).Any(session => session["Remote"] == "yes" && session["State"] != "closing");
    }

    private static async Task<PrimitiveResult> ConnectedAsync(ILinuxSystem system, string what, CancellationToken token)
    {
        PrimitiveResult last = Evidence.Bad($"This computer isn't connected yet.");
        for (int look = 0; look < 15; look++)
        {
            // While an adapter connects, some of the questions have no answer yet.
            try
            {
                last = await NetworkChecks.ConnectionAsync(system, token).ConfigureAwait(false);
                if (last.Value == Evidence.Healthy) last = await NetworkChecks.NameLookupAsync(system, token).ConfigureAwait(false);
                if (last.Value == Evidence.Healthy) return last;
            }
            catch (IncompleteException error) { last = PrimitiveResult.Unavailable(error.Message); }
            await system.WaitAsync(Pause, token).ConfigureAwait(false);
        }
        return last;
    }

    private static Task<PrimitiveResult> RadioAsync(ILinuxSystem system, CancellationToken token)
    {
        var radios = NetworkChecks.Radios(system);
        // One that a key has switched off stays off, whatever the software says.
        ProbeChoice[] off = [.. radios.Where(radio => radio.Soft && !radio.Hard).Select(radio => radio.Kind).Distinct(StringComparer.Ordinal).Select(kind => new ProbeChoice(kind == "Wi-Fi" ? "wifi" : "bluetooth", kind))];
        if (off.Length == 0) return Task.FromResult(radios.Any(radio => radio.Hard) ? Evidence.Bad($"It is switched off by a switch or key on the computer, or in its firmware settings.") : Evidence.Good($"Nothing is switched off by the software."));
        if (!system.HasTool("rfkill")) throw IncompleteException.Missing("rfkill");
        Phrase says = off is [var one, var other] ? (Phrase)$"Switched off by a setting: {Exact(one.Label)} and {Exact(other.Label)}." : (Phrase)$"Switched off by a setting: {Exact(off[0].Label)}.";
        return Task.FromResult(Evidence.Fixable(says, off));
    }

    private static async Task<PrimitiveResult> RadioOnAsync(ILinuxSystem system, string what, CancellationToken token)
    {
        string kind = what == "wifi" ? "Wi-Fi" : "Bluetooth";
        for (int look = 0; ; look++)
        {
            if (!NetworkChecks.Radios(system).Any(radio => radio.Kind == kind && radio.Soft)) return Evidence.Good($"{Exact(kind)} is switched on.");
            if (look == 5) return Evidence.Bad($"{Exact(kind)} is still switched off. Another program may switch it off again.");
            await system.WaitAsync(Pause, token).ConfigureAwait(false);
        }
    }
}
