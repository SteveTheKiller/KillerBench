using System.Diagnostics;
using System.Globalization;
using System.IO;
using KillerBench.Engine.Core.Checks;

/// <summary>Repairs that were cut off: a person sees them, looks at them again and closes them, and nothing is repaired on the way.</summary>
internal static class WindowsReviewChecks
{
    private const string Scanner = @"USB\VID_1234&PID_5678\ABC";

    internal static async Task RunAsync()
    {
        await WithoutAValue().ConfigureAwait(false);
        await WhatItWasWorkingOn().ConfigureAwait(false);
        await NotAsAsked().ConfigureAwait(false);
        await NotThereAnyMore().ConfigureAwait(false);
        await AfterARestart().ConfigureAwait(false);
        await Damaged().ConfigureAwait(false);
        await Stopped().ConfigureAwait(false);
        // What a person reads about the spooler comes from this look at the real one, which changes nothing.
        var spooler = await new KillerBench.Engine.Windows.Primitives.WindowsServiceRunningProbe().ObserveAsync(new Dictionary<string, string> { ["name"] = "Spooler" }, TimeSpan.FromSeconds(15), default).ConfigureAwait(false);
        Require(spooler.Complete && spooler.Detail?.StartsWith("The service Print Spooler ", StringComparison.Ordinal) == true, "The look says in a sentence how the service is: " + spooler.Value + ", " + spooler.Detail);
        Console.WriteLine("PASS: a repair that was cut off is recognized by what it was working on, looked at again, confirmed after a restart, and closed only by a person.");
    }

    private static async Task WithoutAValue()
    {
        string files = "3", spooler = "Running";
        using var bench = new FakeDesk { Elevated = true, Change = (_, _) => CutOff };
        bench.Answer = (probe, _) => probe == "service.running" ? FakeDesk.Says(spooler, "The spooler is " + spooler) : FakeDesk.Says(files, files + " files are waiting.");
        await WindowsRepairs.FixAsync("printing.spool-clear", bench.Desk).ConfigureAwait(false);
        var open = bench.Desk.Store.ListOpen().Single();
        Same("its name", bench.Desk.Recipe("printing.spool-clear")?.Title, WindowsReviews.TitleOf(open, bench.Desk));

        // The spooler runs, and nothing was cleared. Then it is cleared, and the spooler stands still. Only both together are fine.
        foreach (var (left, state, status, what) in new[] { ("3", "Running", CheckStatus.Problem, "The files are still there"), ("0", "Stopped", CheckStatus.Problem, "The spooler stands still"), ("0", "Running", CheckStatus.Healthy, "It is fine now") })
        {
            (files, spooler) = (left, state);
            var seen = await WindowsReviews.CheckAsync(open, bench.Desk).ConfigureAwait(false);
            Require(!seen.Confirmed && seen.Row.Status == status && seen.Row.Repairs.Count == 0, what + ": " + Say(seen));
        }
        Require(bench.Changed.Count == 1 && bench.Desk.Store.ListOpen().Count == 1, "Looking again repairs nothing and closes nothing.");

        Require(await WindowsReviews.CloseAsync(open with { Fingerprint = "another" }, bench.Desk).ConfigureAwait(false) == CloseRepairOutcome.Changed && bench.Desk.Store.ListOpen().Count == 1, "Only the record that somebody looked at can be closed.");
        Require(await WindowsReviews.CloseAsync(open, bench.Desk).ConfigureAwait(false) == CloseRepairOutcome.Closed && bench.Desk.Store.ListOpen().Count == 0, "And a person closes it.");
    }

    // The record keeps only a fingerprint of the target. After the repair the target often isn't on the list of what can be repaired any more.
    private static async Task WhatItWasWorkingOn()
    {
        await Finds("network.adapter-enable", new() { ["adapter"] = "Wi-Fi" }, "Wi-Fi", "Down", "Up", ("netadapter.disabled-physical", "Ethernet|Up|Up\nWi-Fi|Up|Up")).ConfigureAwait(false);
        await Finds("network.wifi-power-saving", new() { ["adapter"] = "WLAN" }, "WLAN", "Enabled", "Disabled", ("list.wireless", "WLAN|Disabled|Intel Wi-Fi 6E")).ConfigureAwait(false);
        await Finds("network.mtu-set", new() { ["interface"] = "Office VPN", ["family"] = "IPv6", ["mtu"] = "8999" }, "Office VPN, IPv6", "1500", "8999",
            ("list.interfaces", "Ethernet|IPv4|1500\nEthernet|IPv6|1500\nOffice VPN|IPv4|1500\nOffice VPN|IPv6|8999")).ConfigureAwait(false);
        await Finds("devices.restart-device", new() { ["instance"] = Scanner }, "USB scanner", "Error", "OK", ("list.devices", @"ACPI\PNP0A08\0|PCI bus" + "\n" + @"ROOT\BAD NAME\0|" + "\n" + Scanner + "|USB scanner")).ConfigureAwait(false);
        await Finds("storage.assign-letter", new() { ["disk"] = "3", ["partition"] = "2", ["fingerprint"] = "AABBCCDDEEFF", ["letter"] = "H" }, "Disk 3, partition 2", "none", "H",
            ("list.volumes", "0|3|0A1B2C3D4E5F\n3|2|AABBCCDDEEFF")).ConfigureAwait(false);
        await Finds("apps.foxit-auto-update-off", new() { ["product"] = "Foxit PDF Editor 12.0" }, "Foxit PDF Editor 12.0", "2", "0", ("registry.subkeys", "Foxit PDF Reader;Foxit PDF Editor 12.0;Updater")).ConfigureAwait(false);
        await Finds("apps.package-reregister", new() { ["package"] = "App7_1.0.0.0_x64__abc" }, "App7", "NeedsRemediation", "Ok", ("list.packages", "App1|App1_1.0.0.0_x64__abc|Ok\nApp7|App7_1.0.0.0_x64__abc|Ok")).ConfigureAwait(false);
    }

    private static async Task Finds(string id, Dictionary<string, string> values, string label, string before, string now, (string Probe, string Text) list)
    {
        using var bench = await CutOffAsync(id, values, before).ConfigureAwait(false);
        bench.Answer = Now(now, list);
        var watch = Stopwatch.StartNew();
        var seen = await WindowsReviews.CheckAsync(bench.Desk.Store.ListOpen().Single(), bench.Desk).ConfigureAwait(false);
        Require(!seen.Confirmed && seen.Row.Title == label && seen.Row.Status == CheckStatus.Healthy, id + ": it is recognized and fine now: " + Say(seen));
        Require(watch.Elapsed < TimeSpan.FromSeconds(3), id + ": trying everything is quick: " + watch.Elapsed);
        Require(bench.Changed.Count == 1 && bench.Desk.Store.ListOpen().Count == 1, id + ": looking again repairs nothing and closes nothing.");
    }

    // The first look of these says "it can run" or "it has a letter". Only the proof knows what was asked for.
    private static async Task NotAsAsked()
    {
        using var number = await CutOffAsync("network.mtu-set", new() { ["interface"] = "Ethernet", ["family"] = "IPv4", ["mtu"] = "1400" }, "1500").ConfigureAwait(false);
        number.Answer = Now("1500", ("list.interfaces", "Ethernet|IPv4|1500"));
        var seen = await WindowsReviews.CheckAsync(number.Desk.Store.ListOpen().Single(), number.Desk).ConfigureAwait(false);
        Require(seen.Row is { Status: CheckStatus.Problem, Title: "Ethernet, IPv4" }, "The number was never set: " + Say(seen));
        using var letter = await CutOffAsync("storage.assign-letter", new() { ["disk"] = "3", ["partition"] = "2", ["fingerprint"] = "AABBCCDDEEFF", ["letter"] = "H" }, "none").ConfigureAwait(false);
        letter.Answer = Now("K", ("list.volumes", "3|2|AABBCCDDEEFF"));
        seen = await WindowsReviews.CheckAsync(letter.Desk.Store.ListOpen().Single(), letter.Desk).ConfigureAwait(false);
        Require(seen.Row.Status == CheckStatus.Problem, "It has another letter: " + Say(seen));
    }

    private static async Task NotThereAnyMore()
    {
        using var bench = await CutOffAsync("devices.restart-device", new() { ["instance"] = Scanner }, "Error").ConfigureAwait(false);
        var open = bench.Desk.Store.ListOpen().Single();
        bench.Answer = Now("OK", ("list.devices", @"ACPI\PNP0A08\0|PCI bus"));
        var gone = await WindowsReviews.CheckAsync(open, bench.Desk).ConfigureAwait(false);
        Require(gone is { Confirmed: false, Row.Status: CheckStatus.Incomplete } && gone.Row.Detail.Contains("isn't on this computer", StringComparison.Ordinal), "What was unplugged can't be looked at: " + Say(gone));
        bench.Answer = (_, _) => PrimitiveResult.Unavailable("Get-PnpDevice was denied.");
        var closed = await WindowsReviews.CheckAsync(open, bench.Desk).ConfigureAwait(false);
        Require(closed is { Confirmed: false, Row.Status: CheckStatus.Incomplete } && closed.Row.Detail.Contains("Get-PnpDevice was denied.", StringComparison.Ordinal), "A list that can't be read proves nothing: " + Say(closed));
        Require(await WindowsReviews.CloseAsync(open, bench.Desk).ConfigureAwait(false) == CloseRepairOutcome.Closed, "A person can still close it.");
    }

    private static async Task AfterARestart()
    {
        bool cleared = false;
        using var bench = new FakeDesk { Elevated = true };
        bench.Answer = (_, _) => cleared ? new PrimitiveResult(true, null, "") : FakeDesk.Says("Minimal", "safeboot Minimal");
        bench.Change = (_, _) => { cleared = true; return new ActionResult(true, true, "") { RestartRequired = true }; };
        await WindowsRepairs.FixAsync("boot.safeboot-clear", bench.Desk).ConfigureAwait(false);
        var open = bench.Desk.Store.ListOpen().Single();
        var early = await WindowsReviews.CheckAsync(open, bench.Desk).ConfigureAwait(false);
        Require(early is { Confirmed: false, Row.Status: CheckStatus.Incomplete } && early.Row.Detail.Contains("Restart Windows", StringComparison.Ordinal), "Before the restart nothing is called fine: " + Say(early));
        bench.Boot = "boot-2";
        var later = await WindowsReviews.CheckAsync(open, bench.Desk).ConfigureAwait(false);
        Require(later is { Confirmed: true, Row.Status: CheckStatus.Healthy } && bench.Desk.Store.ListOpen().Count == 0 && bench.Changed.Count == 1, "After it the check confirms the repair and closes its record: " + Say(later));
    }

    private static async Task Damaged()
    {
        using var bench = await CutOffAsync("printing.spool-clear", [], "3").ConfigureAwait(false);
        await File.WriteAllTextAsync(Directory.GetFiles(bench.Folder, "*.pending.json").Single(), "{").ConfigureAwait(false);
        var broken = bench.Desk.Store.ListOpen().Single();
        Require(broken.State == OpenRepairState.Unreadable && WindowsReviews.TitleOf(broken, bench.Desk) is null, "Nobody can tell what it was.");
        int before = bench.Seen.Count;
        Require(await WindowsReviews.CheckAsync(broken, bench.Desk).ConfigureAwait(false) is { Confirmed: false, Row: { Status: CheckStatus.Incomplete, Detail.Length: > 0 } } && bench.Seen.Count == before, "So nothing is read for it.");
        Require(await WindowsReviews.CloseAsync(broken, bench.Desk).ConfigureAwait(false) == CloseRepairOutcome.Closed, "It can be closed.");
    }

    private static async Task Stopped()
    {
        using var bench = await CutOffAsync("devices.restart-device", new() { ["instance"] = Scanner }, "Error").ConfigureAwait(false);
        using var stop = new CancellationTokenSource();
        await stop.CancelAsync().ConfigureAwait(false);
        var seen = await WindowsReviews.CheckAsync(bench.Desk.Store.ListOpen().Single(), bench.Desk, stop.Token).ConfigureAwait(false);
        Require(seen is { Confirmed: false, Row.Status: CheckStatus.Incomplete } && bench.Desk.Store.ListOpen().Count == 1, "A look that was stopped says nothing: " + Say(seen));
    }

    private static ActionResult CutOff => new(true, false, "", "It was cut off.");

    /// <summary>A desk on which this repair was started and cut off.</summary>
    private static async Task<FakeDesk> CutOffAsync(string id, Dictionary<string, string> values, string before)
    {
        // The policy that would forbid the Foxit repair isn't set.
        var bench = new FakeDesk((_, given) => given.StartsWith("HKLM", StringComparison.Ordinal) ? new PrimitiveResult(true, null, "") : FakeDesk.Says(before, before)) { Elevated = true, Change = (_, _) => CutOff };
        var done = await WindowsRepairs.FixAsync(id, bench.Desk, new RepairTarget(id, CheckStatus.Problem, "", values)).ConfigureAwait(false);
        Require(done.Changed && bench.Desk.Store.ListOpen().Count == 1, id + " was started and cut off: " + done.Outcome + " " + string.Join(";", done.Scan.Checks.Select(row => row.Detail)));
        return bench;
    }

    // The list has as many entries as its text has lines, and everything else answers with what is true now.
    private static Func<string, string, PrimitiveResult?> Now(string now, (string Probe, string Text) list) => (probe, _) => probe != list.Probe ? FakeDesk.Says(now, now)
        : new PrimitiveResult(true, probe == "registry.subkeys" ? list.Text : list.Text.Split('\n').Length.ToString(CultureInfo.InvariantCulture), list.Text);

    private static string Say(RepairRecheck seen) => (seen.Confirmed ? "confirmed " : "open ") + seen.Row.Status + " " + seen.Row.Title + ": " + seen.Row.Detail;

    private static void Same(string what, string? expected, string? actual) => Require(expected == actual, what + Environment.NewLine + "  expected: " + expected + Environment.NewLine + "  was:      " + actual);

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException("FAILED: " + message); }
}
