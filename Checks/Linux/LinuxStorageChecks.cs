using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Linux;

/// <summary>Storage and starting up. The mount list, the timer and the names under /sys were recorded on Ubuntu 26.04 in WSL. A virtual computer has no
/// drive health, no RAID and no boot menu, so those samples are handwritten after the manuals until the lab confirms them.</summary>
internal static class LinuxStorageChecks
{
    private const string Root = "80 65 8:48 / / rw,relatime - ext4 /dev/sdd rw,discard,errors=remount-ro,data=ordered\n";
    private const string Noise = "77 80 0:34 / /usr/lib/wsl/drivers ro,nosuid,nodev,noatime - 9p drivers ro,aname=drivers\n82 81 8:48 / /mnt/wslg/distro ro,relatime shared:3 - ext4 /dev/sdd rw,discard\n90 80 7:1 / /snap/core22/2010 ro,nodev shared:9 - squashfs /dev/loop1 ro\n";

    internal static async Task RunAsync()
    {
        await SpaceAsync();
        await BootSpaceAsync();
        await FileSystemsAsync();
        await HealthAsync();
        await RaidAsync();
        await MountListAsync();
        await SnapshotsAsync();
        await TrimAsync();
        await StartupFilesAsync();
        await BootMenuAsync();
        await LastShutdownAsync();
        await SecureBootAsync();
        Console.WriteLine("PASS: Linux storage and starting up: each check finds its problem and stays incomplete when a part can't be read; recorded and handwritten output only.");
    }

    private static RecordedLinux Mounted(string lines) => new RecordedLinux().File("/proc/self/mountinfo", lines + Noise);
    private static RecordedLinux Debian(params string[] kernels)
    {
        var computer = new RecordedLinux();
        foreach (string version in kernels)
            computer.File("/lib/modules/" + version + "/modules.dep", "").Fact("/boot/vmlinuz-" + version, Megabytes(12)).Fact("/boot/initrd.img-" + version, Megabytes(60));
        return computer;
    }
    private static FileFacts Megabytes(double size) => new((long)(size * 1_000_000), 0, default);

    private static async Task SpaceAsync()
    {
        const string Id = "storage.space";
        const ulong GB = 1_000_000_000;
        LinuxSample.Is(await LinuxSample.CheckAsync(Mounted(Root).Space("/", new(1000 * GB, 600 * GB, 65_536_000, 64_000_000)), Id), CheckStatus.Healthy, "600 GB");
        var full = await LinuxSample.CheckAsync(Mounted(Root + "95 80 8:33 / /mnt/my\\040disk rw - xfs /dev/sdc1 rw\n").Space("/", new(100 * GB, 3 * GB, 6_000_000, 5_000_000)).Space("/mnt/my disk", new(4000 * GB, 90 * GB, 0, 0)), Id);
        LinuxSample.Is(full, CheckStatus.Problem, "/");
        LinuxSample.Require(full.Items is [{ Value: "/", Detail: "3 GB of 100 GB free" }], "Only the full disk is named: " + full.Items.Count);
        // Part of a disk is kept for root. A normal account can't use it, and it isn't used either.
        var kept = await LinuxSample.CheckAsync(Mounted(Root).Space("/", new(1000 * GB, 600 * GB, 65_536_000, 64_000_000) { Free = 650 * GB }), Id);
        LinuxSample.Require(kept.Disks is [{ Used: 350 * GB, Total: 1000 * GB }] && kept.Detail.Contains("600 GB", StringComparison.Ordinal), "What is kept for root doesn't count as used: " + string.Join(", ", kept.Disks ?? []) + ", " + kept.Detail);
        // The bars in the window show every disk that was read, the full ones first.
        LinuxSample.Require(full.Disks is [{ Name: "/", Total: 100 * GB, Used: 97 * GB, IsFull: true }, { Name: "/mnt/my disk", Total: 4000 * GB, Used: 3910 * GB, IsFull: false }], "Every disk says how full it is: " + string.Join(", ", full.Disks ?? []));
        var files = await LinuxSample.CheckAsync(Mounted(Root).Space("/", new(100 * GB, 60 * GB, 6_000_000, 1200)), Id);
        LinuxSample.Is(files, CheckStatus.Problem);
        LinuxSample.Require(files.Items[0].Detail?.Contains("no room for more files", StringComparison.Ordinal) == true, "A disk can be full of files: " + files.Items[0].Detail);
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux(), Id), CheckStatus.Incomplete);
    }

    private static async Task BootSpaceAsync()
    {
        const string Id = "storage.boot";
        const string Own = "85 80 8:2 / /boot rw,relatime shared:4 - ext4 /dev/sda2 rw\n";
        static RecordedLinux With(string mounts, params string[] kernels) => Debian(kernels).File("/proc/self/mountinfo", mounts);
        LinuxSample.Is(await LinuxSample.CheckAsync(With(Root), Id), CheckStatus.NotPresent);
        LinuxSample.Is(await LinuxSample.CheckAsync(With(Root, "7.0.0-56-generic"), Id), CheckStatus.Healthy, "same disk");
        LinuxSample.Is(await LinuxSample.CheckAsync(With(Root + Own, "7.0.0-9-generic", "7.0.0-56-generic").Space("/boot", new(1_000_000_000, 300_000_000, 60000, 59000)), Id), CheckStatus.Healthy, "300 MB");
        LinuxSample.Is(await LinuxSample.CheckAsync(With(Root + Own, "7.0.0-9-generic", "7.0.0-56-generic").Space("/boot", new(500_000_000, 40_000_000, 60000, 59000)), Id), CheckStatus.Problem, "40 MB", "72 MB");
        // An update that found no room leaves the newest kernel without its startup file, or with a part of it. That small kernel says nothing about the next one. Seen on Debian 13.
        RecordedLinux Unfinished() => With(Root + Own, "7.0.0-9-generic", "7.0.0-56-generic").Space("/boot", new(500_000_000, 17_100_000, 60000, 59000)).Gone("/boot/initrd.img-7.0.0-56-generic");
        LinuxSample.Is(await LinuxSample.CheckAsync(Unfinished(), Id), CheckStatus.Problem, "17.1 MB", "72 MB");
        LinuxSample.Is(await LinuxSample.CheckAsync(Unfinished().Fact("/boot/initrd.img-7.0.0-56-generic", new(5000, 0, default)), Id), CheckStatus.Problem, "17.1 MB", "72 MB");
    }

    private static async Task FileSystemsAsync()
    {
        const string Id = "storage.errors";
        const string Btrfs = "80 65 0:27 /@ / rw,relatime - btrfs /dev/sda3 rw,space_cache=v2,subvol=/@\n";
        LinuxSample.Is(await LinuxSample.CheckAsync(Mounted(Root).File("/sys/fs/ext4/sdd/errors_count", "0\n"), Id), CheckStatus.Healthy);
        var bad = await LinuxSample.CheckAsync(Mounted(Root).File("/sys/fs/ext4/sdd/errors_count", "14\n"), Id);
        LinuxSample.Is(bad, CheckStatus.Problem, "sdd");
        LinuxSample.Require(bad.Items is [{ Detail: "14 errors" }], "The number of errors is shown.");
        // Asked for as writable, and the kernel turned it read-only.
        LinuxSample.Is(await LinuxSample.CheckAsync(Mounted("80 65 8:48 / / rw,relatime - ext4 /dev/sdd ro,errors=remount-ro\n").File("/sys/fs/ext4/sdd/errors_count", "0\n"), Id), CheckStatus.Problem, "read-only");
        // Newer kernels leave the disk writable by name and add a word of their own.
        LinuxSample.Is(await LinuxSample.CheckAsync(Mounted("80 65 8:48 / / rw,relatime - ext4 /dev/sdd rw,errors=remount-ro,emergency_ro\n").File("/sys/fs/ext4/sdd/errors_count", "0\n"), Id), CheckStatus.Problem, "read-only");
        const string Stats = "/sys/fs/btrfs/6d2b/devinfo/1/error_stats";
        LinuxSample.Is(await LinuxSample.CheckAsync(Mounted(Btrfs).File(Stats, "write_errs 0\nread_errs 0\nflush_errs 0\ncorruption_errs 0\ngeneration_errs 0\n"), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Mounted(Btrfs).File(Stats, "write_errs 0\nread_errs 3\nflush_errs 0\ncorruption_errs 12\ngeneration_errs 0\n"), Id), CheckStatus.Problem, "Btrfs");
        LinuxSample.Is(await LinuxSample.CheckAsync(Mounted(Btrfs), Id), CheckStatus.Incomplete, "Btrfs");
    }

    private static async Task HealthAsync()
    {
        const string Id = "storage.health", Ask = "busctl --json=short call org.freedesktop.UDisks2 /org/freedesktop/UDisks2 org.freedesktop.DBus.ObjectManager GetManagedObjects";
        static string Drive(string name, string rest) => """{"type":"a{oa{sa{sv}}}","data":[{"/org/freedesktop/UDisks2/drives/x":{"org.freedesktop.UDisks2.Drive":{"Model":{"type":"s","data":" """.TrimEnd() + name
            + """ "},"Id":{"type":"s","data":"x"}}""".TrimStart() + rest + """},"/org/freedesktop/UDisks2/Manager":{"org.freedesktop.UDisks2.Manager":{"Version":{"type":"s","data":"2.10.1"}}}}]}""";
        static string Ata(string updated, string failing, string sectors) => $$$""","org.freedesktop.UDisks2.Drive.Ata":{"SmartSupported":{"type":"b","data":true},"SmartEnabled":{"type":"b","data":true},"SmartUpdated":{"type":"t","data":{{{updated}}}},"SmartFailing":{"type":"b","data":{{{failing}}}},"SmartNumBadSectors":{"type":"x","data":{{{sectors}}}},"SmartNumAttributesFailing":{"type":"i","data":0}}""";
        static string Nvme(string warnings) => $$$""","org.freedesktop.UDisks2.NVMe.Controller":{"SmartUpdated":{"type":"t","data":1798018918},"SmartCriticalWarning":{"type":"as","data":[{{{warnings}}}]}}""";
        async Task<CheckResult> AskAsync(string answer) => await LinuxSample.CheckAsync(new RecordedLinux().Answer(Ask, answer), Id);

        LinuxSample.Is(await AskAsync(Drive("ST4000DM004", Ata("1798018918", "false", "0"))), CheckStatus.Healthy);
        LinuxSample.Is(await AskAsync(Drive("ST4000DM004", Ata("1798018918", "true", "0"))), CheckStatus.Problem, "ST4000DM004");
        var worn = await AskAsync(Drive("ST4000DM004", Ata("1798018918", "false", "24")));
        LinuxSample.Is(worn, CheckStatus.Problem, "ST4000DM004");
        LinuxSample.Require(worn.Items is [{ Detail: "24 bad sectors" }], "Bad sectors are counted.");
        LinuxSample.Is(await AskAsync(Drive("ST4000DM004", Ata("0", "false", "0"))), CheckStatus.Incomplete, "ST4000DM004");
        LinuxSample.Is(await AskAsync(Drive("Samsung SSD 990", Nvme(""))), CheckStatus.Healthy);
        LinuxSample.Is(await AskAsync(Drive("Samsung SSD 990", Nvme("\"spare\""))), CheckStatus.Problem, "Samsung SSD 990");
        LinuxSample.Is(await AskAsync(Drive("QEMU HARDDISK", "")), CheckStatus.NotPresent);
        // Recorded on Ubuntu and on Fedora: two ways to say that UDisks2 isn't there.
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Answer(Ask, "", 1, "Call failed: The name org.freedesktop.UDisks2 was not provided by any .service files"), Id), CheckStatus.Incomplete, "UDisks2, which isn't installed");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Answer(Ask, "", 1, "Call failed: The name is not activatable"), Id), CheckStatus.Incomplete, "UDisks2, which isn't installed");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Answer(Ask, "", 1, "Call failed: Access denied"), Id), CheckStatus.Incomplete, "Access denied");
    }

    private static async Task RaidAsync()
    {
        const string Id = "storage.raid", Volumes = "lvs --reportformat json --options vg_name,lv_name,lv_attr,data_percent,metadata_percent";
        const string Good = "Personalities : [raid1] [raid6]\nmd0 : active raid1 sdb1[1] sda1[0]\n      976630464 blocks super 1.2 [2/2] [UU]\n      bitmap: 0/8 pages [0KB], 65536KB chunk\n\nunused devices: <none>\n";
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux(), Id), CheckStatus.NotPresent);
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().File("/proc/mdstat", "Personalities : \nunused devices: <none>\n"), Id), CheckStatus.NotPresent);
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().File("/proc/mdstat", Good), Id), CheckStatus.Healthy);
        var degraded = await LinuxSample.CheckAsync(new RecordedLinux().File("/proc/mdstat", Good.Replace("[2/2] [UU]", "[2/1] [U_]", StringComparison.Ordinal)), Id);
        LinuxSample.Is(degraded, CheckStatus.Problem, "md0");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().File("/proc/mdstat", "Personalities : [raid1]\nmd127 : inactive sdb1[1](S)\n      976630464 blocks super 1.2\n\nunused devices: <none>\n"), Id), CheckStatus.Problem, "md127");
        // A plain LVM volume has no copy that can fall behind and no pool that can fill up, so nobody needs a password for it.
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().File("/sys/block/dm-0/dm/name", "vg-root\n"), Id), CheckStatus.NotPresent);
        RecordedLinux Lvm(bool root) => new RecordedLinux { IsRoot = root }.File("/sys/block/dm-0/dm/name", "vg-root\n").File("/sys/block/dm-1/dm/name", "vg-pool_tdata\n");
        LinuxSample.Is(await LinuxSample.CheckAsync(Lvm(false), Id), CheckStatus.Incomplete, "root");
        static string Pool(string attributes, string data) => $$"""{"report":[{"lv":[{"vg_name":"vg","lv_name":"root","lv_attr":"-wi-ao----","data_percent":"","metadata_percent":""},{"vg_name":"vg","lv_name":"pool","lv_attr":"{{attributes}}","data_percent":"{{data}}","metadata_percent":"12.10"}]}]}""";
        LinuxSample.Is(await LinuxSample.CheckAsync(Lvm(true).Answer(Volumes, Pool("twi-aotz--", "41.20")), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Lvm(true).Answer(Volumes, Pool("twi-aotz--", "96.70")), Id), CheckStatus.Problem, "vg/pool");
        LinuxSample.Is(await LinuxSample.CheckAsync(Lvm(true).Answer(Volumes, Pool("rwi-aor-p-", "")), Id), CheckStatus.Problem, "vg/pool");
    }

    private static async Task MountListAsync()
    {
        const string Id = "storage.fstab", Disks = "lsblk --json --output PATH,UUID,LABEL,PARTUUID,PARTLABEL,FSTYPE";
        // A normal account isn't told every UUID here. The links know them all.
        const string Seen = """{"blockdevices":[{"path":"/dev/sda1","uuid":null,"label":null,"partuuid":null,"partlabel":null,"fstype":"vfat"},{"path":"/dev/sda2","uuid":"1111-aaaa","label":"my root","partuuid":"aa-02","partlabel":null,"fstype":"ext4"}]}""";
        static RecordedLinux With(string list) => new RecordedLinux().File("/etc/fstab", "# a comment\n\n" + list).Answer(Disks, Seen).File("/dev/sda2", "")
            .Link("/dev/disk/by-uuid/5B3A-11FF", "../../sda1").Link("/dev/disk/by-uuid/1111-aaaa", "../../sda2").Link("/dev/disk/by-label/my\\x20root", "../../sda2").Link("/dev/disk/by-partuuid/aa-02", "../../sda2");
        LinuxSample.Is(await LinuxSample.CheckAsync(With("UUID=1111-aaaa / ext4 errors=remount-ro 0 1\nUUID=\"5B3A-11FF\" /boot/efi vfat umask=0077 0 1\n/dev/sda2 /again ext4 defaults 0 0\nLABEL=my\\040root /x auto defaults\nPARTUUID=aa-02 /y ext4\ntmpfs /tmp tmpfs defaults 0 0\n//nas/share /mnt/nas cifs credentials=/etc/nas 0 0\n"), Id), CheckStatus.Healthy);
        // The list is read here because findmnt crashed on the last one, on two systems. The UUID in capitals was tried there too: the system doesn't find that disk.
        foreach (string wrong in new[] { "UUID=dead-beef /mnt/data ext4 defaults 0 2", "UUID=1111-AAAA /mnt/data ext4 defaults 0 2", "/dev/sdx9 /mnt/data ext4 defaults 0 2", "LABEL=gone /mnt/data ext4", "UUID=1111-aaaa /mnt/data xfs defaults 0 2", "/dev/sda2 /mnt/data ext3 defaults 0 2", "/swapfile none swap sw 0 0", "broken line" })
        {
            var found = await LinuxSample.CheckAsync(With("UUID=1111-aaaa / ext4 defaults 0 1\n" + wrong + "\n"), Id);
            LinuxSample.Is(found, CheckStatus.Problem, "line 4");
            LinuxSample.Require(found.Items.Count == 1 && found.Items[0].Detail is { Length: > 0 }, wrong + " is explained.");
        }
        LinuxSample.Is(await LinuxSample.CheckAsync(With("UUID=dead-beef /mnt/usb ext4 defaults,nofail 0 2\nUUID=dead-beef /mnt/later ext4 noauto 0 2\n"), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().File("/etc/fstab", "# UNCONFIGURED FSTAB FOR BASE SYSTEM\n"), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux(), Id), CheckStatus.Healthy);
        // Without the links nobody can say whether a disk is there.
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().File("/etc/fstab", "UUID=1111-aaaa / ext4 defaults 0 1\n").Answer(Disks, Seen), Id), CheckStatus.Incomplete);
    }

    private static async Task SnapshotsAsync()
    {
        const string Id = "storage.snapshots";
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux(), Id), CheckStatus.NotPresent);
        // Handwritten after snapper's manual.
        const string List = "snapper --machine-readable csv --iso --config root list --columns number,date";
        static RecordedLinux Snapper() => new RecordedLinux().Tool("snapper").File("/etc/snapper/configs/root", "SUBVOLUME=\"/\"\n");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Tool("snapper"), Id), CheckStatus.Information, "not set up");
        LinuxSample.Is(await LinuxSample.CheckAsync(Snapper().Answer(List, "number,date\n0,\n1,2026-12-01 10:00:00\n2,2026-12-22 08:30:00\n"), Id), CheckStatus.Information, "2026-12-22 08:30:00");
        LinuxSample.Is(await LinuxSample.CheckAsync(Snapper().Answer(List, "", 1, "No permissions."), Id), CheckStatus.Incomplete, "No permissions");
        LinuxSample.Is(await LinuxSample.CheckAsync(Snapper().Answer(List, "number,date\n0,\n"), Id), CheckStatus.Information, "no snapshot yet");
        // Asking Timeshift itself would mount its disk and write a log, so only its files are read. They are handwritten.
        static RecordedLinux Timeshift(string disk) => new RecordedLinux().Tool("timeshift").File("/etc/timeshift/timeshift.json", "{\n  \"backup_device_uuid\" : \"" + disk + "\",\n  \"btrfs_mode\" : \"false\"\n}\n");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Tool("timeshift"), Id), CheckStatus.Information, "not set up");
        LinuxSample.Is(await LinuxSample.CheckAsync(Timeshift(""), Id), CheckStatus.Information, "not set up");
        LinuxSample.Is(await LinuxSample.CheckAsync(Timeshift("1111-aaaa").File("/timeshift/snapshots/2026-12-20_09-00-01/info.json", "{}").File("/timeshift/snapshots/2026-12-21_09-00-01/info.json", "{}"), Id), CheckStatus.Information, "2026-12-21 09:00:01");
        LinuxSample.Is(await LinuxSample.CheckAsync(Timeshift("1111-aaaa"), Id), CheckStatus.Information, "can't be seen");
    }

    private static async Task TrimAsync()
    {
        const string Id = "storage.trim", Timer = "systemctl show fstrim.timer --property=LoadState,ActiveState,UnitFileState";
        static RecordedLinux Ssd(RecordedLinux computer) => computer.File("/sys/block/nvme0n1/queue/rotational", "0\n").File("/sys/block/nvme0n1/queue/discard_max_bytes", "2199023255040\n").File("/sys/block/loop0/queue/rotational", "1\n").File("/sys/block/loop0/queue/discard_max_bytes", "0\n");
        LinuxSample.Is(await LinuxSample.CheckAsync(Mounted(Root).File("/sys/block/sda/queue/rotational", "1\n").File("/sys/block/sda/queue/discard_max_bytes", "0\n"), Id), CheckStatus.NotPresent);
        const string Plain = "80 65 259:2 / / rw,relatime - ext4 /dev/nvme0n1p2 rw,errors=remount-ro\n";
        LinuxSample.Is(await LinuxSample.CheckAsync(Ssd(Mounted(Plain)).Answer(Timer, "LoadState=loaded\nActiveState=active\nUnitFileState=enabled\n"), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Ssd(Mounted(Plain)).Answer(Timer, "LoadState=loaded\nActiveState=inactive\nUnitFileState=disabled\n"), Id), CheckStatus.Problem);
        // Btrfs does it by itself, and so does a disk that is mounted with "discard".
        LinuxSample.Is(await LinuxSample.CheckAsync(Ssd(Mounted("80 65 0:27 /@ / rw - btrfs /dev/nvme0n1p2 rw,ssd,discard=async\n")).Answer(Timer, "LoadState=loaded\nActiveState=inactive\nUnitFileState=disabled\n"), Id), CheckStatus.Healthy);
    }

    private static async Task StartupFilesAsync()
    {
        const string Id = "boot.startup-files";
        LinuxSample.Is(await LinuxSample.CheckAsync(Debian(), Id), CheckStatus.NotPresent);
        LinuxSample.Is(await LinuxSample.CheckAsync(Debian("7.0.0-9-generic", "7.0.0-56-generic"), Id), CheckStatus.Healthy);
        var missing = await LinuxSample.CheckAsync(Debian("7.0.0-9-generic").File("/lib/modules/7.0.0-56-generic/modules.dep", "").Fact("/boot/vmlinuz-7.0.0-56-generic", Megabytes(12)), Id);
        LinuxSample.Is(missing, CheckStatus.Problem, "7.0.0-56-generic");
        LinuxSample.Is(await LinuxSample.CheckAsync(Debian("7.0.0-56-generic").Fact("/boot/initrd.img-7.0.0-56-generic", Megabytes(0)), Id), CheckStatus.Problem, "7.0.0-56-generic");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Fact("/lib/modules/7.0.12-200.fc44.x86_64/vmlinuz", Megabytes(15)).Fact("/boot/initramfs-7.0.12-200.fc44.x86_64.img", Megabytes(35)), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Fact("/lib/modules/6.12.0-160000.9-default/vmlinuz", Megabytes(15)).Fact("/boot/initrd-6.12.0-160000.9-default", Megabytes(35)), Id), CheckStatus.Healthy);
        // A system that starts straight from the EFI folder keeps its files where only root can look.
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Fact("/lib/modules/6.12.0-160000.9-default/vmlinuz", Megabytes(15)).Deny("/boot/efi/loader/entries"), Id), CheckStatus.Incomplete);
    }

    private static async Task BootMenuAsync()
    {
        const string Id = "boot.menu", Menu = "/boot/grub/grub.cfg";
        LinuxSample.Is(await LinuxSample.CheckAsync(Debian(), Id), CheckStatus.NotPresent);
        LinuxSample.Is(await LinuxSample.CheckAsync(Debian("7.0.0-56-generic"), Id), CheckStatus.NotPresent);
        static string Entry(string version) => "menuentry 'Ubuntu, with Linux " + version + "' {\n\tlinux\t/boot/vmlinuz-" + version + " root=UUID=1111 ro\n\tinitrd\t/boot/initrd.img-" + version + "\n}\n";
        LinuxSample.Is(await LinuxSample.CheckAsync(Debian("7.0.0-9-generic", "7.0.0-56-generic").File(Menu, Entry("7.0.0-56-generic") + Entry("7.0.0-9-generic")), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Debian("7.0.0-9-generic", "7.0.0-56-generic").File(Menu, Entry("7.0.0-9-generic")), Id), CheckStatus.Problem, "7.0.0-56-generic");
        // It says which file, and leaves the way to the password to the command line and the window.
        var closed = await LinuxSample.CheckAsync(Debian("7.0.0-56-generic").File(Menu, "").Deny(Menu), Id);
        LinuxSample.Is(closed, CheckStatus.Incomplete, "may not read " + Menu + ".");
        LinuxSample.Require(!closed.Detail.Contains("sudo", StringComparison.Ordinal), "It doesn't send a person to sudo: " + closed.Detail);
        const string Version = "7.0.12-200.fc44.x86_64";
        static RecordedLinux Fedora() => new RecordedLinux().Fact("/lib/modules/" + Version + "/vmlinuz", Megabytes(15)).File("/boot/grub2/grub.cfg", "blscfg\n");
        LinuxSample.Is(await LinuxSample.CheckAsync(Fedora().File("/boot/loader/entries/0123-" + Version + ".conf", "title Fedora Linux\nversion " + Version + "\nlinux /vmlinuz-" + Version + "\ninitrd /initramfs-" + Version + ".img\n"), Id), CheckStatus.Healthy);
        var lost = await LinuxSample.CheckAsync(Fedora().File("/boot/loader/entries/0123-7.0.1-200.fc44.x86_64.conf", "linux /vmlinuz-7.0.1-200.fc44.x86_64\n"), Id);
        LinuxSample.Is(lost, CheckStatus.Problem, Version);
        // Fedora's menu only says that there is a file for each kernel. Writing the menu again doesn't bring one of those back.
        LinuxSample.Require(lost.Next?.EndsWith("sudo kernel-install add " + Version + " /lib/modules/" + Version + "/vmlinuz", StringComparison.Ordinal) == true, "It names what adds a kernel there: " + lost.Next);
        LinuxSample.Require((await LinuxSample.CheckAsync(Fedora().Fact("/lib/modules/7.0.14-200.fc44.x86_64/vmlinuz", Megabytes(15)), Id)).Next?.EndsWith("sudo kernel-install add-all", StringComparison.Ordinal) == true, "For several there is one command.");
        // openSUSE writes the kernels into the menu itself.
        LinuxSample.Require((await LinuxSample.CheckAsync(new RecordedLinux().Fact("/lib/modules/6.12.0-160000.9-default/vmlinuz", Megabytes(15)).File("/boot/grub2/grub.cfg", "menuentry 'openSUSE'\n"), Id)).Next?.EndsWith("sudo grub2-mkconfig -o /boot/grub2/grub.cfg", StringComparison.Ordinal) == true, "There the menu is written again.");
        LinuxSample.Is(await LinuxSample.CheckAsync(Fedora().Deny("/boot/loader/entries"), Id), CheckStatus.Incomplete);
    }

    private static async Task LastShutdownAsync()
    {
        const string Id = "boot.last-shutdown", Boots = "journalctl --list-boots --output=json --no-pager --quiet", End = "journalctl --boot=-1 --lines=30 --output=cat --no-pager --quiet";
        static RecordedLinux Logged() => new RecordedLinux().File("/etc/machine-id", "0123\n").File("/var/log/journal/0123/system.journal", "");
        const string Two = """[{"index":-1,"boot_id":"b735e3d8728742a79939759f6086557f","first_entry":1797287430545695,"last_entry":1797287459374060},{"index":0,"boot_id":"901eff6149b44f6191357c3cb0e41b26","first_entry":1797287537131901,"last_entry":1797287566836108}]""";
        LinuxSample.Is(await LinuxSample.CheckAsync(Logged().Answer(Boots, Two).Answer(End, "Reached target reboot.target - System Reboot.\nShutting down.\nJournal stopped\n"), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Logged().Answer(Boots, Two).Answer(End, "Started session 4 of User person.\nusb 1-2: new high-speed USB device\n"), Id), CheckStatus.Problem, "2026-12-14");
        LinuxSample.Is(await LinuxSample.CheckAsync(Logged().Answer(Boots, """[{"index":0,"boot_id":"901e","first_entry":1797287537131901,"last_entry":1797287566836108}]"""), Id), CheckStatus.Incomplete);
        LinuxSample.Is(await LinuxSample.CheckAsync(Logged().Deny("/var/log/journal/0123/system.journal"), Id), CheckStatus.Incomplete, "log");
    }

    private static async Task SecureBootAsync()
    {
        const string Id = "boot.secure", Setting = "/sys/firmware/efi/efivars/SecureBoot-8be4df61-93ca-11d2-aa0d-00e098032b8c", Drivers = "dkms status";
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux(), Id), CheckStatus.Information, "without UEFI");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().File(Setting, "\u0006\0\0\0\u0001"), Id), CheckStatus.Information, "Secure Boot is on");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().File(Setting, "\u0006\0\0\0\0"), Id), CheckStatus.Information, "Secure Boot is off");
        static RecordedLinux With(string status) => Debian("7.0.0-9-generic", "7.0.0-56-generic").File(Setting, "\u0006\0\0\0\0").Answer(Drivers, status);
        LinuxSample.Is(await LinuxSample.CheckAsync(With("nvidia/580.95.05, 7.0.0-56-generic, x86_64: installed\nnvidia/580.95.05, 7.0.0-9-generic, x86_64: installed\n"), Id), CheckStatus.Information, "nvidia");
        LinuxSample.Is(await LinuxSample.CheckAsync(With("nvidia/580.95.05, 7.0.0-9-generic, x86_64: installed\n"), Id), CheckStatus.Problem, "nvidia/580.95.05", "7.0.0-56-generic");
        LinuxSample.Is(await LinuxSample.CheckAsync(With("v4l2loopback/0.15.0: added\n"), Id), CheckStatus.Problem, "v4l2loopback/0.15.0");
        const string Refused = "journalctl --dmesg --boot --grep=Loading of .*module.* is rejected|unsigned module loading is restricted --lines=1 --output=cat --no-pager --quiet";
        var locked = Debian("7.0.0-56-generic").File(Setting, "\u0006\0\0\0\u0001").Answer(Drivers, "nvidia/580.95.05, 7.0.0-56-generic, x86_64: installed\n").File("/etc/machine-id", "0123\n").File("/var/log/journal/0123/system.journal", "");
        LinuxSample.Is(await LinuxSample.CheckAsync(locked.Answer(Refused, "Loading of unsigned module is rejected\n"), Id), CheckStatus.Problem, "Secure Boot");
        LinuxSample.Is(await LinuxSample.CheckAsync(locked.Answer(Refused, "", 1), Id), CheckStatus.Information, "Secure Boot is on");
        LinuxSample.Is(await LinuxSample.CheckAsync(locked.Deny("/var/log/journal/0123/system.journal"), Id), CheckStatus.Incomplete, "log");
    }
}
