using System.Globalization;

namespace KillerBench.Engine.Linux;

/// <summary>Repairs that make room, and the weekly job that keeps SSDs fast.</summary>
internal static class SpaceRepairs
{
    private const TestedSystems Machines = TestedSystems.Debian13 | TestedSystems.Ubuntu2604, Everywhere = Machines | TestedSystems.Ubuntu2404 | TestedSystems.Fedora44 | TestedSystems.Leap16;
    private const uint KindOfFile = 0xF000, RegularFile = 0x8000;
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(2);

    // As journalctl understands them.
    private static readonly (string Value, Phrase Label, long Bytes)[] LogSizes = [("1G", $"{1} GB", 1L << 30), ("500M", $"{500} MB", 500L << 20), ("200M", $"{200} MB", 200L << 20)];
    // Only files of this name directly in the folder. The kernel puts its own crashes into folders below it, and those are left alone.
    private static readonly (string Value, Phrase Label, string Folder, string Start, string End)[] CrashFolders =
        [("apport", $"Crash reports for the makers", "/var/crash", "", ".crash"), ("systemd", $"Memory of crashed programs", "/var/lib/systemd/coredump", "core.", "")];

    internal static IReadOnlyList<LinuxRepair> All { get; } =
    [
        new("system.log-shrink", "system.log-size", "Shrink the system log", "Deletes the oldest messages until the log has the size that you pick. To keep them, save them first with: sudo journalctl > ~/system-log.txt",
            "the finished parts of the log are below the size you picked", Everywhere, new(LogAsync, (_, size) => new("journalctl", "--rotate", "--vacuum-size=" + size), LogShrunkAsync))
        {
            Choice = new("size", "The size that stays", string.Join('|', LogSizes.Select(size => size.Value))),
            ByHand = (_, size) => "sudo journalctl --rotate --vacuum-size=" + size,
            Risk = RecipeRisk.Destructive,
            InContainers = true
        },
        new("storage.crash-files", "storage.space", "Delete old crash files", "Deletes what the system kept about crashed programs, for good. Their makers may have asked you for it.",
            "no crash file is left there", Everywhere, new(CrashFilesAsync, (_, from) => ClearCall(from), CrashFilesGoneAsync))
        {
            Choice = new("from", "Who kept the files", string.Join('|', CrashFolders.Select(folder => folder.Value))),
            ByHand = (_, from) => "sudo find " + string.Join(' ', ClearCall(from).Arguments.Select(ShellText.Quote)),
            Risk = RecipeRisk.Destructive,
            InContainers = true
        },
        new("storage.leftovers", "storage.space", "Empty the trash or the previews", "Deletes what you pick for good. Previews of pictures are made again when they are needed.",
            "nothing is left in it", Everywhere, new(LeftoversAsync, (system, what) => new("find", system.Home + Leftovers(what), "-mindepth", "2", "-delete"), LeftoversGoneAsync))
        {
            Choice = new("what", "trash or previews", "trash|previews"),
            Risk = RecipeRisk.Destructive,
            Personal = true,
            InContainers = true
        },
        new("storage.trim-weekly", "storage.trim", "Tell the SSD every week which space is free", "Switches on the weekly job fstrim.timer. A few very old SSDs handle it badly.",
            "the job is switched on and has a next run", Machines, new(StorageChecks.TrimAsync, (_, _) => new("systemctl", "enable", "--now", "fstrim.timer"), TrimOnAsync)) { Undo = (_, _) => "sudo systemctl disable --now fstrim.timer" }
    ];

    // Only the folder of this installation. An older one can have left its log behind, and journalctl doesn't touch that.
    private static IEnumerable<(string Name, long Size)> Log(ILinuxSystem system) => HealthChecks.Journal(system, system.ReadText("/etc/machine-id").Trim());

    private static Task<PrimitiveResult> LogAsync(ILinuxSystem system, CancellationToken token)
    {
        long now = Log(system).Sum(file => file.Size);
        ProbeChoice[] sizes = [.. LogSizes.Where(size => size.Bytes < now).Select(size => new ProbeChoice(size.Value, size.Label) { Detail = (Phrase)$"About {Say.Size((ulong)(now - size.Bytes))} become free." })];
        return Task.FromResult(sizes.Length == 0 ? Evidence.Good($"The system log takes only {Say.Size((ulong)now)}.") : Evidence.Fixable($"The system log takes {Say.Size((ulong)now)}.", sizes));
    }

    // The part that is written right now is never deleted, so only the finished ones count. Their names hold an @.
    private static Task<PrimitiveResult> LogShrunkAsync(ILinuxSystem system, string size, CancellationToken token)
    {
        long finished = Log(system).Where(file => file.Name.Contains('@')).Sum(file => file.Size), most = LogSizes.First(known => known.Value == size).Bytes;
        return Task.FromResult(finished <= most ? Evidence.Good($"The finished parts of the log take {Say.Size((ulong)finished)}.") : Evidence.Bad($"The finished parts of the log still take {Say.Size((ulong)finished)}."));
    }

    private static Task<PrimitiveResult> CrashFilesAsync(ILinuxSystem system, CancellationToken token)
    {
        var found = CrashFolders.Select(folder => (folder.Value, folder.Label, Files: CrashFiles(system, folder.Value))).Where(folder => folder.Files.Count > 0).ToArray();
        return Task.FromResult(found.Length == 0 ? Evidence.Good($"No crash file is kept.")
            : Evidence.Fixable($"Crash files take {Say.Size((ulong)found.Sum(folder => folder.Files.Sum()))}.", [.. found.Select(folder => new ProbeChoice(folder.Value, folder.Label) { Detail = (Phrase)$"{Files(folder.Files.Count)}, {Say.Size((ulong)folder.Files.Sum())}" })]));
    }

    private static Task<PrimitiveResult> CrashFilesGoneAsync(ILinuxSystem system, string from, CancellationToken token) =>
        Task.FromResult(CrashFiles(system, from) is { Count: > 0 } left ? Evidence.Bad($"Crash files that are still there: {left.Count}.") : Evidence.Good($"No crash file is left there."));

    private static ToolCall ClearCall(string from)
    {
        var (_, _, folder, start, end) = CrashFolders.First(folder => folder.Value == from);
        return new("find", folder, "-mindepth", "1", "-maxdepth", "1", "-type", "f", "-name", start + "*" + end, "-delete");
    }

    /// <summary>The sizes of the crash files in one of the two folders.</summary>
    private static IReadOnlyList<long> CrashFiles(ILinuxSystem system, string from)
    {
        var (_, _, folder, start, end) = CrashFolders.First(folder => folder.Value == from);
        return [.. system.List(folder).Where(name => name.StartsWith(start, StringComparison.Ordinal) && name.EndsWith(end, StringComparison.Ordinal) && system.LinkTarget(folder + "/" + name) is null)
            .Select(name => system.Facts(folder + "/" + name)).OfType<FileFacts>().Where(file => (file.Mode & KindOfFile) == RegularFile).Select(file => file.Size)];
    }

    private static string Leftovers(string what) => what == "trash" ? "/.local/share/Trash" : "/.cache/thumbnails";

    /// <summary>What lies in the folders below it. The trash keeps the things and what it knows about them apart, and the previews are sorted by size.</summary>
    private static int ItemsIn(ILinuxSystem system, string what) =>
        what == "trash" ? system.List(system.Home + Leftovers(what) + "/files").Count : system.List(system.Home + Leftovers(what)).Sum(folder => system.List(system.Home + Leftovers(what) + "/" + folder).Count);

    private static async Task<PrimitiveResult> LeftoversAsync(ILinuxSystem system, CancellationToken token)
    {
        var found = new List<ProbeChoice>();
        ulong all = 0;
        foreach (var (what, label) in new[] { ("trash", (Phrase)$"Trash"), ("previews", (Phrase)$"Previews of pictures") })
        {
            string folder = system.Home + Leftovers(what);
            int items = ItemsIn(system, what);
            if (items == 0 || system.LinkTarget(folder) is not null) continue;
            // It ends with 1 when it couldn't look into every folder. The number is then a little too small.
            string size = (await system.RunAsync(new("du", "--summarize", "--block-size=1", "--one-file-system", "--", folder) { Expected = [0, 1], Limit = TimeSpan.FromMinutes(2) }, token).ConfigureAwait(false)).Output.Split('\t')[0];
            ulong bytes = ulong.Parse(size, CultureInfo.InvariantCulture);
            all += bytes;
            found.Add(new(what, label) { Detail = what == "trash" ? (Phrase)$"{Items(items)}, {Say.Size(bytes)}" : Say.Size(bytes) });
        }
        return found.Count == 0 ? Evidence.Good($"The trash is empty, and no previews are kept.") : Evidence.Fixable($"Trash and previews take {Say.Size(all)}.", found);
    }

    private static Task<PrimitiveResult> LeftoversGoneAsync(ILinuxSystem system, string what, CancellationToken token) =>
        Task.FromResult(ItemsIn(system, what) is > 0 and var left ? Evidence.Bad($"Things that are still in it: {left}.") : Evidence.Good($"Nothing is left in it."));

    private static async Task<PrimitiveResult> TrimOnAsync(ILinuxSystem system, string nothing, CancellationToken token)
    {
        for (int look = 0; ; look++)
        {
            var timer = ServiceChecks.Blocks((await system.RunAsync(new("systemctl", "show", "fstrim.timer", "--property=ActiveState,UnitFileState,NextElapseUSecRealtime"), token).ConfigureAwait(false)).Output).FirstOrDefault() ?? throw new FormatException("systemctl show.");
            if (timer["ActiveState"] != "active" || timer["UnitFileState"] != "enabled") return Evidence.Bad($"The weekly job isn't switched on for good.");
            if (timer["NextElapseUSecRealtime"].Length > 0) return Evidence.Good($"The weekly job is switched on.");
            // The first run comes right away. Until it is finished, there is no next one.
            if (look == 60) return Evidence.Bad($"The weekly job is switched on, but it has no next run.");
            await system.WaitAsync(Pause, token).ConfigureAwait(false);
        }
    }

    private static Phrase Files(int number) => Plural(number, $"{1} file", $"{number} files");

    private static Phrase Items(int number) => Plural(number, $"{1} item", $"{number} items");
}
