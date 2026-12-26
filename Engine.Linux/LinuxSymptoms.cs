using System.Text;
using KillerBench.Engine.Core.Symptoms;

namespace KillerBench.Engine.Linux;

/// <summary>The problems people have, in their words, and the checks that can find the cause.</summary>
public static class LinuxSymptoms
{
    private const string Platform = "linux";

    /// <summary>How a problem judges a check. In a scan a muted speaker is a note. For someone who hears nothing it is the cause.</summary>
    private enum Judge { AsInTheScan, NotesCount, MustBeThere }

    private sealed record Step(string Check, Judge Judge)
    {
        public static implicit operator Step(string check) => new(check, Judge.AsInTheScan);
        /// <summary>The plain recipe has the check's own name, so that a repair can be added to it later.</summary>
        public string Recipe => Judge switch { Judge.NotesCount => Check + ".notes-count", Judge.MustBeThere => Check + ".must-be-there", _ => Check };
    }

    private sealed record Problem(string Id, string Area, string Title, string Description, string[] Words, Step[] Steps, string Guidance);

    private static Step Notes(string check) => new(check, Judge.NotesCount);
    private static Step Needed(string check) => new(check, Judge.MustBeThere);

    private static readonly Problem[] Problems =
    [
        new("network.no-internet", "Network", "No internet", "Web pages and mail don't load.", ["no internet", "offline", "can't browse", "web pages won't load", "no network", "no connection"],
            ["network.connection", "network.radio", "network.names", "network.clock", "devices.drivers", "network.firewall"],
            "Try another device on the same network. If it has no internet either, restart the router."),
        new("network.no-wifi", "Network", "Wi-Fi is missing or doesn't connect", "No wireless networks are shown, or the connection fails.", ["wifi", "no wifi", "wi-fi", "wireless", "wlan", "no wireless networks", "airplane mode"],
            [Needed("network.radio"), "devices.drivers", "network.connection", "packages.restart", "boot.secure"],
            "If the adapter is there and on, remove the network in the settings and connect again with the password."),
        new("network.bluetooth", "Network", "Bluetooth doesn't work", "Headphones, mice or keyboards don't connect.", ["bluetooth", "headset", "headphones won't connect", "wireless mouse", "pairing"],
            [Needed("network.radio"), "devices.drivers", "services.failed", "packages.restart"],
            "Charge the device, remove it in the Bluetooth settings and pair it again."),
        new("network.names-fail", "Network", "Some pages or computers aren't found", "The connection is there, but names aren't found or certificates are refused.", ["dns", "server not found", "name resolution", "certificate error", "host not found"],
            ["network.names", "network.clock", "network.connection", "network.host-name", "network.firewall"],
            "If only one page fails, the trouble is on its side."),
        new("sound.none", "Sound", "No sound", "Nothing plays, or the sound settings show no device.", ["no sound", "no audio", "audio", "speakers", "dummy output", "muted"],
            [Needed("devices.sound"), "devices.drivers", "services.failed", "packages.restart"],
            "Choose the right output in the sound settings, and check the volume on the speaker itself."),
        new("printing.nothing-prints", "Printing", "Nothing prints", "Documents stay in the list or never arrive at the printer.", ["printer", "can't print", "print queue", "printing", "cups"],
            [Needed("devices.printing"), "services.failed", "storage.space", "network.connection"],
            "Turn the printer off and on again, and print a test page from the printer settings."),
        new("screen.wrong", "Screen", "The picture is wrong or slow", "Wrong resolution, a second screen that stays dark, or games that crawl.", ["graphics", "resolution", "screen", "monitor", "nvidia", "black screen", "flicker"],
            ["devices.graphics", "devices.drivers", "packages.restart", "boot.secure"],
            "Try another cable and another connector. Then try the other session type (Wayland or X11) on the sign-in screen."),
        new("start.fails", "Starting up", "The computer doesn't start properly", "It stops while starting, shows a text prompt, or starts only with an older kernel.", ["won't boot", "doesn't start", "boot", "emergency mode", "grub", "initramfs", "kernel panic"],
            ["boot.startup-files", "boot.menu", "storage.fstab", "storage.boot", "storage.errors", "packages.unfinished", "boot.secure", "storage.raid"],
            "Hold Shift or Esc while the computer starts, and choose an older kernel from the menu."),
        new("start.slow", "Starting up", "Starting takes long", "It takes minutes until the desktop is there.", ["slow boot", "slow start", "boot takes long", "startup slow"],
            ["services.startup-time", "services.failed", "storage.fstab", "storage.health", "storage.trim", "network.connection"],
            "See the order in which everything starts with: systemd-analyze critical-chain"),
        new("start.sign-in-loop", "Starting up", "The sign-in screen comes back", "The password is right, and after a moment the sign-in screen is there again.", ["login loop", "sign-in loop", "can't log in", "can't sign in", "back to login"],
            ["system.sign-in-files", "storage.space", "devices.graphics", "devices.drivers", "packages.unfinished", "services.failed"],
            "Run this from the account that can't sign in. Ctrl+Alt+F3 opens a text screen for that. Then choose another session type on the sign-in screen."),
        new("start.missing-program", "Starting up", "A program or job doesn't start by itself", "Something that should start with the desktop or at a set time doesn't.", ["autostart", "startup program", "timer", "scheduled", "cron", "service won't start"],
            [Notes("services.autostart"), "services.failed", "services.timers", "services.restarting"],
            "A service has to be switched on to start by itself. See which ones are, with: systemctl list-unit-files --type=service --state=enabled"),
        new("computer.slow", "Computer", "The computer is slow", "Everything reacts late, or the disk works all the time.", ["slow", "lag", "sluggish", "hangs", "high cpu", "out of memory"],
            ["system.memory", "storage.space", "storage.health", "devices.power", Notes("packages.busy"), "services.restarting", "storage.trim", "system.hardware-errors", "system.log-size"],
            "Open the System Monitor and sort the list by processor and by memory."),
        new("computer.freezes", "Computer", "It freezes or restarts by itself", "The picture stands still, or the computer turns off without being asked.", ["freeze", "crash", "restarts itself", "random reboot", "shuts down", "turns off", "overheating"],
            ["boot.last-shutdown", "system.hardware-errors", "devices.power", "system.memory", "storage.health", "storage.errors", "devices.firmware-updates"],
            "If nothing is found, test the memory overnight with memtest86+, and look at the power supply."),
        new("computer.battery", "Computer", "The battery empties fast or it gets hot", "The battery doesn't last, or the fan never stops.", ["battery", "hot", "fan noise", "overheats", "temperature"],
            ["devices.power", "services.restarting", Notes("packages.busy"), "system.memory"],
            "Dim the screen, and look in the System Monitor for a program that works all the time."),
        new("programs.crash", "Programs", "Programs close by themselves", "A program disappears or reports that it stopped.", ["program crashes", "app crash", "segfault", "closes itself", "stopped unexpectedly"],
            [Notes("system.crashes"), "system.memory", "packages.dependencies", "packages.restart", "devices.graphics", Notes("system.blocked"), "storage.errors"],
            "To see whether its files are damaged, run the check \"Program files\" (packages.damaged). It takes a few minutes."),
        new("programs.wont-open", "Programs", "A program doesn't open", "You start it and nothing happens.", ["program won't start", "app won't open", "nothing happens", "flatpak", "snap", "appimage"],
            [Notes("system.crashes"), "packages.unfinished", "packages.dependencies", "packages.flatpak", "packages.snap", "storage.space", Notes("system.blocked"), "system.sign-in-files"],
            "Start it from a terminal. What it writes there usually names the reason."),
        new("packages.fail", "Updates", "Updates or installs fail", "The update program stops with an error.", ["broken packages", "can't install", "can't update", "apt", "dnf", "zypper", "dpkg was interrupted", "update error", "could not get lock"],
            [Notes("packages.busy"), "packages.unfinished", "packages.dependencies", "packages.lists", "storage.space", "storage.boot", "network.names", "network.clock", "packages.release"],
            "Read the first error and not the last one. The others mostly follow from it."),
        new("packages.after-update", "Updates", "Something broke after an update", "It worked before the last update.", ["after update", "update broke", "after upgrade", "new kernel"],
            ["packages.restart", "packages.unfinished", "packages.dependencies", "devices.graphics", "devices.drivers", "services.failed", "boot.startup-files", "boot.menu", "boot.secure", Notes("storage.snapshots")],
            "Choose the older kernel in the boot menu once. If that helps, stay on it until the next update."),
        new("storage.full", "Disks", "The disk is full", "Saving fails, or a warning about space appears.", ["disk full", "no space left", "out of space", "storage full", "low disk space"],
            ["storage.space", "storage.boot", "system.log-size", Notes("packages.snap"), Notes("system.old-homes")],
            "Empty the trash first. Then see what takes the room with the program Disk Usage."),
        new("storage.cant-save", "Disks", "Files can't be saved or opened", "Programs report a read-only disk, an input/output error or missing rights.", ["read-only", "can't save", "input/output error", "permission denied", "corrupt files"],
            ["storage.errors", "storage.space", "storage.health", "system.hardware-errors", "system.sign-in-files", "storage.raid"],
            "Copy what matters to another disk before you try anything else."),
        new("storage.missing", "Disks", "A disk or a network folder is missing", "It was there before and isn't shown anymore.", ["disk missing", "drive not showing", "mount", "network share", "nas", "usb drive"],
            ["storage.fstab", "services.failed", "storage.health", "storage.raid", "devices.drivers", "network.connection"],
            "Try another cable and another connector. For a network folder, check that the other computer is on."),
        new("clock.wrong", "Computer", "The time is wrong", "The clock is off by minutes or by hours.", ["wrong time", "clock", "date wrong", "time zone", "clock is wrong"],
            [Notes("network.clock"), "network.names"],
            "If it is off by whole hours, look at the time zone in the settings."),
        new("terminal.sudo-slow", "Computer", "sudo is slow or complains about the name", "Every command with sudo waits for a moment, or says that it can't resolve the host.", ["sudo slow", "unable to resolve host", "sudo"],
            [Notes("network.host-name"), "network.names"],
            "The computer's own name belongs in /etc/hosts."),
        new("security.check", "Security", "Is this computer up to date and protected?", "A look at updates, support, firewall and encryption.", ["security", "safe", "protected", "virus", "firewall", "encryption", "up to date"],
            ["packages.updates", "packages.release", "packages.lists", "packages.restart", "network.firewall", "system.encryption", "boot.secure", "system.blocked", "devices.firmware-updates", "packages.browser-extensions"],
            "Keep a copy of what matters on a disk that isn't connected all the time.")
    ];

    public static RecipePack Pack { get; } = BuildPack();
    public static SymptomCatalog Catalog { get; } = BuildCatalog();

    /// <summary>The checks that look for the cause of one problem, in their order.</summary>
    public static IReadOnlyList<LinuxCheck> Checks(string id) =>
        [.. Problems.Single(problem => problem.Id == id).Steps.Select(step => LinuxChecks.Find(step.Check)).OfType<LinuxCheck>()];

    /// <summary>The same list from the other side: which problems lead to a check, and which ones are alike. A problem stands in the area of its first check.</summary>
    public static ProblemIndex Index { get; } = new([.. Catalog.Symptoms.Select(problem => new ProblemLinks(problem, Checks(problem.Id)[0].Area, [.. Checks(problem.Id).Select(check => check.Id)]))]);

    public static PrimitiveLibrary Library(ILinuxSystem system, IProgress<string>? progress = null)
    {
        var library = new PrimitiveLibrary(Platform);
        foreach (var check in LinuxChecks.All) library.AddProbe(new LinuxProbe(check, system, progress));
        return library;
    }

    /// <summary>Looks for the cause of one problem. Nothing is changed, so nothing is written down either.</summary>
    public static async Task<SymptomResult> RunAsync(string id, ILinuxSystem system, IProgress<string>? progress = null, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(system);
        var started = system.Now;
        var report = await new GoalRunner(Catalog, [Pack], Library(system, progress), new MemoryRecipeJournal()).RunAsync(id, new GoalRunOptions(), token).ConfigureAwait(false);
        var checks = new List<CheckResult>();
        foreach (var step in report.Steps)
        {
            if (step.Recipe?.Probes is not [.., var probe] || LinuxChecks.Find(probe.Probe.Primitive) is not { } check) continue;
            try { checks.Add(await LinuxScan.ResultAsync(check, system, probe.Result, probe.Evaluation, token).ConfigureAwait(false)); }
            // Someone who stops the look still gets everything that was read until then.
            catch (OperationCanceledException) when (token.IsCancellationRequested) { checks.Add(LinuxScan.Row(check, probe.Result, probe.Evaluation)); }
        }
        return new(report, new(LinuxScan.SystemName(system), started, report.Elapsed, checks));
    }

    /// <summary>The result for a person: what was found first, what is fine in one line, and what to try next.</summary>
    public static string Text(SymptomResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var checks = result.Scan.Checks;
        bool found = result.Scan.Count(CheckStatus.Problem) > 0, unknown = result.Scan.Count(CheckStatus.Incomplete) > 0;
        var text = new StringBuilder(result.Report.SymptomTitle).AppendLine().AppendLine();
        text.AppendLine(found ? "This was found and can be the cause:" : unknown ? "No cause was found, and not everything could be checked:" : "No cause was found. Everything that was checked is fine.").AppendLine();
        foreach (var status in new[] { CheckStatus.Problem, CheckStatus.Incomplete, CheckStatus.Information })
            foreach (var check in checks.Where(check => check.Status == status)) ScanText.Add(text, check);
        foreach (var (status, name) in new[] { (CheckStatus.Healthy, "Fine"), (CheckStatus.NotPresent, "Not here") })
            if (checks.Where(check => check.Status == status).Select(check => check.Title).ToArray() is { Length: > 0 } titles) text.Append("  ").Append(name).Append(": ").AppendLine(string.Join(", ", titles));
        return text.AppendLine().Append(result.Report.Guidance).ToString();
    }

    private static RecipePack BuildPack()
    {
        var used = Problems.SelectMany(problem => problem.Steps.Select(step => (Step: step, problem.Id))).ToLookup(pair => pair.Step.Recipe, pair => pair.Id, StringComparer.Ordinal);
        var strict = Problems.SelectMany(problem => problem.Steps).Where(step => step.Judge != Judge.AsInTheScan);
        var recipes = LinuxChecks.All.Select(check => (Step)check.Id).Concat(strict).DistinctBy(step => step.Recipe, StringComparer.Ordinal).Select(step =>
        {
            var check = LinuxChecks.Find(step.Check) ?? throw new InvalidOperationException("There is no check named " + step.Check + ".");
            return new RecipeDefinition(step.Recipe, 1, check.Title, check.Area, "Reads the current state and changes nothing.", new ProbeSpec(check.Id, new Dictionary<string, string>(), Expect(step.Judge))) { Symptoms = [.. used[step.Recipe].Distinct(StringComparer.Ordinal)] };
        });
        return new(RecipePack.CurrentSchemaVersion, "linux.checks", 1, Platform, "Linux checks", [.. recipes]);
    }

    private static ExpectSpec Expect(Judge judge) => judge switch
    {
        Judge.NotesCount => LinuxCheck.Expect(ProbeVerdict.Attention),
        Judge.MustBeThere => LinuxCheck.Expect(ProbeVerdict.Attention, ProbeVerdict.Attention),
        _ => LinuxCheck.Expect()
    };

    private static SymptomCatalog BuildCatalog() => new(SymptomCatalog.CurrentSchemaVersion, "linux.symptoms", 1, Platform, "Linux problems",
        [.. Problems.Select(problem => new Symptom(problem.Id, problem.Title, problem.Area, problem.Description) { Aliases = problem.Words, TreeId = problem.Id, Guidance = problem.Guidance })],
        [.. Problems.Select(problem => Tree(problem))]);

    // Every check runs, whatever the ones before it said. Two lanes lead through the same checks: once a cause was found, the
    // walk goes on in the other lane, so that it can't end where nothing was found.
    private static TriageTree Tree(Problem problem)
    {
        const string Nothing = "nothing-found", Found = "found";
        var nodes = new List<TriageNode>();
        for (int i = 0; i < problem.Steps.Length; i++)
        {
            bool last = i == problem.Steps.Length - 1;
            string clean = last ? Nothing : "clean-" + (i + 1), found = last ? Found : "found-" + (i + 1), recipe = problem.Steps[i].Recipe;
            nodes.Add(new("clean-" + i, TriageNodeKind.Recipe) { RecipeId = recipe, Next = new Dictionary<string, string> { [nameof(RecipeRunOutcome.NeedsAttention)] = found, [nameof(RecipeRunOutcome.RepairAvailable)] = found, ["default"] = clean } });
            if (i > 0) nodes.Add(new("found-" + i, TriageNodeKind.Recipe) { RecipeId = recipe, Next = new Dictionary<string, string> { ["default"] = found } });
        }
        nodes.Add(new(Nothing, TriageNodeKind.Terminal) { Terminal = TriageTerminal.RuledOut });
        nodes.Add(new(Found, TriageNodeKind.Terminal) { Terminal = TriageTerminal.NeedsHuman });
        return new(problem.Id, "clean-0", nodes) { Title = problem.Title };
    }
}
