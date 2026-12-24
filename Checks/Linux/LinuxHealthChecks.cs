using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Linux;

/// <summary>System health and signing in. Memory, memory pressure, the answer for "no crash" and the log folders were recorded on Ubuntu 26.04 and Fedora 44. Crashes, hardware
/// errors, security messages and encrypted disks are handwritten after the manuals.</summary>
internal static class LinuxHealthChecks
{
    internal static async Task RunAsync()
    {
        await MemoryAsync();
        await CrashesAsync();
        await HardwareErrorsAsync();
        await LogSizeAsync();
        await SignInFilesAsync();
        await BlockedAsync();
        await EncryptionAsync();
        Console.WriteLine("PASS: Linux system health and signing in: each check finds its problem and stays incomplete when a part can't be read; recorded and handwritten output only.");
    }

    private static RecordedLinux Logged() => new RecordedLinux().File("/etc/machine-id", "0123\n").File("/var/log/journal/0123/system.journal", "");

    private static async Task MemoryAsync()
    {
        const string Id = "system.memory", Killed = "journalctl --dmesg --boot --grep=Killed process --output=cat --no-pager --quiet";
        static RecordedLinux Memory(RecordedLinux computer, long available, long freeSwap, string full) => computer
            .File("/proc/meminfo", $"MemTotal:       16337076 kB\nMemFree:         3168992 kB\nMemAvailable:   {available} kB\nSwapTotal:       4194304 kB\nSwapFree:        {freeSwap} kB\n")
            .File("/proc/pressure/memory", $"some avg10=0.00 avg60=0.00 avg300=0.00 total=2220088\nfull avg10=0.00 avg60={full} avg300=0.00 total=2197238\n");
        LinuxSample.Is(await LinuxSample.CheckAsync(Memory(Logged(), 12609796, 4141512, "0.00").Answer(Killed, "", 1), Id), CheckStatus.Healthy, "12.9 GB of 16.7 GB");
        LinuxSample.Is(await LinuxSample.CheckAsync(Memory(Logged(), 400000, 100000, "0.00").Answer(Killed, "", 1), Id), CheckStatus.Problem, "almost used up");
        // Swap still has room, so nothing is ended yet.
        LinuxSample.Is(await LinuxSample.CheckAsync(Memory(Logged(), 400000, 4141512, "0.00").Answer(Killed, "", 1), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Memory(Logged(), 400000, 4141512, "23.10").Answer(Killed, "", 1), Id), CheckStatus.Problem, "wait for memory");
        LinuxSample.Is(await LinuxSample.CheckAsync(Memory(Logged(), 12609796, 4141512, "0.00").Answer(Killed, "Out of memory: Killed process 4711 (Web Content) total-vm:9123456kB, anon-rss:7000000kB, oom_score_adj:167\nOut of memory: Killed process 4712 (Web Content) total-vm:1kB\n"), Id), CheckStatus.Problem, "Web Content (2 times)");
        // A program that ran against the limit of its own group.
        LinuxSample.Is(await LinuxSample.CheckAsync(Memory(Logged(), 12609796, 4141512, "0.00").Answer(Killed, "Memory cgroup out of memory: Killed process 4711 (java) total-vm:9123456kB\n"), Id), CheckStatus.Problem, "java");
        // Desktops have a second one that acts earlier. The words are from the program on Fedora 44, the names are made up.
        const string Early = "journalctl --boot --unit=systemd-oomd.service --grep=Killed .* due to memory --output=cat --no-pager --quiet";
        LinuxSample.Is(await LinuxSample.CheckAsync(Memory(Logged().File("/usr/lib/systemd/systemd-oomd", ""), 12609796, 4141512, "0.00").Answer(Killed, "", 1)
            .Answer(Early, "Killed /user.slice/user-1000.slice/user@1000.service/app.slice/app-gnome-org.gimp.GIMP-4711.scope due to memory pressure for /user.slice/user-1000.slice/user@1000.service being 65.20% > 50.00% for > 20s with reclaim activity\n"), Id), CheckStatus.Problem, "org.gimp.GIMP");
        LinuxSample.Is(await LinuxSample.CheckAsync(Memory(new RecordedLinux(), 12609796, 4141512, "0.00"), Id), CheckStatus.Incomplete);
        // A kernel without pressure counters can't answer that part, and the rest still counts.
        var older = Logged().File("/proc/meminfo", "MemTotal: 16337076 kB\nMemAvailable: 12609796 kB\nSwapTotal: 0 kB\nSwapFree: 0 kB\n").Answer(Killed, "", 1);
        LinuxSample.Is(await LinuxSample.CheckAsync(older, Id), CheckStatus.Healthy);
    }

    private static async Task CrashesAsync()
    {
        const string Id = "system.crashes", List = "coredumpctl list --json=short --since=-7d --no-pager";
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux(), Id), CheckStatus.NotPresent);
        LinuxSample.Is(await LinuxSample.CheckAsync(Logged().Answer(List, "", 1, "No coredumps found.\n"), Id), CheckStatus.Healthy);
        static string Crash(string program, int process = 4711) => """{"time":1798018918000000,"pid":""" + process + ""","uid":1000,"gid":1000,"sig":11,"corefile":"present","exe":" """.TrimEnd() + program + """ ","size":123}""".TrimStart();
        LinuxSample.Is(await LinuxSample.CheckAsync(Logged().Answer(List, "[" + Crash("/usr/bin/gimp-3.0") + "]"), Id), CheckStatus.Information, "gimp-3.0");
        var often = await LinuxSample.CheckAsync(Logged().Answer(List, "[" + string.Join(",", Enumerable.Range(4711, 3).Select(process => Crash("/usr/lib64/firefox/firefox", process))) + "," + Crash("/usr/bin/gimp-3.0", 5000) + "]"), Id);
        LinuxSample.Is(often, CheckStatus.Problem, "firefox (3 times)");
        // By its number, because the path of a program can hold a person's name.
        LinuxSample.Says(often, "coredumpctl info 4713");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Answer(List, "", 1, "No coredumps found.\n"), Id), CheckStatus.Incomplete, "log");
        // An account outside the log groups sees its own crashes and nobody else's.
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Answer(List, "[" + Crash("/usr/bin/gimp-3.0") + "]"), Id), CheckStatus.Information, "gimp-3.0", "Not everything could be read", "sudo");
        LinuxSample.Is(await LinuxSample.CheckAsync(Logged().Answer(List, "", 1, "Failed to open journal"), Id), CheckStatus.Incomplete, "Failed to open");
        // Ubuntu keeps one report for each program instead.
        static RecordedLinux Ubuntu() => new RecordedLinux().File("/usr/share/apport/apport", "");
        LinuxSample.Is(await LinuxSample.CheckAsync(Ubuntu(), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Ubuntu().Fact("/var/crash/_usr_bin_gimp-3.0.1000.crash", new FileFacts(1, 1000, new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.Zero))), Id), CheckStatus.Information, "gimp-3.0");
        LinuxSample.Is(await LinuxSample.CheckAsync(Ubuntu().Fact("/var/crash/_usr_bin_gimp-3.0.1000.crash", new FileFacts(1, 1000, new DateTimeOffset(2026, 11, 1, 9, 0, 0, TimeSpan.Zero))), Id), CheckStatus.Healthy);
    }

    private static async Task HardwareErrorsAsync()
    {
        const string Id = "system.hardware-errors", Log = "journalctl --dmesg --boot --grep=\\[Hardware Error\\]|(I/O|medium) error, dev --output=cat --no-pager --quiet";
        LinuxSample.Is(await LinuxSample.CheckAsync(Logged().Answer(Log, "", 1), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Logged().Answer(Log, "I/O error, dev sda, sector 123456 op 0x0:(READ) flags 0x80700 phys_seg 1 prio class 2\nI/O error, dev sda, sector 123464 op 0x0:(READ)\n"), Id), CheckStatus.Problem, "sda");
        // An empty disc drive isn't a broken disk.
        LinuxSample.Is(await LinuxSample.CheckAsync(Logged().Answer(Log, "I/O error, dev sr0, sector 0 op 0x0:(READ)\nI/O error, dev fd0, sector 0 op 0x0:(READ)\n"), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Logged().Answer(Log, "mce: [Hardware Error]: CPU 2: Machine Check: 0 Bank 5: be00000000800400\n"), Id), CheckStatus.Problem, "processor");
        LinuxSample.Is(await LinuxSample.CheckAsync(Logged().Answer(Log, "", 1).File("/sys/devices/system/edac/mc/mc0/ce_count", "0\n").File("/sys/devices/system/edac/mc/mc0/ue_count", "2\n").File("/sys/devices/system/edac/mc/power/control", ""), Id), CheckStatus.Problem, "memory");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux(), Id), CheckStatus.Incomplete);
    }

    private static async Task LogSizeAsync()
    {
        const string Id = "system.log-size";
        static FileFacts Size(long bytes) => new(bytes, 0, default);
        static RecordedLinux Logs(long journal, long syslog) => Logged().Fact("/var/log/journal/0123/system@1.journal", Size(journal)).Fact("/var/log/syslog", Size(syslog)).Fact("/var/log/apt/history.log", Size(1000));
        LinuxSample.Is(await LinuxSample.CheckAsync(Logs(856_000_000, 2_000_000), Id), CheckStatus.Healthy, "858 MB");
        LinuxSample.Is(await LinuxSample.CheckAsync(Logs(6_000_000_000, 2_000_000), Id), CheckStatus.Problem, "6 GB");
        var flood = await LinuxSample.CheckAsync(Logs(856_000_000, 3_400_000_000), Id);
        LinuxSample.Is(flood, CheckStatus.Problem, "/var/log/syslog");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux(), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Logs(1000, 1000).Deny("/var/log/journal/0123"), Id), CheckStatus.Incomplete);
    }

    private static async Task SignInFilesAsync()
    {
        const string Id = "system.sign-in-files";
        static FileFacts Owner(uint owner) => new(0, owner, default);
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Fact("/home/person", Owner(1000)).Fact("/home/person/.config", Owner(1000)), Id), CheckStatus.Healthy);
        var blocked = await LinuxSample.CheckAsync(new RecordedLinux().Fact("/home/person", Owner(1000)).Fact("/home/person/.Xauthority", Owner(0)), Id);
        LinuxSample.Is(blocked, CheckStatus.Problem, ".Xauthority");
        LinuxSample.Says(blocked, "sudo chown -R $USER: ~/.Xauthority");
        // Of the home folder only the folder itself, because things in it can belong to someone else on purpose.
        var home = await LinuxSample.CheckAsync(new RecordedLinux().Fact("/home/person", Owner(0)), Id);
        LinuxSample.Is(home, CheckStatus.Problem, "home folder itself");
        LinuxSample.Says(home, "sudo chown $USER: ~");
        LinuxSample.Says(await LinuxSample.CheckAsync(new RecordedLinux().Fact("/home/person", Owner(0)).Fact("/home/person/.config", Owner(0)).Fact("/home/person/.local", Owner(0)).Fact("/home/person/.local/share", Owner(0)), Id), "sudo chown $USER: ~ && sudo chown -R $USER: ~/.config ~/.local");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux(), Id), CheckStatus.Problem, "doesn't exist");
        // With sudo it would look at root's own folder and miss the one that matters.
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux { IsRoot = true, UserId = 0, Home = "/root" }.Fact("/root", Owner(0)), Id), CheckStatus.Incomplete, "without sudo");
    }

    private static async Task BlockedAsync()
    {
        const string Id = "system.blocked", Log = "journalctl --boot --grep=apparmor=\"DENIED\"|avc: +denied --lines=500 --output=cat --no-pager --quiet";
        LinuxSample.Is(await LinuxSample.CheckAsync(Logged(), Id), CheckStatus.NotPresent);
        static RecordedLinux Guarded() => Logged().File("/sys/module/apparmor/parameters/enabled", "Y\n");
        LinuxSample.Is(await LinuxSample.CheckAsync(Logged().File("/sys/module/apparmor/parameters/enabled", "N\n"), Id), CheckStatus.NotPresent);
        LinuxSample.Is(await LinuxSample.CheckAsync(Guarded().Answer(Log, "", 1), Id), CheckStatus.Healthy);
        var denied = await LinuxSample.CheckAsync(Guarded().Answer(Log, "audit: type=1400 audit(1798018918.1:90): apparmor=\"DENIED\" operation=\"open\" class=\"file\" profile=\"snap.firefox.firefox\" name=\"/home/person/private.txt\" pid=1 comm=\"firefox\" requested_mask=\"r\"\naudit: type=1400 audit(1798018919.1:91): apparmor=\"DENIED\" operation=\"open\" profile=\"snap.firefox.firefox\" name=\"/etc/x\" pid=1 comm=\"firefox\"\n"), Id);
        LinuxSample.Is(denied, CheckStatus.Information, "firefox (2 times)");
        LinuxSample.Require(!(denied.Detail + string.Concat(denied.Items.Select(item => item.Detail))).Contains("private", StringComparison.Ordinal), "The names of someone's files stay out of the report.");
        LinuxSample.Is(await LinuxSample.CheckAsync(Logged().File("/sys/fs/selinux/enforce", "1").Answer(Log, "AVC avc:  denied  { read } for  pid=1 comm=\"httpd\" name=\"index.html\" dev=\"sda3\" ino=1 scontext=system_u:system_r:httpd_t:s0 tcontext=unconfined_u:object_r:user_home_t:s0 tclass=file permissive=0\n"), Id), CheckStatus.Information, "httpd");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().File("/sys/fs/selinux/enforce", "1"), Id), CheckStatus.Incomplete);
        // A service that was stopped before its program ran still has its name in brackets. Recorded on Ubuntu 26.04.
        var early = await LinuxSample.CheckAsync(Guarded().Answer(Log, "audit: type=1400 audit(1798018918.1:90): apparmor=\"DENIED\" operation=\"open\" profile=\"x\" name=\"/etc/x\" pid=1 comm=\"(ubuntu-insigh)\"\n"), Id);
        LinuxSample.Require(early.Detail.Contains(": ubuntu-insigh.", StringComparison.Ordinal), "The name comes without brackets: " + early.Detail);
    }

    private static async Task EncryptionAsync()
    {
        const string Id = "system.encryption";
        static RecordedLinux Mounted(string source, string type = "ext4") => new RecordedLinux().File("/proc/self/mountinfo", "80 65 8:48 / / rw,relatime - " + type + " " + source + " rw\n");
        LinuxSample.Is(await LinuxSample.CheckAsync(Mounted("/dev/sda2"), Id), CheckStatus.Information, "isn't encrypted");
        LinuxSample.Is(await LinuxSample.CheckAsync(Mounted("/dev/mapper/luks-1").Link("/dev/mapper/luks-1", "../dm-0").File("/sys/block/dm-0/dm/uuid", "CRYPT-LUKS2-1-luks-1\n"), Id), CheckStatus.Information, "is encrypted");
        // Ubuntu's installer puts LVM on top of the encrypted disk.
        var stacked = Mounted("/dev/mapper/vg-root").Link("/dev/mapper/vg-root", "../dm-1").File("/sys/block/dm-1/dm/uuid", "LVM-abc\n").File("/sys/block/dm-1/slaves/dm-0/dm/uuid", "x").File("/sys/block/dm-0/dm/uuid", "CRYPT-LUKS2-1-disk\n");
        LinuxSample.Is(await LinuxSample.CheckAsync(stacked, Id), CheckStatus.Information, "is encrypted");
        LinuxSample.Is(await LinuxSample.CheckAsync(Mounted("/dev/mapper/vg-root").Link("/dev/mapper/vg-root", "../dm-1").File("/sys/block/dm-1/dm/uuid", "LVM-abc\n").File("/sys/block/dm-1/slaves/sda3/size", "1"), Id), CheckStatus.Information, "isn't encrypted");
        // ZFS encrypts by itself and in another way.
        LinuxSample.Is(await LinuxSample.CheckAsync(Mounted("rpool/ROOT/ubuntu", "zfs"), Id), CheckStatus.Incomplete, "ZFS");
    }
}
