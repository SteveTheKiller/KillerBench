using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Recipes;
using KillerBench.Engine.Linux;

/// <summary>
/// The package repairs of Fedora and openSUSE. The answers were recorded on Fedora 44 (dnf 5.4.1.0) and openSUSE Leap 16.1 (zypper 1.14.101).
/// The broken ones come from the same tools, asked about an altered copy of the package list. What is handwritten says so.
/// </summary>
internal static class LinuxRpmRepairChecks
{
    internal const string Fedora = "ID=fedora\nVERSION_ID=44\n", Leap = "ID=\"opensuse-leap\"\nVERSION_ID=\"16.1\"\n";
    private const string DnfLists = "/var/cache/libdnf5/fedora-cff72538bc9825a4/", ZypperLists = "/var/cache/zypp/raw/openSUSE:repo-oss/";

    internal static async Task RunAsync(string scratch)
    {
        await ListsAsync(scratch);
        await DownloadsAsync(scratch);
        Console.WriteLine("PASS: on Fedora and openSUSE the package lists are refreshed, with a dead source named, and downloads are deleted; recorded output only.");
    }

    internal static RecordedLinux Dnf(bool root) => Computer(root, Fedora).Tool("dnf", "dnf5", "rpm");
    internal static RecordedLinux Zypper(bool root) => Computer(root, Leap).Tool("zypper", "rpm");

    private static RecordedLinux Computer(bool root, string about) => new RecordedLinux { IsRoot = root, UserId = root ? 0u : 1000 }.File("/etc/os-release", about)
        .File("/proc/locks", "").File("/proc/self/mountinfo", "28 1 8:1 / / rw,relatime shared:1 - ext4 /dev/sda1 rw\n");

    private static async Task ListsAsync(string scratch)
    {
        const string Id = "packages.refresh-lists";
        static FileFacts Days(double ago) => new(0, 0, new DateTimeOffset(2026, 12, 23, 18, 0, 0, TimeSpan.Zero).AddDays(-ago));
        await using var desk = new RepairSample(scratch, Id);
        // The first lines are the ones that dnf says every time, so the reason is further down.
        const string DnfDead = """
            Updating and loading repositories:
             Fedora 44 - x86_64                     100% |  57.4 KiB/s |  21.0 KiB |  00m00s
             dead                                   ???% |   0.0   B/s |   0.0   B |  00m00s
            >>> Curl error (7): Could not connect to server for http://127.0.0.1:9/repodata/repomd.xml [Failed to connect to 127.0.0.1 port 9 after 11 ms: Could not connect to server] - http://127.0.0.1:9/repodata/repomd.xml
            >>> Usable URL not found
            Failed to download metadata (baseurl: "http://127.0.0.1:9/") for repository "dead": Usable URL not found

            """;
        const string ZypperDead = """
            Repository 'dead' is invalid.
            [dead|http://127.0.0.1:9/] Failed to retrieve new repository metadata.
            History:
             - [|] Error trying to read from 'http://127.0.0.1:9/'
            Please check if the URIs defined for this repository are pointing to a valid repository.
            Skipping repository 'dead' because of the above error.
            Some of the repositories have not been refreshed because of an error.

            """;
        foreach (var (computer, lists, refresh, exit, dead) in new (Func<bool, RecordedLinux>, string, string, int, string)[]
        {
            // Fedora's sources may be missing without an error, and that is switched off here.
            (Dnf, DnfLists + "repodata/repomd.xml", "dnf --refresh --setopt=*.skip_if_unavailable=0 makecache", 1, DnfDead),
            (Zypper, ZypperLists + "repodata/repomd.xml", "zypper --non-interactive refresh", 4, ZypperDead)
        })
        {
            RecordedLinux Old(bool root) => computer(root).Fact(lists, Days(40));
            LinuxSample.Require((await LinuxSample.CheckAsync(Old(false), "packages.lists")).Repairs is [Id], "The check names the repair.");
            await desk.RepairedAsync(Old(false), Old(true).Change(refresh, system => system.Fact(lists, Days(0))), refresh);
            await desk.UnprovenAsync(Old(false), Old(true).Change(refresh, _ => { }), "40 days");
            await desk.NothingAsync(computer(false).Fact(lists, Days(2)), RecipeRunOutcome.Clear, "New lists are left alone.");
            var answer = await desk.RepairAsync(Old(false), Old(true).Change(refresh, _ => { }, exit, dead));
            LinuxSample.Require(answer.Repair is { Outcome: RecipeRunOutcome.Blocked } && answer.Repair.Detail.Contains("dead", StringComparison.Ordinal) && desk.Open.Count == 0, "The source that doesn't answer is named: " + answer.Repair?.Outcome + " " + answer.Repair?.Detail);
        }

        // dnf downloads for minutes before it takes the lock of rpm. Its own lock says so earlier.
        const string Lock = "/usr/lib/sysimage/libdnf5/system-repo.lock";
        var busy = Dnf(false).Fact(DnfLists + "repodata/repomd.xml", Days(40)).Fact(Lock, new FileFacts(0, 0, default) { Inode = 77, DeviceMajor = 8, DeviceMinor = 1 })
            .File("/proc/locks", "1: POSIX  ADVISORY  WRITE 4711 08:01:77 0 EOF\n").File("/proc/4711/comm", "dnf\n").File("/proc/4711/stat", "4711 (dnf) S 1 1 1 0 -1 0 0 0 0 0 0 0 0 0 20 0 1 0 100 0 0\n").File("/proc/uptime", "9000 1\n");
        LinuxSample.Require((await desk.LookAsync(busy)) is { Confirmation: null } waits && waits.Detail.Contains("dnf is working on packages", StringComparison.Ordinal), "It waits for a dnf that only downloads so far.");
    }

    private static async Task DownloadsAsync(string scratch)
    {
        const string Id = "packages.clear-downloads", Folder = "/var/cache/zypp/packages/openSUSE:repo-oss/";
        await using var desk = new RepairSample(scratch, Id);
        // zypper keeps them in folders of different depth, one of them hidden, and beside what isn't a package.
        foreach (var (computer, files, clean) in new (Func<bool, RecordedLinux>, string[], string)[]
        {
            (Dnf, [DnfLists + "packages/cups-2.4.16-3.fc44.x86_64.rpm", "/var/cache/libdnf5/gone-0123456789abcdef/packages/acl-2.3.2-6.fc44.x86_64.rpm"], "dnf clean packages"),
            (Zypper, [Folder + "%2E%2E/x86_64/cups-2.4.16-160100.2.1.x86_64.rpm", Folder + ".preload/acl-2.3.2-160100.2.1.x86_64.rpm"], "zypper --non-interactive clean")
        })
        {
            RecordedLinux Kept(bool root) => computer(root).Fact(files[0], new(310_000_000, 0, default)).Fact(files[1], new(40_000_000, 0, default)).File(DnfLists + "repodata/repomd.xml", "").File(Folder + "x86_64/notes.txt", "");
            LinuxSample.Require((await desk.LookAsync(Kept(false))).Detail.Contains("350 MB", StringComparison.Ordinal), "It says how much room it makes: " + (await desk.LookAsync(Kept(false))).Detail);
            await desk.RepairedAsync(Kept(false), Kept(true).Change(clean, system => system.Gone(files[0]).Gone(files[1])), clean);
            await desk.UnprovenAsync(Kept(false), Kept(true).Change(clean, system => system.Gone(files[0])), "still there: 1");
            await desk.NothingAsync(Kept(false).Gone(files[0]).Gone(files[1]), RecipeRunOutcome.Clear, "Nothing was downloaded.");
        }
    }
}
