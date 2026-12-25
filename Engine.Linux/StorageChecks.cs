using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace KillerBench.Engine.Linux;

/// <summary>Disks and file systems.</summary>
internal static partial class StorageChecks
{
    private const string Area = "Storage";
    /// <summary>A disk is too full when less than this share and less than this amount is left.</summary>
    private const double LowShare = 0.05, FewEntriesShare = 0.01;
    private const ulong LowBytes = 10_000_000_000;
    private const double FullPoolPercent = 90;

    public static IReadOnlyList<LinuxCheck> All { get; } =
    [
        new("storage.space", Area, "Disk space", SpaceAsync),
        new("storage.boot", Area, "Room for new kernels", BootSpaceAsync),
        new("storage.errors", Area, "File systems", ErrorsAsync),
        new("storage.health", Area, "Drive health", HealthAsync),
        new("storage.raid", Area, "RAID and LVM", RaidAsync) { Access = CheckAccess.Password },
        new("storage.fstab", Area, "Mount list", MountListAsync),
        new("storage.snapshots", Area, "Snapshots", SnapshotsAsync) { Access = CheckAccess.Password },
        new("storage.trim", Area, "SSD upkeep", TrimAsync)
    ];

    private static Task<PrimitiveResult> SpaceAsync(ILinuxSystem system, CancellationToken token)
    {
        // The room for kernels has its own check, and a disk that is mounted read-only can't fill up.
        var disks = Mounts.Disks(system).Where(disk => disk.Point != "/boot" && !disk.Options.Contains("ro", StringComparer.Ordinal)).ToArray();
        if (disks.Length == 0) return Task.FromResult(Evidence.Absent($"No disk of this computer is mounted here."));
        var found = new Evidence();
        var rooms = new List<DiskRoom>();
        Phrase? main = null;
        foreach (var disk in disks)
            found.Read(() =>
            {
                var space = system.Space(disk.Point);
                if (disk.Point == "/") main = (Phrase)$"The system disk has {Say.Size(space.Available)} free.";
                int before = found.Count;
                if (space.Available < space.Total * LowShare && space.Available < LowBytes) found.Found(disk.Point, detail: $"{Say.Size(space.Available)} of {Say.Size(space.Total)} free");
                else if (space.FileEntries > 0 && space.FreeFileEntries < space.FileEntries * FewEntriesShare) found.Found(disk.Point, detail: $"{Say.Size(space.Available)} of {Say.Size(space.Total)} free, but almost no room for more files");
                rooms.Add(new(disk.Point, space.Total - Math.Min(space.Free, space.Total), space.Total) { IsFull = found.Count > before });
            });
        var result = found.Result(Sentences($"Every disk has room left.", main), names => $"These are almost full: {names}.", $"See what takes the room, for example with the program Disk Usage, and empty the trash.");
        return Task.FromResult(result with { Disks = rooms.Count > 0 ? [.. rooms.OrderByDescending(room => room.IsFull)] : null });
    }

    private static Task<PrimitiveResult> BootSpaceAsync(ILinuxSystem system, CancellationToken token)
    {
        if (Kernels.Installed(system) is not [.., var newest]) return Task.FromResult(Evidence.Absent($"This system starts without a kernel of its own, as in WSL and in containers."));
        if (!Mounts.Read(system).Any(mount => mount.Point == "/boot")) return Task.FromResult(Evidence.Good($"The kernels are on the same disk as the system."));
        ulong free = system.Space("/boot").Available;
        // The next kernel will be about as large as the newest complete one. When /boot is full, the newest one is the one that couldn't be completed.
        string whole = Kernels.Installed(system).LastOrDefault(kernel => Kernels.StartupFile(system, kernel) is { Whole: true }) ?? newest;
        ulong needed = (ulong)new[] { "/boot/vmlinuz-" + whole }.Concat(Kernels.StartupFiles(whole)).Sum(file => system.Facts(file)?.Size ?? 0);
        if (needed == 0) throw new IncompleteException($"The files of kernel {Exact(whole)} aren't in {Exact("/boot")}, so the size of the next one isn't known.");
        return Task.FromResult(free >= needed ? Evidence.Good($"{Exact("/boot")} has {Say.Size(free)} free. A kernel takes {Say.Size(needed)}.")
            : Evidence.Bad($"{Exact("/boot")} has only {Say.Size(free)} free. A kernel takes {Say.Size(needed)}, so the next one won't fit.", PackageManager.Of(system) switch
            {
                PackageKind.Apt => (Phrase)$"Remove kernels that aren't needed anymore with: {Exact("sudo apt autoremove --purge")}",
                PackageKind.Dnf => (Phrase)$"Remove old kernels with: {Exact("sudo dnf remove --oldinstallonly --limit=2")}",
                PackageKind.Zypper => (Phrase)$"Remove old kernels with: {Exact("sudo zypper purge-kernels")}",
                _ => (Phrase)$"Remove old kernels."
            }));
    }

    private static Task<PrimitiveResult> ErrorsAsync(ILinuxSystem system, CancellationToken token)
    {
        var disks = Mounts.Disks(system);
        if (disks.Count == 0) return Task.FromResult(Evidence.Absent($"No disk of this computer is mounted here."));
        var found = new Evidence();
        foreach (var disk in disks)
        {
            // Asked for as writable and read-only now: that is what the kernel does after an error.
            bool stopped = disk.Options.Contains("rw", StringComparer.Ordinal) && disk.DiskOptions.Contains("ro", StringComparer.Ordinal) || disk.DiskOptions.Contains("emergency_ro", StringComparer.Ordinal);
            if (stopped) found.Found(disk.Point, $"{Exact(disk.Point)} (now read-only)", $"The kernel stopped writing to it after an error");
        }
        found.Read(() =>
        {
            foreach (string disk in system.List("/sys/fs/ext4"))
            {
                string file = "/sys/fs/ext4/" + disk + "/errors_count";
                if (system.Exists(file) && long.Parse(system.ReadText(file), CultureInfo.InvariantCulture) is > 0 and var errors) found.Found(disk, detail: Plural(errors, $"{1} error", $"{errors} errors"));
            }
        });
        if (disks.Any(disk => disk.Type == "btrfs")) found.Read(() => Btrfs(system, found));
        return Task.FromResult(found.Result($"No file system has recorded an error.", names => $"These file systems recorded errors: {names}.",
            $"Back up what matters first. Then have the file system checked while it isn't in use, for example from a live USB stick."));
    }

    // Btrfs counts for each disk and never forgets by itself.
    private static void Btrfs(ILinuxSystem system, Evidence found)
    {
        bool counted = false;
        foreach (string id in system.List("/sys/fs/btrfs"))
            foreach (string disk in system.List("/sys/fs/btrfs/" + id + "/devinfo"))
            {
                string file = "/sys/fs/btrfs/" + id + "/devinfo/" + disk + "/error_stats";
                if (!system.Exists(file)) continue;
                counted = true;
                string[] errors = [.. system.ReadText(file).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.Split(' ')).Where(words => words[1] != "0").Select(words => words[1] + " " + words[0].Replace("_errs", "", StringComparison.Ordinal))];
                Phrase name = system.List("/sys/fs/btrfs/" + id + "/devices") is [var only] ? (Phrase)$"Btrfs on {Exact(only)}" : (Phrase)$"Btrfs disk {Exact(disk)}";
                if (errors.Length > 0) found.Found(id + "/" + disk, name, $"Errors: {List(errors)}");
            }
        if (!counted) throw new IncompleteException($"This kernel doesn't show the error counters of Btrfs.");
    }

    // UDisks2 reads the drives as root and lets everyone ask for the result.
    private static async Task<PrimitiveResult> HealthAsync(ILinuxSystem system, CancellationToken token)
    {
        const string Service = "org.freedesktop.UDisks2";
        var call = new ToolCall("busctl", "--json=short", "call", Service, "/org/freedesktop/UDisks2", "org.freedesktop.DBus.ObjectManager", "GetManagedObjects") { Expected = [0, 1] };
        var answer = await system.RunAsync(call, token).ConfigureAwait(false);
        if (answer.ExitCode != 0)
        {
            if (answer.Error.Contains("not provided by any", StringComparison.Ordinal) || answer.Error.Contains("not activatable", StringComparison.Ordinal))
                throw new IncompleteException($"The health of the drives comes from UDisks2, which isn't installed.");
            (call with { Expected = [0] }).Accept(answer);
        }
        using var objects = JsonDocument.Parse(answer.Output);
        var found = new Evidence();
        int read = 0, silent = 0;
        foreach (var thing in objects.RootElement.GetProperty("data")[0].EnumerateObject())
        {
            if (!thing.Value.TryGetProperty(Service + ".Drive", out var drive)) continue;
            Phrase name = drive.GetProperty("Model").GetProperty("data").GetString() is { Length: > 0 } model ? Exact(model) : (Phrase)$"A drive without a name";
            if (thing.Value.TryGetProperty(Service + ".Drive.Ata", out var ata) && Data(ata, "SmartSupported").GetBoolean())
            {
                if (!Data(ata, "SmartEnabled").GetBoolean() || Data(ata, "SmartUpdated").GetUInt64() == 0) { found.Missed($"{name} hasn't reported its health yet."); silent++; continue; }
                read++;
                long sectors = Data(ata, "SmartNumBadSectors").GetInt64();
                int failing = Data(ata, "SmartNumAttributesFailing").GetInt32();
                if (Data(ata, "SmartFailing").GetBoolean()) found.Found(name.English, name, $"The drive says that it is failing");
                else if (sectors > 0) found.Found(name.English, name, Plural(sectors, $"{1} bad sector", $"{sectors} bad sectors"));
                else if (failing > 0) found.Found(name.English, name, $"Values that are past their limit: {failing}");
            }
            else if (thing.Value.TryGetProperty(Service + ".NVMe.Controller", out var nvme))
            {
                if (Data(nvme, "SmartUpdated").GetUInt64() == 0) { found.Missed($"{name} hasn't reported its health yet."); silent++; continue; }
                read++;
                Phrase[] warnings = [.. Data(nvme, "SmartCriticalWarning").EnumerateArray().Select(warning => warning.GetString() switch
                {
                    "spare" => (Phrase)$"its spare room is used up", "temperature" => (Phrase)$"it is too hot or too cold", "degraded" => (Phrase)$"it has become unreliable",
                    "readonly" => (Phrase)$"it can only be read now", "volatile_mem" => (Phrase)$"its memory backup failed", null => (Phrase)$"it doesn't say why", var other => Exact(other)
                })];
                if (warnings.Length > 0) found.Found(name.English, name, $"The drive warns: {List(warnings)}");
            }
        }
        if (read + silent == 0) return Evidence.Absent($"No drive here reports its health. That is normal in a virtual computer and for many USB drives.");
        return found.Result($"Every drive that reports its health is fine.", names => $"These drives report trouble: {names}.", $"Back up everything on them now, then replace them.");

        static JsonElement Data(JsonElement values, string name) => values.GetProperty(name).GetProperty("data");
    }

    private static async Task<PrimitiveResult> RaidAsync(ILinuxSystem system, CancellationToken token)
    {
        var found = new Evidence();
        bool any = false;
        if (system.Exists("/proc/mdstat"))
            found.Read(() =>
            {
                foreach (Match raid in SoftwareRaid().Matches(system.ReadText("/proc/mdstat")))
                {
                    any = true;
                    string name = raid.Groups[1].Value, members = raid.Groups[3].Value;
                    if (raid.Groups[2].Value != "active") found.Found(name, detail: $"It isn't running");
                    else if (members.Contains('_')) found.Found(name, detail: raid.Value.Contains("recovery", StringComparison.Ordinal) ? (Phrase)$"A disk is missing. It is being rebuilt right now" : (Phrase)$"A disk is missing");
                }
            });
        // Plain volumes have no copy that can fall behind and no pool that can fill up. The parts of the others have names of their own.
        string[] parts = ["_rimage_", "_mimage_", "_tdata", "_cdata", "_cvol", "_vdata", "-cow"];
        if (system.List("/sys/block").Where(disk => disk.StartsWith("dm-", StringComparison.Ordinal)).Select(disk => "/sys/block/" + disk + "/dm/name").Any(file => system.Exists(file) && parts.Any(system.ReadText(file).Contains)))
        {
            any = true;
            if (!system.IsRoot) found.Missed($"The state of LVM can only be read as root.");
            else await found.ReadAsync(() => LvmAsync(system, found, token)).ConfigureAwait(false);
        }
        if (!any && found.Count == 0) return Evidence.Absent($"This computer has no RAID and no LVM pool.");
        return found.Result($"Every RAID and every LVM pool is complete.", names => $"These need attention: {names}.", $"Back up what matters before you change anything. See the details with: {Exact("cat /proc/mdstat")}, or with: {Exact("sudo lvs")}");
    }

    private static async Task LvmAsync(ILinuxSystem system, Evidence found, CancellationToken token)
    {
        var answer = await system.RunAsync(new("lvs", "--reportformat", "json", "--options", "vg_name,lv_name,lv_attr,data_percent,metadata_percent"), token).ConfigureAwait(false);
        using var report = JsonDocument.Parse(answer.Output);
        foreach (var volume in report.RootElement.GetProperty("report").EnumerateArray().SelectMany(group => group.GetProperty("lv").EnumerateArray()))
        {
            string name = Text("vg_name") + "/" + Text("lv_name"), state = Text("lv_attr");
            // The first letter is the kind of volume, the ninth its health.
            Phrase? wrong = state[8] switch { 'p' => (Phrase)$"A disk is missing", 'r' => (Phrase)$"Writing to one of its disks failed", 'F' => (Phrase)$"It has failed", 'D' => (Phrase)$"It has no room left", 'M' => (Phrase)$"It can only be read now", _ => null };
            double full = Math.Max(Percent("data_percent"), Percent("metadata_percent"));
            if (wrong is not null) found.Found(name, detail: wrong);
            else if (state[0] is 't' or 's' or 'S' && full >= FullPoolPercent) found.Found(name, detail: $"It is {full:0} percent full");

            string Text(string property) => volume.GetProperty(property).GetString() ?? "";
            double Percent(string property) => Text(property) is { Length: > 0 } number ? double.Parse(number, CultureInfo.InvariantCulture) : 0;
        }
    }

    // findmnt --verify would do this, but it crashes on a line that is cut off, and that is the worst mistake of all.
    private static async Task<PrimitiveResult> MountListAsync(ILinuxSystem system, CancellationToken token)
    {
        if (!system.Exists("/etc/fstab")) return Evidence.Good($"This system has no mount list, so nothing in it can be wrong.");
        var found = new Evidence();
        var entries = new List<(Phrase Line, string Source, string Point, string Type)>();
        string[] lines = system.ReadText("/etc/fstab").Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string text = lines[i].Trim();
            if (text.Length == 0 || text.StartsWith('#')) continue;
            Phrase number = $"line {i + 1}";
            string[] parts = text.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3) { found.Found(number.English, number, $"Something is missing: {Exact(text)}"); continue; }
            // The system starts without these.
            string[] options = parts.Length > 3 ? parts[3].Split(',') : [];
            if (options.Contains("nofail", StringComparer.Ordinal) || options.Contains("noauto", StringComparer.Ordinal)) continue;
            entries.Add((number, Mounts.Unescape(parts[0].Replace("\"", "", StringComparison.Ordinal)), Mounts.Unescape(parts[1]), parts[2]));
        }
        var types = new Dictionary<string, string>(StringComparer.Ordinal);
        if (entries.Any(entry => Link(entry.Source) is not null || entry.Source.StartsWith("/dev/", StringComparison.Ordinal)))
            await found.ReadAsync(async () =>
            {
                using var disks = JsonDocument.Parse((await system.RunAsync(new("lsblk", "--json", "--output", "PATH,UUID,LABEL,PARTUUID,PARTLABEL,FSTYPE"), token).ConfigureAwait(false)).Output);
                Collect(disks.RootElement.GetProperty("blockdevices"));
            }).ConfigureAwait(false);
        bool links = system.List("/dev/disk/by-uuid").Count > 0;
        foreach (var (line, source, point, type) in entries)
        {
            string? link = Link(source), disk = source;
            if (link is not null)
            {
                if (!links) { found.Missed($"This system doesn't list its disks by name, so the mount list can't be compared with them."); continue; }
                if (!system.Exists(link)) { found.Found(line.English, line, $"{Exact(point)}: there is no disk with {Exact(source)}"); continue; }
                disk = system.LinkTarget(link) is { } target ? "/dev/" + target.Split('/')[^1] : null;
            }
            // A swap file or a folder that is mounted a second time.
            else if (source.StartsWith('/') && !source.StartsWith("//", StringComparison.Ordinal) && !system.Exists(source)) { found.Found(line.English, line, $"{Exact(point)}: there is no {Exact(source)}"); continue; }
            if (disk is not null && types.TryGetValue(disk, out string? real) && !Fits(type, real)) found.Found(line.English, line, $"{Exact(point)}: the list says {Exact(type)}, and the disk has {Exact(real)}");
        }
        return found.Result($"Every disk in the mount list is there.", names => $"The mount list {Exact("/etc/fstab")} has mistakes that can keep the computer from starting: {names}.",
            $"Correct the line in {Exact("/etc/fstab")}. If the computer should start without that disk, add {Exact("nofail")} to its options.");

        void Collect(JsonElement disks)
        {
            foreach (var disk in disks.EnumerateArray())
            {
                if (disk.GetProperty("path").GetString() is { } path && disk.GetProperty("fstype").GetString() is { } type) types[path] = type;
                if (disk.TryGetProperty("children", out var children)) Collect(children);
            }
        }
    }

    private static string? Link(string source)
    {
        string[] parts = source.Split('=', 2);
        return parts.Length == 2 && parts[0] is "UUID" or "LABEL" or "PARTUUID" or "PARTLABEL" ? "/dev/disk/by-" + parts[0].ToLowerInvariant() + "/" + Encode(parts[1]) : null;
    }

    // The names of these links keep only harmless characters. The others are written as \x20.
    private static string Encode(string name)
    {
        var result = new StringBuilder(name.Length);
        foreach (char letter in name)
            if (char.IsAsciiLetterOrDigit(letter) || letter > 127 || "#+-.:=@_".Contains(letter)) result.Append(letter);
            else result.Append("\\x").Append(((int)letter).ToString("x2", CultureInfo.InvariantCulture));
        return result.ToString();
    }

    // One driver can read more than one kind, and never the newer kind with the older name.
    private static bool Fits(string listed, string real) => listed.Split(',').Any(type => type == real || type is "auto" or "none" || type.StartsWith("fuse", StringComparison.Ordinal)
        || type == "ext4" && real is "ext2" or "ext3" || type == "ext3" && real == "ext2" || type == "msdos" && real == "vfat"
        || type.Contains("ntfs", StringComparison.Ordinal) && real == "ntfs" || type.StartsWith("exfat", StringComparison.Ordinal) && real == "exfat" || type == "swap" && real is "swsuspend" or "swap");

    private static async Task<PrimitiveResult> SnapshotsAsync(ILinuxSystem system, CancellationToken token)
    {
        bool snapper = system.HasTool("snapper"), timeshift = system.HasTool("timeshift");
        if (!snapper && !timeshift) return Evidence.Absent($"Neither Snapper nor Timeshift is installed.");
        Phrase? setUp = null;
        if (snapper && system.List("/etc/snapper/configs") is [_, ..] plans)
        {
            var answer = await system.RunAsync(new("snapper", "--machine-readable", "csv", "--iso", "--config", plans.Contains("root", StringComparer.Ordinal) ? "root" : plans[0], "list", "--columns", "number,date"), token).ConfigureAwait(false);
            // Number 0 is the running system and has no date.
            if (answer.Lines.Skip(1).Select(line => line.Split(',', 2)).LastOrDefault(row => row.Length == 2 && row[1].Length > 0) is { } newest) return Newest("Snapper", newest[1].Trim('"'));
            setUp = (Phrase)$"Snapper is set up and has no snapshot yet.";
        }
        if (timeshift && Disk() is { Length: > 0 })
        {
            // Asking Timeshift itself would mount its disk and write a log.
            string[] names = [.. new[] { "/timeshift/snapshots", "/run/timeshift/backup/timeshift/snapshots" }.SelectMany(system.List).Where(name => TimeshiftName().IsMatch(name)).Order(StringComparer.Ordinal)];
            if (names is [.., var newest]) return Newest("Timeshift", newest[..10] + " " + newest[11..].Replace('-', ':'));
            setUp ??= (Phrase)$"Timeshift is set up. Its snapshots can't be seen, because their disk isn't mounted now.";
        }
        return setUp is not null ? Evidence.Info(setUp) : Evidence.Info($"{Exact(snapper ? "Snapper" : "Timeshift")} is installed, but not set up. There is no snapshot to go back to.");

        static PrimitiveResult Newest(string program, string date) => Evidence.Info($"The newest snapshot to go back to is from {Exact(date)}. {Exact(program)} made it.");

        string? Disk()
        {
            if (!system.Exists("/etc/timeshift/timeshift.json")) return null;
            using var settings = JsonDocument.Parse(system.ReadText("/etc/timeshift/timeshift.json"));
            return settings.RootElement.TryGetProperty("backup_device_uuid", out var disk) ? disk.GetString() : null;
        }
    }

    internal static async Task<PrimitiveResult> TrimAsync(ILinuxSystem system, CancellationToken token)
    {
        string[] others = ["loop", "ram", "zram", "sr", "fd", "dm-", "md"];
        string[] fast = [.. system.List("/sys/block").Where(disk => !others.Any(name => disk.StartsWith(name, StringComparison.Ordinal))).Where(disk => Number(disk, "rotational") == 0 && Number(disk, "discard_max_bytes") > 0)];
        if (fast.Length == 0) return Evidence.Absent($"No drive here needs it.");
        // Btrfs and disks with this option clean up all the time.
        bool waits = Mounts.Disks(system).Any(disk => disk.Type is "ext4" or "xfs" or "btrfs" or "f2fs" && !disk.DiskOptions.Any(option => option.StartsWith("discard", StringComparison.Ordinal))
            && (disk.Source.StartsWith("/dev/mapper/", StringComparison.Ordinal) || fast.Any(name => disk.Source.StartsWith("/dev/" + name, StringComparison.Ordinal))));
        if (!waits) return Evidence.Good($"The SSD is told right away which space is free.");
        var timer = (await system.RunAsync(new("systemctl", "show", "fstrim.timer", "--property=LoadState,ActiveState,UnitFileState"), token).ConfigureAwait(false)).Lines.ToArray();
        if (!timer.Any(line => line.StartsWith("ActiveState=", StringComparison.Ordinal))) throw new FormatException("systemctl show.");
        Phrase wrong = $"Nothing tells the SSD which space is free, so it gets slower over time.";
        return timer.Contains("ActiveState=active") ? Evidence.Good($"The SSD is told every week which space is free.")
            : timer.Contains("LoadState=loaded") ? Evidence.Fixable(wrong, $"Switch the weekly job on with: {Exact("sudo systemctl enable --now fstrim.timer")}")
            : Evidence.Bad(wrong, $"The weekly job {Exact("fstrim.timer")} is locked or isn't installed. It comes with the package {Exact("util-linux")}.");

        long Number(string disk, string value) => long.Parse(system.ReadText("/sys/block/" + disk + "/queue/" + value), CultureInfo.InvariantCulture);
    }

    [GeneratedRegex(@"^(md\S*) : (active|inactive)[^\n]*(?:\n +[^\n\[]*(?:\[\d+/\d+\] \[([U_]+)\])?[^\n]*)*", RegexOptions.Multiline)]
    private static partial Regex SoftwareRaid();

    [GeneratedRegex(@"^\d{4}-\d\d-\d\d_\d\d-\d\d-\d\d$")]
    private static partial Regex TimeshiftName();
}
