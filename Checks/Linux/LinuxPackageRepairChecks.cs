using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Recipes;
using KillerBench.Engine.Linux;

/// <summary>The repairs of apt's packages. The dry runs are in the form that apt 3 and dpkg 1.23 gave on Ubuntu 26.04, or after dpkg's source where a broken system would be needed.</summary>
internal static class LinuxPackageRepairChecks
{
    private const string Dry = "dpkg --dry-run --configure -a", Finish = "dpkg --force-confold --configure -a";

    internal static async Task RunAsync(string scratch)
    {
        await FinishAsync(scratch);
        await DependenciesAsync(scratch);
        await ListsAsync(scratch);
        await DownloadsAsync(scratch);
        await ReinstallAsync(scratch);
        Console.WriteLine("PASS: half-installed packages are finished only as confirmed, never into a full /boot, and never while another program works on packages. Dependencies are repaired without removing anything, and a source that doesn't answer counts as a failure; handwritten answers only.");
    }

    private static async Task DependenciesAsync(string scratch)
    {
        const string Id = "packages.fix-dependencies", Ask = "apt-get -s install -f", Fix = "apt-get install --fix-broken --yes --no-remove --option Dpkg::Options::=--force-confold";
        const string Whole = "0 upgraded, 0 newly installed, 0 to remove and 0 not upgraded.\n", From = " Debian:13.2/stable [amd64])\n";
        const string Broken = "1 upgraded, 1 newly installed, 0 to remove and 1 not upgraded.\nInst libcups2t64 (2.4.10-3" + From + "Inst cups [2.4.10-2] (2.4.10-3" + From + "Conf libcups2t64 (2.4.10-3" + From + "Conf cups (2.4.10-3" + From;
        static RecordedLinux Says(bool root, string answer, int exit = 0, string error = "") => Apt(root).Answer(Ask, answer, exit, error);
        await using var desk = new RepairSample(scratch, Id);
        var preview = await desk.LookAsync(Says(false, Broken));
        LinuxSample.Require(preview.Changes is [{ Value: "libcups2t64=2.4.10-3", Detail: "new, 2.4.10-3" }, { Value: "cups=2.4.10-3", Detail: "2.4.10-2 to 2.4.10-3" }], "Every package is shown with both versions: " + preview.Detail);
        LinuxSample.Require((await LinuxSample.CheckAsync(Says(false, Broken), "packages.dependencies")).Repairs is [Id], "The check names the repair.");
        await desk.RepairedAsync(Says(false, Broken), Says(true, Broken).Change(Fix, computer => computer.Answer(Ask, Whole)), Fix);
        await desk.UnprovenAsync(Says(false, Broken), Says(true, Broken).Change(Fix, _ => { }), "libcups2t64");

        // apt has changed its mind since the person looked.
        var other = Says(true, Broken.Replace("(2.4.10-3", "(2.4.11-1", StringComparison.Ordinal)).Change(Fix, _ => { });
        LinuxSample.Require((await desk.RepairAsync(Says(false, Broken), other)).Repair is { Outcome: RecipeRunOutcome.Blocked } && !other.Asked.Contains(Fix), "Another version is another repair.");

        // It never takes a program away.
        string removes = Broken + "Remv simple-scan [48.1-1]\n";
        await desk.NothingAsync(Says(false, removes), RecipeRunOutcome.NeedsAttention, "Removing something is for a person to decide.");
        LinuxSample.Require((await desk.LookAsync(Says(false, removes))) is { Detail: var said, Next: not null } && said.Contains("simple-scan", StringComparison.Ordinal), "It names what would go.");
        await desk.NothingAsync(Says(false, "", 100, "E: Unmet dependencies. Try 'apt --fix-broken install' with no packages (or specify a solution).\n"), RecipeRunOutcome.NeedsAttention, "apt finds no way out.");
        await desk.NothingAsync(Says(false, Whole), RecipeRunOutcome.Clear, "Everything fits together.");
        // With dpkg interrupted, the practice run works and the real one refuses.
        await desk.NothingAsync(Says(false, Broken).File("/var/lib/dpkg/updates/0001", ""), RecipeRunOutcome.NeedsAttention, "First dpkg has to be finished.");
        // Packages that only have to be set up are the work of the repair before this one.
        await desk.NothingAsync(Says(false, Whole + "Conf cups (2.4.10-3" + From), RecipeRunOutcome.NeedsAttention, "First they have to be set up.");

        foreach (string stop in new[] { "E: Failed to fetch http://deb.debian.org/debian/pool/main/c/cups/libcups2t64_2.4.10-3_amd64.deb  Could not connect\nE: Unable to fetch some archives, maybe run apt-get update or try with --fix-missing?\n", "E: Packages need to be removed but remove is disabled.\n", "E: Could not get lock /var/lib/dpkg/lock-frontend. It is held by process 812 (apt)\n" })
        {
            var answer = await desk.RepairAsync(Says(false, Broken), Says(true, Broken).Change(Fix, _ => { }, 100, stop));
            LinuxSample.Require(answer.Repair is { Outcome: RecipeRunOutcome.Blocked, Uncertain: false } && answer.Repair.Detail.Contains(stop.Split('\n')[0], StringComparison.Ordinal) && desk.Open.Count == 0, "Before dpkg starts, nothing was changed: " + answer.Repair?.Detail);
        }
    }

    internal const string Verify = "dpkg --verify", Library = "/usr/lib/x86_64-linux-gnu/libfoo.so.1";
    private const string Version = "dpkg-query --show --showformat=${db:Status-Abbrev}|${Version} libfoo1:amd64";
    /// <summary>A computer with damaged files of three packages, as root sees it.</summary>
    internal static RecordedLinux Damaged(bool root, string about = LinuxRepairChecks.Trixie) => Apt(root, about)
        .Answer(Verify, "??5??????   /usr/bin/lpstat\nmissing     /usr/lib/cups/backend/usb\n??5?????? c /etc/cups/cupsd.conf\n??5??????   " + Library + "\n??5??????   /boot/vmlinuz-6.12.121+deb13-amd64\n", 1)
        .Answer("dpkg-query --search -- /usr/bin/lpstat /usr/lib/cups/backend/usb " + Library + " /boot/vmlinuz-6.12.121+deb13-amd64", "diversion by dash from: /bin/sh\ncups-client: /usr/bin/lpstat\ncups-client, cups-old: /usr/lib/cups/backend/usb\nlibfoo1:amd64: " + Library + "\nlinux-image-6.12.121+deb13-amd64: /boot/vmlinuz-6.12.121+deb13-amd64\n")
        .Answer(LinuxPackageChecks.States.TrimEnd(), "ii |cups-client\nii |cups-old\nii |libfoo1:amd64\nrc |old-game\n")
        .Answer(Verify + " libfoo1:amd64", "??5??????   " + Library + "\n", 1).Answer(Version, "ii |1.4-2")
        .Answer("apt-get -s install --reinstall libfoo1:amd64=1.4-2", "0 upgraded, 0 newly installed, 1 reinstalled, 0 to remove and 3 not upgraded.\nInst libfoo1 [1.4-2] (1.4-2 Debian:13.2/stable [amd64])\nConf libfoo1 (1.4-2 Debian:13.2/stable [amd64])\n");

    private static async Task ReinstallAsync(string scratch)
    {
        const string Id = "packages.reinstall", Package = "libfoo1:amd64", Again = "apt-get install --reinstall --yes --no-remove --option Dpkg::Options::=--force-confold libfoo1:amd64=1.4-2", Plan = "apt-get -s install --reinstall libfoo1:amd64=1.4-2";
        const string None = "0 upgraded, 0 newly installed, 0 to remove and 3 not upgraded.\n", Same = "Inst libfoo1 [1.4-2] (1.4-2 Debian:13.2/stable [amd64])\n";
        await using var desk = new RepairSample(scratch, Id, "package");
        var preview = await desk.LookAsync(Damaged(true));
        LinuxSample.Require(preview.Choices is [{ Value: "cups-client", Detail: "2 files" }, { Value: "cups-old", Detail: "1 file" }, { Value: Package }, { Value: "linux-image-6.12.121+deb13-amd64" }], "Every package with a damaged file can be picked, and settings don't count: " + preview.Detail + string.Join(" | ", (preview.Choices ?? []).Select(item => item.Value + " " + item.Detail)));
        LinuxSample.Require((await desk.LookAsync(Damaged(true), Package)).Changes is [{ Value: "libfoo1:amd64=1.4-2" }], "The very same version comes back.");
        // The scan has just read every file, so it doesn't read them all a second time.
        var scanned = Damaged(true);
        LinuxSample.Require((await LinuxSample.CheckAsync(scanned, "packages.damaged")).Repairs is [Id] && scanned.Asked.Count(command => command == Verify) == 1, "The check names the repair without another look.");

        void Whole(RecordedLinux computer) => computer.Answer(Verify + " " + Package, "");
        await desk.RepairedAsync(Damaged(true), Damaged(true).Change(Again, Whole), Again, Package);
        await desk.UnprovenAsync(Damaged(true), Damaged(true).Change(Again, _ => { }), "libfoo.so.1", Package);
        foreach (var (why, plan, exit, error) in new[]
        {
            ("The version isn't offered any more.", "", 100, "E: Version '1.4-2' for 'libfoo1' was not found\n"), ("It can't be downloaded.", "Reinstallation of libfoo1:amd64 is not possible, it cannot be downloaded.\n" + None, 0, ""),
            ("It would become another version.", None + "Inst libfoo1 [1.4-2] (1.5-1 Debian:13.3/stable [amd64])\n", 0, ""), ("Something else would come with it.", None + "Inst libbar2 (2.0-1 Debian:13.2/stable [amd64])\n" + Same, 0, ""), ("Something would go.", None + Same + "Remv cups [2.4.10-3]\n", 0, "")
        })
        {
            var refused = await desk.LookAsync(Damaged(true).Answer(Plan, plan, exit, error), Package);
            LinuxSample.Require(refused is { Outcome: RecipeRunOutcome.NeedsAttention, Confirmation: null }, why + " Then it isn't done: " + refused.Outcome + " " + refused.Detail);
        }
        // The power went while its files were written. dpkg then finds nothing wrong with the files that it still knows, and only its list says so.
        static RecordedLinux CutOff(bool root) => Damaged(root).Answer(Verify, "").Answer(Verify + " " + Package, "").Answer(LinuxPackageChecks.States.TrimEnd(), "ii |cups-client\niHR|libfoo1:amd64\npH |bc\n").Answer(Version, "iHR|1.4-2");
        LinuxSample.Require((await desk.LookAsync(CutOff(true))).Choices is [{ Value: Package, Detail: "its files were cut off" }], "It can be picked, and a removal that was cut off can't.");
        await desk.RepairedAsync(CutOff(true), CutOff(true).Change(Again, computer => computer.Answer(Version, "ii |1.4-2")), Again, Package);
        await desk.UnprovenAsync(CutOff(true), CutOff(true).Change(Again, _ => { }), "cut off", Package);
        // A package that isn't damaged isn't installed again, whoever asks.
        var lie = Damaged(true).Answer(Verify + " " + Package, "");
        LinuxSample.Require((await desk.LieAsync(Damaged(true), lie, Package)).Repair?.Outcome == RecipeRunOutcome.Clear, "The helper looks for itself.");
        // Where startup repairs weren't tried, what the computer starts with isn't touched.
        var noble = await desk.LookAsync(Damaged(true, "ID=ubuntu\nVERSION_ID=\"24.04\"\n"));
        LinuxSample.Require(noble.Choices?.Count == 3 && !noble.Choices.Any(item => item.Value.StartsWith("linux-", StringComparison.Ordinal)), "The kernel isn't on the list there.");
    }

    private static async Task ListsAsync(string scratch)
    {
        const string Id = "packages.refresh-lists", Refresh = "apt-get update --error-on=any", Stamp = "/var/lib/apt/lists/partial";
        static FileFacts Days(double ago) => new(0, 0, new DateTimeOffset(2026, 12, 23, 18, 0, 0, TimeSpan.Zero).AddDays(-ago));
        static RecordedLinux Old(bool root) => Apt(root).Fact(Stamp, Days(40));
        await using var desk = new RepairSample(scratch, Id);
        LinuxSample.Require((await LinuxSample.CheckAsync(Old(false), "packages.lists")).Repairs is [Id], "The check names the repair.");
        await desk.RepairedAsync(Old(false), Old(true).Change(Refresh, computer => computer.Fact(Stamp, Days(0))), Refresh);
        await desk.UnprovenAsync(Old(false), Old(true).Change(Refresh, computer => computer.Fact(Stamp, Days(1))), "1 day");
        await desk.NothingAsync(Apt(false).Fact(Stamp, Days(2)), RecipeRunOutcome.Clear, "New lists are left alone.");
        // One dead source is enough. It is named, and the repair can be tried again after the person has taken it out.
        var dead = await desk.RepairAsync(Old(false), Old(true).Change(Refresh, _ => { }, 100, "E: Failed to fetch http://ppa.example/dists/trixie/InRelease  Could not resolve 'ppa.example'\nE: Some index files failed to download. They have been ignored, or old ones used instead.\n"));
        LinuxSample.Require(dead.Repair is { Outcome: RecipeRunOutcome.Blocked } && dead.Repair.Detail.Contains("ppa.example", StringComparison.Ordinal) && desk.Open.Count == 0, "The source that doesn't answer is named: " + dead.Repair?.Detail);
    }

    private static async Task DownloadsAsync(string scratch)
    {
        const string Id = "packages.clear-downloads", Clean = "apt-get clean", Folder = "/var/cache/apt/archives/";
        static RecordedLinux Kept(bool root) => Apt(root).Fact(Folder + "cups_2.4.10-3_amd64.deb", new(310_000_000, 0, default)).Fact(Folder + "acl_2.3.2-2_amd64.deb", new(40_000_000, 0, default)).File(Folder + "lock", "").File(Folder + "partial/x.deb", "").Space("/", new(100_000_000_000, 3_000_000_000, 6_000_000, 5_000_000));
        await using var desk = new RepairSample(scratch, Id);
        LinuxSample.Require((await desk.LookAsync(Kept(false))).Detail.Contains("350 MB", StringComparison.Ordinal), "It says how much room it makes.");
        LinuxSample.Require((await LinuxSample.CheckAsync(Kept(false), "storage.space")).Repairs is [Id], "A full disk leads to it.");
        await desk.RepairedAsync(Kept(false), Kept(true).Change(Clean, computer => computer.Gone(Folder + "cups_2.4.10-3_amd64.deb").Gone(Folder + "acl_2.3.2-2_amd64.deb")), Clean);
        await desk.UnprovenAsync(Kept(false), Kept(true).Change(Clean, _ => { }), "still there");
        await desk.NothingAsync(Apt(false).File(Folder + "lock", ""), RecipeRunOutcome.Clear, "Nothing was downloaded.");
    }

    internal static RecordedLinux Apt(bool root, string about = LinuxRepairChecks.Trixie) => new RecordedLinux { IsRoot = root, UserId = root ? 0u : 1000 }.File("/etc/os-release", about)
        .Tool("dpkg", "apt-get").File("/var/lib/dpkg/status", "").File("/proc/locks", "").File("/proc/self/mountinfo", "28 1 8:1 / / rw,relatime shared:1 - ext4 /dev/sda1 rw\n");

    private static async Task FinishAsync(string scratch)
    {
        const string Id = "packages.finish-installs", Waiting = "Setting up cups (2.4.10-3+deb13u2) ...\nProcessing triggers for man-db (2.13.1-1) ...\n";
        static RecordedLinux Cut(bool root, string waiting = Waiting, string error = "") => Apt(root).Answer("dpkg --audit", "The following packages have been unpacked but not yet configured.\n cups                 Common UNIX Printing System(tm)\n").Answer(LinuxPackageChecks.States + "cups", "iU |cups\n").Answer(Dry, waiting, 0, error);
        await using var desk = new RepairSample(scratch, Id);
        var preview = await desk.LookAsync(Cut(false));
        LinuxSample.Require(preview.Changes is [{ Value: "cups=2.4.10-3+deb13u2", Label: "cups" }, { Label: "man-db" }], "It shows every package that will be set up: " + preview.Detail);
        LinuxSample.Require((await LinuxSample.CheckAsync(Cut(false), "packages.unfinished")).Repairs is [Id], "The check names the repair.");

        var root = Cut(true).Change(Finish, computer => computer.Answer(Dry, ""));
        await desk.RepairedAsync(Cut(false), root, Finish);
        LinuxSample.Require(root.Settings is { } settings && settings["DEBIAN_FRONTEND"] == "noninteractive" && settings["NEEDRESTART_SUSPEND"] == "1", "Nothing waits for an answer that nobody can give, and no service is restarted on the side.");
        await desk.UnprovenAsync(Cut(false), Cut(true).Change(Finish, _ => { }), "cups");

        // Something came onto the list after the person had seen it.
        var more = Cut(true, Waiting + "Setting up grub-common (2.12-9) ...\n").Change(Finish, _ => { });
        LinuxSample.Require((await desk.RepairAsync(Cut(false), more)).Repair is { Outcome: RecipeRunOutcome.Blocked } && !more.Asked.Contains(Finish), "Only the list that was confirmed is worked on.");

        // dpkg was interrupted while it wrote its own list. Every package is fine, and apt still refuses to do anything.
        static RecordedLinux Interrupted(bool root) => Apt(root).Answer("dpkg --audit", "").Answer(Dry, "").File("/var/lib/dpkg/updates/0004", "");
        LinuxSample.Is(await LinuxSample.CheckAsync(Interrupted(false), "packages.unfinished"), CheckStatus.Problem, "interrupted");
        await desk.RepairedAsync(Interrupted(false), Interrupted(true).Change(Finish, computer => computer.Gone("/var/lib/dpkg/updates/0004")), Finish);
        LinuxSample.Is(await LinuxSample.CheckAsync(Apt(false).Answer("dpkg --audit", "").File("/var/lib/dpkg/updates/tmp.i", ""), "packages.unfinished"), CheckStatus.Healthy);

        // What can't be set up, because something it needs is missing, is the work of another repair.
        await desk.NothingAsync(Cut(false, "", "dpkg: dependency problems prevent configuration of cups:\n cups depends on libcups2t64; however:\n  Package libcups2t64 is not installed.\n"), RecipeRunOutcome.NeedsAttention, "Setting up alone doesn't help here.");
        await desk.NothingAsync(Apt(false).Answer(Dry, ""), RecipeRunOutcome.Clear, "Nothing is waiting.");

        // A full /boot is why the kernel wasn't finished. Trying again would fail in the same way.
        static RecordedLinux Full(ulong free) => Cut(false, "Setting up linux-image-6.12.121+deb13-amd64 (6.12.121-1) ...\n").File("/proc/self/mountinfo", "28 1 8:1 / / rw - ext4 /dev/sda1 rw\n85 28 8:2 / /boot rw - ext4 /dev/sda2 rw\n")
            .File("/lib/modules/6.12.117+deb13-amd64/modules.dep", "").Fact("/boot/vmlinuz-6.12.117+deb13-amd64", new(12_000_000, 0, default)).Fact("/boot/initrd.img-6.12.117+deb13-amd64", new(50_000_000, 0, default)).Space("/boot", new(500_000_000, free, 60000, 59000));
        await desk.NothingAsync(Full(20_000_000), RecipeRunOutcome.NeedsAttention, "First /boot needs room.");
        LinuxSample.Require((await desk.LookAsync(Full(20_000_000))).Detail.Contains("/boot", StringComparison.Ordinal) && (await desk.LookAsync(Full(90_000_000))).Confirmation is not null, "With room for one more startup file it is offered.");

        // The kernel that runs and the one that isn't finished both have to stay. Sending a person to remove an old one would lead in a circle.
        static RecordedLinux And(RecordedLinux computer, params string[] kernels) { foreach (string kernel in kernels) computer.File("/lib/modules/" + kernel + "/modules.dep", "").Fact("/boot/vmlinuz-" + kernel, new(12_000_000, 0, default)); return computer; }
        LinuxSample.Require((await desk.LookAsync(And(Full(20_000_000), "6.12.121+deb13-amd64"))).Next is { } stuck && stuck.Contains("nothing that can be removed", StringComparison.Ordinal), "With two kernels it says that none can go.");
        LinuxSample.Require((await desk.LookAsync(And(Full(20_000_000), "6.12.121+deb13-amd64", "6.12.90+deb13.1-amd64"))).Next is { } first && first.Contains("Remove an old kernel first", StringComparison.Ordinal), "With three it says what comes first.");

        // A battery that runs out in the middle leaves more behind than there was before.
        static RecordedLinux Battery(string state, int percent, string scope = "") => Cut(true).Change(Finish, computer => computer.Answer(Dry, ""))
            .File("/sys/class/power_supply/BAT0/uevent", "POWER_SUPPLY_NAME=BAT0\nPOWER_SUPPLY_TYPE=Battery\n" + scope + "POWER_SUPPLY_STATUS=" + state + "\nPOWER_SUPPLY_CAPACITY=" + percent + "\n");
        var empty = Battery("Discharging", 12);
        var refused = await desk.RepairAsync(Cut(false), empty);
        LinuxSample.Require(refused.Repair is { Outcome: RecipeRunOutcome.Blocked, Uncertain: false } && refused.Repair.Detail.Contains("12 percent", StringComparison.Ordinal) && !empty.Asked.Contains(Finish) && desk.Open.Count == 0, "Nothing starts on an empty battery: " + refused.Repair?.Outcome + " " + refused.Repair?.Detail);
        foreach (var fine in new[] { Battery("Charging", 12), Battery("Discharging", 45), Battery("Discharging", 1, "POWER_SUPPLY_SCOPE=Device\n") }) await desk.RepairedAsync(Cut(false), fine, Finish);

        // It failed: the reason is dpkg's own, and the record stays open.
        var failed = await desk.RepairAsync(Cut(false), Cut(true).Change(Finish, _ => { }, 1, "dpkg: error processing package cups (--configure):\n installed cups package post-installation script subprocess returned error exit status 1\nErrors were encountered while processing:\n cups\n"));
        LinuxSample.Require(failed.Repair is { Uncertain: true } && failed.Repair.Detail.Contains("error processing package cups", StringComparison.Ordinal) && desk.Open.Count == 1, "It says which package failed: " + failed.Repair?.Detail);
        await desk.CloseAsync(Cut(true));
        // Another program was faster. dpkg did nothing at all.
        var busy = await desk.RepairAsync(Cut(false), Cut(true).Change(Finish, _ => { }, 2, "dpkg: error: dpkg frontend lock was locked by another process with pid 812\n"));
        LinuxSample.Require(busy.Repair is { Outcome: RecipeRunOutcome.Blocked, Uncertain: false } && desk.Open.Count == 0, "A lock means that nothing was changed: " + busy.Repair?.Outcome + " " + busy.Repair?.Detail);
    }
}
