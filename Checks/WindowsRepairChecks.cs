using System.Globalization;
using KillerBench.Engine.Core.Checks;

/// <summary>The repairs that have a page of their own: what each one looks at, what it can be pointed at, and that it only changes what a person confirmed.</summary>
internal static class WindowsRepairChecks
{
    private const string Partitions = "2|1|931.5|NTFS|0A1B2C3D4E5F\n3|2|14.9|exFAT|AABBCCDDEEFF";

    internal static async Task RunAsync()
    {
        Places();
        await LooksOnly().ConfigureAwait(false);
        await WhatThereIs().ConfigureAwait(false);
        await ExactlyThatOne().ConfigureAwait(false);
        await Refusals().ConfigureAwait(false);
        await AfterARestart().ConfigureAwait(false);
        await Stopped().ConfigureAwait(false);
        Lists();
        Demo();
        Console.WriteLine("PASS: 17 repairs have a place and a page; they look first, name what they can be pointed at, and change only what was confirmed.");
    }

    // Every repair of the packs can be reached in the window: through a check, or on a page of its own.
    private static void Places()
    {
        using var bench = new FakeDesk();
        string[] alone = [.. bench.Desk.Packs.SelectMany(pack => pack.Recipes).Where(recipe => recipe.Action is not null && WindowsBench.HomeOf(recipe.Id) is null).Select(recipe => recipe.Id).Order(StringComparer.Ordinal)];
        Same("the repairs without a check have a page", string.Join(",", alone), string.Join(",", WindowsRepairs.All.Order(StringComparer.Ordinal)));
        Same("there are 17 of them", "17", alone.Length.ToString(CultureInfo.InvariantCulture));
        foreach (string id in WindowsRepairs.All)
        {
            Require(WindowsBench.List.Find(id)?.Title == bench.Desk.Recipe(id)?.Title, id + " is on the list with its own name.");
            Require(RecipeCatalog.All.All(recipe => recipe.Id != id), id + " stays out of the full scan and out of Fix.");
        }
        Same("the place of the drive letter", "Storage", WindowsBench.List.AreaOf("storage.assign-letter").Id);
        Same("the repairs of an area", "devices.restart-device,printing.spool-clear", string.Join(",", WindowsBench.Repairs("Devices")));
    }

    private static async Task LooksOnly()
    {
        foreach (string id in WindowsRepairs.All)
        {
            using var bench = new FakeDesk { Elevated = true };
            var look = await WindowsRepairs.LookAsync(id, bench.Desk).ConfigureAwait(false);
            Require(look.Outcome is RecipeRunOutcome.Unknown or RecipeRunOutcome.Blocked && look.Targets.Count == 0 && look.Scan.Checks.Count > 0 && look.Scan.Checks.All(row => row.Status == CheckStatus.Incomplete && row.Detail.Length > 0),
                id + ": what can't be read is never fine and never offered: " + look.Outcome + " " + string.Join(";", look.Scan.Checks.Select(row => row.Status + " " + row.Detail)));
            Require(bench.Changed.Count == 0 && bench.Desk.Store.ListOpen().Count == 0 && !look.Changed, id + ": looking changes nothing.");
        }
        using var stuck = new FakeDesk((_, _) => FakeDesk.Says("Minimal", "safeboot Minimal")) { Elevated = true };
        var found = await WindowsRepairs.LookAsync("boot.safeboot-clear", stuck.Desk).ConfigureAwait(false);
        Same("a repair without a target", "RepairAvailable Problem Windows is set to start in Safe Mode every time.", found.Outcome + " " + Rows(found));
        using var fine = new FakeDesk((_, _) => FakeDesk.Says("Direct", "Direct access (no proxy server).")) { Elevated = true };
        Same("nothing to repair", "Clear", (await WindowsRepairs.LookAsync("network.winhttp-proxy-reset", fine.Desk).ConfigureAwait(false)).Outcome.ToString());
    }

    private static async Task WhatThereIs()
    {
        await List("network.adapter-enable", [("netadapter.disabled-physical", "Ethernet|Up|Up\nWi-Fi|Disabled|Down")],
            "Healthy Ethernet: The adapter is on. | Problem Wi-Fi: The adapter is turned off.", "Wi-Fi {adapter=Wi-Fi}").ConfigureAwait(false);
        await List("network.adapter-enable", [("netadapter.disabled-physical", "이더넷|Up|Up\nБеспроводная сеть|Disabled|Down")],
            "Healthy 이더넷: The adapter is on. | Problem Беспроводная сеть: The adapter is turned off.", "Беспроводная сеть {adapter=Беспроводная сеть}").ConfigureAwait(false);
        await List("network.wifi-power-saving", [("list.wireless", "WLAN|Enabled|Intel Wi-Fi 6E\nWi-Fi 2|Unreadable|USB adapter")],
            "Problem WLAN: Windows may turn this adapter off to save power, and then the connection drops after a pause or after sleep. | Incomplete Wi-Fi 2: The power saving of this adapter couldn't be read.", "WLAN {adapter=WLAN}").ConfigureAwait(false);
        await List("network.wifi-power-saving", [("list.wireless", "")], "Information Stop Wi-Fi from saving power: This computer has no wireless adapter that is switched on.", "").ConfigureAwait(false);
        await List("network.mtu-set", [("list.interfaces", "Ethernet|IPv4|1500\nOffice VPN|IPv6|1200")],
            "Information Ethernet, IPv4: The MTU is 1500 bytes. | Problem Office VPN, IPv6: The MTU is 1200 bytes. IPv6 and many VPNs need at least 1280.",
            // What has a fault can be picked first.
            "Office VPN, IPv6 {family=IPv6,interface=Office VPN}; Ethernet, IPv4 {family=IPv4,interface=Ethernet}").ConfigureAwait(false);
        await List("devices.restart-device", [("pnp.problem-devices", @"USB\VID_1234&PID_5678\ABC|USB|Error|USB scanner" + "\n" + @"ROOT\BAD NAME\0|System|Degraded|")],
            @"Problem USB scanner: Windows reports: Error. USB\VID_1234&PID_5678\ABC | Problem ROOT\BAD NAME\0: Windows reports: Degraded. ROOT\BAD NAME\0", @"USB scanner {instance=USB\VID_1234&PID_5678\ABC}").ConfigureAwait(false);
        await List("devices.restart-device", [("pnp.problem-devices", "")], "Healthy Restart a device: No device reports a problem.", "").ConfigureAwait(false);
        await List("storage.assign-letter", [("volume.unlettered", Partitions), ("list.free-letters", "G\nH")],
            "Problem Disk 2, partition 1: 931.5 GB, NTFS, no drive letter. | Problem Disk 3, partition 2: 14.9 GB, exFAT, no drive letter.",
            "Disk 2, partition 1 {disk=2,fingerprint=0A1B2C3D4E5F,partition=1}; Disk 3, partition 2 {disk=3,fingerprint=AABBCCDDEEFF,partition=2}").ConfigureAwait(false);
        await List("apps.foxit-auto-update-off", [("registry.subkeys", "Foxit PDF Editor 12.0;Foxit PDF Reader;Updater"), ("registry.value HKCU,Software\\Foxit Software\\Foxit PDF Editor 12.0\\plugins\\Updater,UpdateMode", "2"), ("registry.value", "0")],
            "Problem Foxit PDF Editor 12.0: Foxit downloads and installs updates by itself. If you turn that off, security updates stop too, until somebody updates Foxit by hand. | Healthy Foxit PDF Reader: Foxit doesn't download or install updates by itself in your account.",
            "Foxit PDF Editor 12.0 {product=Foxit PDF Editor 12.0}").ConfigureAwait(false);

        // A long list would bury the one line that matters. What is fine can still be picked, because an app that won't start can look fine to Windows.
        string apps = string.Join("\n", Enumerable.Range(1, 30).Select(i => $"App{i}|App{i}_1.0.0.0_x64__abc|" + (i == 7 ? "NeedsRemediation" : "Ok")));
        using var store = Answers([("list.packages", apps)]);
        var look = await WindowsRepairs.LookAsync("apps.package-reregister", store.Desk).ConfigureAwait(false);
        Same("only the app with a fault is a row", "Problem App7: Windows reports: NeedsRemediation.", Rows(look, titles: true));
        Same("but every app can be picked", "30 App7", look.Targets.Count + " " + look.Targets[0].Label);
        using var well = Answers([("list.packages", apps.Replace("NeedsRemediation", "Ok", StringComparison.Ordinal))]);
        look = await WindowsRepairs.LookAsync("apps.package-reregister", well.Desk).ConfigureAwait(false);
        Same("no app with a fault", "RepairAvailable Healthy None of the 30 reports a fault. One that doesn't work can still be picked.", look.Outcome + " " + Rows(look));
    }

    private static async Task ExactlyThatOne()
    {
        using var bench = new FakeDesk { Elevated = true };
        bool lettered = false;
        bench.Answer = (probe, _) => probe switch
        {
            "volume.unlettered" => FakeDesk.Says("2", Partitions),
            "list.free-letters" => FakeDesk.Says("2", "G\nH"),
            "volume.partition-letter" => FakeDesk.Says(lettered ? "H" : "none", ""),
            _ => null
        };
        bench.Change = (_, _) => { lettered = true; return new ActionResult(true, true, "Assigned"); };
        var look = await WindowsRepairs.LookAsync("storage.assign-letter", bench.Desk).ConfigureAwait(false);
        Same("what else has to be chosen", "letter G,H G", string.Join(" ", look.Inputs.Select(input => input.Option + " " + string.Join(",", input.Choices) + " " + input.Default)));
        var done = await WindowsRepairs.FixAsync("storage.assign-letter", bench.Desk, look.Targets[1], new Dictionary<string, string> { ["letter"] = "H" }).ConfigureAwait(false);
        Same("only the partition that was picked gets the letter", "volume.assign-letter 3,AABBCCDDEEFF,H,2", string.Join(";", bench.Changed));
        Require(done is { Outcome: RecipeRunOutcome.Repaired, Changed: true } && done.Scan.Checks is [{ Title: "Disk 3, partition 2", Status: CheckStatus.Healthy }] && bench.Desk.Store.ListOpen().Count == 0, "It is proven afterwards: " + done.Outcome + " " + Rows(done));

        using var mtu = Answers([("list.interfaces", "Ethernet|IPv4|1500"), ("netip.mtu", "1500")]);
        look = await WindowsRepairs.LookAsync("network.mtu-set", mtu.Desk).ConfigureAwait(false);
        Same("a number with its usual value", "mtu  1500", string.Join(" ", look.Inputs.Select(input => input.Option + " " + string.Join(",", input.Choices) + " " + input.Default)));
        var wrong = await WindowsRepairs.FixAsync("network.mtu-set", mtu.Desk, look.Targets[0], new Dictionary<string, string> { ["mtu"] = "99999" }).ConfigureAwait(false);
        Require(wrong is { Outcome: RecipeRunOutcome.Blocked, Changed: false } && mtu.Changed.Count == 0, "A number that can't be right changes nothing: " + Rows(wrong));

        // The command cleared the spooler and then said it couldn't. Nobody knows, and it says so.
        using var unsure = new FakeDesk((_, _) => FakeDesk.Says("3", "3 files")) { Elevated = true, Change = (_, _) => new ActionResult(true, false, "", "The spooler did not start again.") };
        var open = await WindowsRepairs.FixAsync("printing.spool-clear", unsure.Desk).ConfigureAwait(false);
        Require(open is { Outcome: RecipeRunOutcome.Unknown, Changed: true } && open.Scan.Checks[0].Status == CheckStatus.Incomplete && unsure.Desk.Store.ListOpen().Count == 1, "An unproven repair stays open: " + Rows(open));
        foreach (var again in new[] { await WindowsRepairs.LookAsync("printing.spool-clear", unsure.Desk).ConfigureAwait(false), await WindowsRepairs.FixAsync("printing.spool-clear", unsure.Desk).ConfigureAwait(false) })
            Require(again is { OpenBefore: true, Changed: false } && Rows(again) == "Incomplete It was started before, and nothing has confirmed how it ended. Nothing was changed now." && unsure.Changed.Count == 1, "It doesn't run again, and says why: " + Rows(again));

        // Somebody stopped it while it was changing something. That is no earlier try, and nobody can say that nothing was changed.
        using var stop = new CancellationTokenSource();
        using var halfway = new FakeDesk((_, _) => FakeDesk.Says("3", "3 files")) { Elevated = true, Change = (_, _) => { stop.Cancel(); throw new OperationCanceledException(stop.Token); } };
        var stopped = await WindowsRepairs.FixAsync("printing.spool-clear", halfway.Desk, token: stop.Token).ConfigureAwait(false);
        Require(stopped is { Outcome: RecipeRunOutcome.Canceled, OpenBefore: false, Changed: true } && !Rows(stopped).Contains("Nothing was changed", StringComparison.Ordinal) && halfway.Desk.Store.ListOpen().Count == 1, "A repair that was stopped halfway may have changed something: " + stopped.OpenBefore + " " + stopped.Changed + " " + Rows(stopped));
    }

    private static async Task Refusals()
    {
        using var plain = new FakeDesk((_, _) => FakeDesk.Says("Minimal", "safeboot Minimal"));
        var blocked = await WindowsRepairs.FixAsync("boot.safeboot-clear", plain.Desk).ConfigureAwait(false);
        Require(blocked.Outcome == RecipeRunOutcome.Blocked && plain.Changed.Count == 0, "A repair for administrators doesn't run without those rights.");

        foreach (string id in new[] { "shell.quick-access-reset", "apps.foxit-auto-update-off", "apps.package-reregister", "shell.explorer-start", "shell.explorer-restart" })
        {
            using var other = new FakeDesk((_, _) => FakeDesk.Says("1", "1 file")) { Elevated = true, OtherAccount = true };
            Require(WindowsRepairs.MustStartNormally(id, other.Desk), id + " belongs to the person who is signed in.");
            Require((await WindowsRepairs.LookAsync(id, other.Desk).ConfigureAwait(false)).Outcome == RecipeRunOutcome.Blocked && (await WindowsRepairs.FixAsync(id, other.Desk).ConfigureAwait(false)).Outcome == RecipeRunOutcome.Blocked &&
                other.Seen.Count == 0 && other.Changed.Count == 0, id + ": another account's things are neither read nor changed.");
        }
        using var self = new FakeDesk { Elevated = true };
        Require(!WindowsRepairs.MustStartNormally("shell.quick-access-reset", self.Desk) && WindowsRepairs.MustStartNormally("shell.explorer-restart", self.Desk) && !WindowsRepairs.MustStartNormally("printing.spool-clear", self.Desk),
            "The same person as administrator is fine, except for the desktop itself, which would then run as administrator too.");
    }

    private static async Task AfterARestart()
    {
        bool cleared = false;
        using var bench = new FakeDesk { Elevated = true };
        bench.Answer = (_, _) => cleared ? new PrimitiveResult(true, null, "") : FakeDesk.Says("Minimal", "safeboot Minimal");
        bench.Change = (_, _) => { cleared = true; return new ActionResult(true, true, "") { RestartRequired = true }; };
        var done = await WindowsRepairs.FixAsync("boot.safeboot-clear", bench.Desk).ConfigureAwait(false);
        Require(done is { Outcome: RecipeRunOutcome.RestartRequired, Changed: true } && bench.Desk.Store.ListOpen().Count == 1, "It waits for the restart: " + done.Outcome);
        var early = await WindowsRepairs.LookAsync("boot.safeboot-clear", bench.Desk).ConfigureAwait(false);
        Require(early.Outcome == RecipeRunOutcome.Unknown && early.Targets.Count == 0, "Until then nothing is called repaired.");
        bench.Boot = "boot-2";
        var later = await WindowsRepairs.LookAsync("boot.safeboot-clear", bench.Desk).ConfigureAwait(false);
        Require(later is { Outcome: RecipeRunOutcome.Repaired, Changed: false } && bench.Desk.Store.ListOpen().Count == 0 && bench.Changed.Count == 1, "Afterwards the same look proves it and doesn't repeat it.");
    }

    private static async Task Stopped()
    {
        using var bench = Answers([("volume.unlettered", Partitions)]);
        using var stop = new CancellationTokenSource();
        stop.Cancel();
        foreach (string id in new[] { "storage.assign-letter", "network.winhttp-proxy-reset" })
        {
            var look = await WindowsRepairs.LookAsync(id, bench.Desk, token: stop.Token).ConfigureAwait(false);
            Require(look.Outcome == RecipeRunOutcome.Canceled && look.Targets.Count == 0 && look.Scan.Checks.All(row => row.Status == CheckStatus.Incomplete), id + ": a look that was stopped offers nothing.");
        }
        Require(bench.Changed.Count == 0, "And changes nothing.");
    }

    // The lists as Windows writes them, and what is made of anything else.
    private static void Lists()
    {
        var lists = WindowsRepairLists.Create();
        Same("the lists", "list.devices,list.free-letters,list.interfaces,list.packages,list.volumes,list.wireless",string.Join(",", lists.Probes.Select(probe => probe.Name).Order(StringComparer.Ordinal)));
        foreach (var (name, good) in new[] { ("list.wireless", "Wi-Fi|Enabled|Intel(R) Wi-Fi 6E AX210 160MHz #2"), ("list.interfaces", "vEthernet (WSL (Hyper-V firewall))|IPv4|1500"), ("list.packages", "Microsoft.Paint|Microsoft.Paint_11.2_x64__8wekyb3d8bbwe|Ok"), ("list.free-letters", "D"),
            ("list.devices", @"USB\VID_1234&PID_5678\ABC|USB scanner"), ("list.volumes", "0|3|0A1B2C3D4E5F") })
        {
            var probe = lists.Probes.OfType<WindowsListProbe>().Single(item => item.Name == name);
            Require(probe.Interpret(new ToolResult(0, good + "\r\n" + good + "\r\n", "", false)) is { Complete: true, Value: "2" } read && read.Raw == good + "\n" + good, name + " is read line by line.");
            Require(probe.Interpret(new ToolResult(0, "", "", false)) is { Complete: true, Value: "0" }, name + " can be empty.");
            Require(!probe.Interpret(new ToolResult(0, good + "\r\nWARNING: something else", "", false)).Complete, name + ": one line that isn't understood makes the list unreadable.");
            Require(!probe.Interpret(new ToolResult(1, good, "Access denied", false)).Complete && !probe.Interpret(new ToolResult(0, good, "", true)).Complete, name + ": a failed or cut-off list isn't used.");
        }
    }

    private static void Demo()
    {
        using var bench = new FakeDesk();
        foreach (string id in WindowsRepairs.All)
        {
            var look = WindowsRepairs.Demo(id, bench.Desk, "DEMO-PC", repaired: false);
            var done = WindowsRepairs.Demo(id, bench.Desk, "DEMO-PC", repaired: true);
            Require(look is { Outcome: RecipeRunOutcome.RepairAvailable, Changed: false } && look.Scan.System == "DEMO-PC" && look.Scan.Checks.All(row => row.Detail.StartsWith("Demo: ", StringComparison.Ordinal)) &&
                done is { Outcome: RecipeRunOutcome.Repaired, Changed: false }, id + ": the demo says that it is one.");
        }
        Require(bench.Seen.Count == 0 && bench.Changed.Count == 0, "The demo reads nothing and changes nothing.");
    }

    private static async Task List(string id, (string Probe, string Text)[] answers, string rows, string targets)
    {
        using var bench = Answers(answers);
        var look = await WindowsRepairs.LookAsync(id, bench.Desk).ConfigureAwait(false);
        Same(id + ", its rows", rows, Rows(look, titles: true));
        Same(id + ", what it can be pointed at", targets, string.Join("; ", look.Targets.Select(target => target.Label + " {" + string.Join(",", target.Values.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Key + "=" + pair.Value)) + "}")));
        Require(look.Outcome == (look.Targets.Count > 0 ? RecipeRunOutcome.RepairAvailable : RecipeRunOutcome.Clear), id + ": " + look.Outcome);
        Require(bench.Changed.Count == 0, id + ": reading the list changes nothing.");
    }

    // The first answer whose name fits. A list has as many entries as its text has lines, anything else is a value.
    private static FakeDesk Answers((string Probe, string Text)[] answers) => new((probe, values) =>
    {
        var (name, text) = answers.FirstOrDefault(answer => answer.Probe == probe || answer.Probe == probe + " " + values);
        return name is null ? null : probe is "registry.value" or "netip.mtu" ? FakeDesk.Says(text, text)
            : new PrimitiveResult(true, probe == "registry.subkeys" ? text : text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length.ToString(CultureInfo.InvariantCulture), text);
    }) { Elevated = true };

    private static string Rows(RepairLook result, bool titles = false) => string.Join(" | ", result.Scan.Checks.Select(row => row.Status + " " + (titles ? row.Title + ": " : "") + row.Detail));

    private static void Same(string what, string expected, string? actual) => Require(expected == actual, what + Environment.NewLine + "  expected: " + expected + Environment.NewLine + "  was:      " + actual);

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException("FAILED: " + message); }
}
