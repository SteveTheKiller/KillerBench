using System.IO;
using KillerBench.Engine.Core.Recipes;
using KillerBench.Engine.Linux;

/// <summary>The repairs that make room, and the weekly job for SSDs. The answers are handwritten in the form that the checks were recorded in.</summary>
internal static class LinuxSpaceRepairChecks
{
    internal static async Task RunAsync(string scratch)
    {
        await LogAsync(scratch);
        await CrashFilesAsync(scratch);
        await LeftoversAsync(scratch);
        await SnapAsync(scratch);
        await FlatpakAsync(scratch);
        await TrimAsync(scratch);
        Console.WriteLine("PASS: the Linux log, crash files, trash, previews and old Snap versions are cleared one at a time and only as picked, Flatpak apps are repaired only with the internet there, and the weekly SSD job is switched on; handwritten answers only.");
    }

    private static async Task LogAsync(string scratch)
    {
        const string Id = "system.log-shrink", Folder = "/var/log/journal/0123/", Shrink = "journalctl --rotate --vacuum-size=500M";
        static RecordedLinux Logs(bool root, long archived) => Computer(root).File("/etc/machine-id", "0123\n").Fact("/var/log/journal/4567/system@01.journal", Size(3_000_000_000)).Fact(Folder + "system@01-02.journal", Size(archived)).Fact(Folder + "user-1000@03.journal~", Size(100_000_000)).Fact(Folder + "system.journal", Size(80_000_000)).Fact("/var/log/syslog", Size(2_000_000));
        await using var desk = new RepairSample(scratch, Id, "size");
        var preview = await desk.LookAsync(Logs(false, 5_900_000_000));
        LinuxSample.Require(preview.Choices is [{ Value: "1G", Label: "1 GB" }, { Value: "500M", Label: "500 MB" }, { Value: "200M" }], "Three sizes can be picked: " + preview.Detail);
        LinuxSample.Require((await LinuxSample.CheckAsync(Logs(false, 5_900_000_000), "system.log-size")).Repairs is [Id], "The check names the repair.");
        // Only what is smaller than the log now.
        LinuxSample.Require((await desk.LookAsync(Logs(false, 100_000_000))).Choices is [{ Value: "200M" }], "A size above the present one does nothing, so it isn't there.");
        await desk.NothingAsync(Logs(false, 1_000), RecipeRunOutcome.Clear, "A small log is left alone.");
        // The file that is written right now doesn't count, because the service never deletes it.
        await desk.RepairedAsync(Logs(false, 5_900_000_000), Logs(true, 5_900_000_000).Change(Shrink, computer => computer.Fact(Folder + "system@01-02.journal", Size(400_000_000))), Shrink, "500M");
        await desk.UnprovenAsync(Logs(false, 5_900_000_000), Logs(true, 5_900_000_000).Change(Shrink, _ => { }), "still take 6 GB", "500M");
    }

    private static async Task CrashFilesAsync(string scratch)
    {
        const string Id = "storage.crash-files", Apport = "find /var/crash -mindepth 1 -maxdepth 1 -type f -name *.crash -delete", Core = "find /var/lib/systemd/coredump -mindepth 1 -maxdepth 1 -type f -name core.* -delete";
        static RecordedLinux Crashed(bool root) => Full(Computer(root)).Fact("/var/crash/_usr_bin_app.1000.crash", Size(340_000_000)).Fact("/var/crash/_usr_bin_app.0.crash", Size(60_000_000)).Fact("/var/crash/202612230900/vmcore", Size(9_000_000_000)).Fact("/var/crash/.lock", Size(0))
            .Fact("/var/lib/systemd/coredump/core.app.1000.zst", Size(12_000_000));
        await using var desk = new RepairSample(scratch, Id, "from");
        var preview = await desk.LookAsync(Crashed(false));
        LinuxSample.Require(preview.Choices is [{ Value: "apport", Detail: "2 files, 400 MB" }, { Value: "systemd", Detail: "1 file, 12 MB" }], "Both places can be picked, without what the kernel left: " + string.Join(" | ", (preview.Choices ?? []).Select(item => item.Value + ": " + item.Detail)) + preview.Detail);
        await desk.RepairedAsync(Crashed(false), Crashed(true).Change(Apport, computer => computer.Gone("/var/crash/_usr_bin_app.1000.crash").Gone("/var/crash/_usr_bin_app.0.crash")), Apport, "apport");
        await desk.UnprovenAsync(Crashed(false), Crashed(true).Change(Core, _ => { }), "still there", "systemd");
        await desk.NothingAsync(Full(Computer(false)), RecipeRunOutcome.Clear, "Without crash files there is nothing to clear.");
        LinuxSample.Require((await LinuxSample.CheckAsync(Crashed(false), "storage.space")).Repairs.Contains(Id), "A full disk leads to it.");
    }

    private static async Task LeftoversAsync(string scratch)
    {
        const string Id = "storage.leftovers", Trash = "/home/person/.local/share/Trash", Previews = "/home/person/.cache/thumbnails", Empty = "find " + Trash + " -mindepth 2 -delete";
        static RecordedLinux Used() => Full(Computer(false)).File(Trash + "/files/old/a.txt", "").File(Trash + "/files/b.txt", "").File(Trash + "/info/b.txt.trashinfo", "").File(Previews + "/large/1.png", "")
            .Answer("du --summarize --block-size=1 --one-file-system -- " + Trash, "3400000000\t" + Trash + "\n").Answer("du --summarize --block-size=1 --one-file-system -- " + Previews, "250000000\t" + Previews + "\n");
        void Clears(RecordedLinux computer) => computer.Gone(Trash + "/files/old/a.txt").Gone(Trash + "/files/b.txt").Gone(Trash + "/info/b.txt.trashinfo");
        await using var desk = new RepairSample(scratch, Id, "what");
        var preview = await desk.LookAsync(Used());
        LinuxSample.Require(preview.Choices is [{ Value: "trash", Label: "Trash", Detail: "2 items, 3.4 GB" }, { Value: "previews", Detail: "250 MB" }], "Trash and previews can be picked, with their size: " + string.Join(" | ", (preview.Choices ?? []).Select(item => item.Value + ": " + item.Detail)) + preview.Detail);
        LinuxSample.Require((await LinuxSample.CheckAsync(Used(), "storage.space")).Repairs is [Id], "A full disk leads to it.");
        LinuxSample.Require(LinuxRepairs.Find(Id) is { Personal: true, Undo: null }, "It needs no password, and there is no way back.");
        await desk.RepairedAsync(Used(), Used().Change(Empty, Clears), Empty, "trash");
        await desk.UnprovenAsync(Used(), Used().Change(Empty, computer => computer.Gone(Trash + "/files/b.txt")), "still in it", "trash");
        await desk.NothingAsync(Full(Computer(false)), RecipeRunOutcome.Clear, "An empty trash stays as it is.");
        // The trash can be a link to another disk. What it leads to isn't touched.
        LinuxSample.Require((await desk.LookAsync(Used().Link(Trash, "/mnt/big/Trash"))).Choices is [{ Value: "previews" }], "A linked trash can't be picked.");
    }

    private static async Task SnapAsync(string scratch)
    {
        const string Id = "packages.snap-old", List = "snap list --all", Remove = "snap remove core22 --revision=2010";
        const string Head = "Name    Version   Rev   Tracking       Publisher   Notes\n", Now = "core22  20260805  2045  latest/stable  canonical**  base\n";
        const string Old = "core22  20260612  2010  latest/stable  canonical**  base,disabled\n", Own = "my-app_two  1.0  x1  -  -  disabled,classic\n";
        static RecordedLinux Snaps(bool root) => Computer(root).Answer("snap changes", "ID   Status  Spawn       Ready       Summary\n1    Done    2026-10-05  2026-10-05  Initialize system state\n\n").Answer(List, Head + Old + Now + Own).Fact("/var/lib/snapd/snaps/core22_2010.snap", Size(77_000_000));
        await using var desk = new RepairSample(scratch, Id, "version");
        var preview = await desk.LookAsync(Snaps(false));
        LinuxSample.Require(preview.Choices is [{ Value: "core22_2010", Label: "core22, version 20260612", Detail: "77 MB" }, { Value: "my-app_two_x1" }], "Only the switched-off versions can be picked: " + string.Join(" | ", (preview.Choices ?? []).Select(item => item.Value + ": " + item.Label + ": " + item.Detail)) + preview.Detail);
        LinuxSample.Require((await LinuxSample.CheckAsync(Snaps(false), "packages.snap")).Repairs is [Id], "The check names the repair.");
        await desk.RepairedAsync(Snaps(false), Snaps(true).Change(Remove, computer => computer.Answer(List, Head + Now + Own)), Remove, "core22_2010");
        const string Second = "snap remove my-app_two --revision=x1";
        await desk.RepairedAsync(Snaps(false), Snaps(true).Change(Second, computer => computer.Answer(List, Head + Old + Now)), Second, "my-app_two_x1");
        await desk.UnprovenAsync(Snaps(false), Snaps(true).Change(Remove, _ => { }), "still there", "core22_2010");
        // The old version is in use again since the person looked.
        var root = Snaps(true).Answer(List, Head + Old.Replace(",disabled", "", StringComparison.Ordinal) + Now.Replace("base", "base,disabled", StringComparison.Ordinal)).Change(Remove, _ => { });
        var answer = await desk.RepairAsync(Snaps(false), root, "core22_2010");
        LinuxSample.Require(answer.Repair is { Outcome: not RecipeRunOutcome.Repaired, Uncertain: false } && !root.Asked.Contains(Remove), "A version that is in use now is never removed: " + answer.Repair?.Detail);
        await desk.NothingAsync(Snaps(false).Answer(List, Head + Now), RecipeRunOutcome.Clear, "Without an old version there is nothing to remove.");
    }

    // The person's own apps and those of the system are two repairs, because only one of them needs the password.
    private static async Task FlatpakAsync(string scratch)
    {
        const string Lookup = "getent ahosts example.com", Found = "93.184.215.14   STREAM example.com\n";
        foreach (var (id, own, run, repair) in new[] { ("packages.flatpak-repair-own", true, LinuxPackageChecks.OwnApps, "flatpak repair --user"), ("packages.flatpak-repair", false, LinuxPackageChecks.SystemApps, "flatpak repair --system") })
        {
            RecordedLinux Damaged(bool root) => LinuxPackageChecks.Flatpaks(Computer(root && !own)).Answer(run, LinuxPackageChecks.FlatpakRun, 0, LinuxPackageChecks.FlatpakDamage).Answer(Lookup, Found);
            await using var desk = new RepairSample(scratch, id);
            LinuxSample.Require((await LinuxSample.CheckAsync(Damaged(false), "packages.flatpak")).Repairs is [var named] && named == id, "The check names " + id + " and not the other one.");
            LinuxSample.Require(LinuxRepairs.Find(id)!.Personal == own, id + " asks for a password only when it needs one.");
            await desk.RepairedAsync(Damaged(false), Damaged(true).Change(repair, computer => computer.Answer(run, LinuxPackageChecks.FlatpakRun)), repair);
            // It ended with 0, but the download failed and took the app out of the store.
            await desk.UnprovenAsync(Damaged(false), Damaged(true).Change(repair, computer => computer.Answer(run, LinuxPackageChecks.FlatpakRun.Replace("[2/2] Verifying flathub:runtime/org.gnome.Platform/x86_64/49\u2026\n", "", StringComparison.Ordinal))), "org.gnome.Platform");
            await desk.NothingAsync(Damaged(false).Answer(Lookup, "", 2).Answer("ip -j route show default", "[]").Answer("ip -j -6 route show default", "[]"), RecipeRunOutcome.NeedsAttention, "Without the internet it would leave the app incomplete.");
            await desk.NothingAsync(LinuxPackageChecks.Flatpaks(Computer(false)), RecipeRunOutcome.Clear, "Complete apps are left alone.");
        }
    }

    private static async Task TrimAsync(string scratch)
    {
        const string Id = "storage.trim-weekly", Timer = "systemctl show fstrim.timer --property=LoadState,ActiveState,UnitFileState", Next = "systemctl show fstrim.timer --property=ActiveState,UnitFileState,NextElapseUSecRealtime", On = "systemctl enable --now fstrim.timer";
        static RecordedLinux Ssd(bool root) => Computer(root).File("/proc/self/mountinfo", "80 65 259:2 / / rw,relatime - ext4 /dev/nvme0n1p2 rw,errors=remount-ro\n").File("/sys/block/nvme0n1/queue/rotational", "0\n").File("/sys/block/nvme0n1/queue/discard_max_bytes", "2199023255040\n")
            .Answer(Timer, "LoadState=loaded\nActiveState=inactive\nUnitFileState=disabled\n").Answer(Next, "NextElapseUSecRealtime=\nActiveState=inactive\nUnitFileState=disabled\n");
        await using var desk = new RepairSample(scratch, Id);
        LinuxSample.Require((await LinuxSample.CheckAsync(Ssd(false), "storage.trim")).Repairs is [Id], "The check names the repair.");
        // Right after it was switched on, the job may run first and name its next time afterwards.
        await desk.RepairedAsync(Ssd(false), Ssd(true).Change(On, computer => { computer.Answer(Next, "NextElapseUSecRealtime=\nActiveState=active\nUnitFileState=enabled\n"); computer.AfterWaiting(2, later => later.Answer(Next, "NextElapseUSecRealtime=Mon 2026-12-28 00:12:33 CET\nActiveState=active\nUnitFileState=enabled\n")); }), On);
        // It runs now, but not after the next start.
        await desk.UnprovenAsync(Ssd(false), Ssd(true).Change(On, computer => computer.Answer(Next, "NextElapseUSecRealtime=Mon 2026-12-28 00:12:33 CET\nActiveState=active\nUnitFileState=disabled\n")), "isn't switched on");
        await desk.NothingAsync(Ssd(false).Answer(Timer, "LoadState=not-found\nActiveState=inactive\nUnitFileState=\n"), RecipeRunOutcome.NeedsAttention, "What isn't installed can't be switched on.");
        await desk.NothingAsync(Ssd(false).Answer(Timer, "LoadState=masked\nActiveState=inactive\nUnitFileState=masked\n"), RecipeRunOutcome.NeedsAttention, "What someone locked stays locked.");
        await desk.NothingAsync(Ssd(false).Answer(Timer, "LoadState=loaded\nActiveState=active\nUnitFileState=enabled\n"), RecipeRunOutcome.Clear, "What is on stays on.");
    }

    private static FileFacts Size(long bytes) => new(bytes, 0, default) { Mode = 0x81A4 };
    private static RecordedLinux Computer(bool root) => new RecordedLinux { IsRoot = root, UserId = root ? 0u : 1000u, Home = root ? "/root" : "/home/person" }.File("/etc/os-release", LinuxRepairChecks.Trixie);
    private static RecordedLinux Full(RecordedLinux computer) => computer.File("/proc/self/mountinfo", "80 65 8:2 / / rw,relatime - ext4 /dev/sda2 rw\n").Space("/", new(100_000_000_000, 3_000_000_000, 6_000_000, 5_000_000));
}
