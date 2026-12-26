namespace KillerBench.Engine.Linux;

/// <summary>Repairs of apps and packages.</summary>
internal static class PackageRepairs
{
    private const TestedSystems Machines = TestedSystems.Debian13 | TestedSystems.Ubuntu2604;

    private const TestedSystems WithApt = Machines | TestedSystems.Ubuntu2404;
    internal const TestedSystems Everywhere = WithApt | TestedSystems.Fedora44 | TestedSystems.Leap16;
    private const uint KindOfFile = 0xF000, RegularFile = 0x8000;

    internal static IReadOnlyList<LinuxRepair> All { get; } =
    [
        new("packages.finish-installs", "packages.unfinished", "Finish half-installed packages", "Sets up the packages that were left half installed. Settings files that you changed stay as they are. Services can start.",
            "no package is waiting to be set up", WithApt, new(WaitingAsync, (_, _) => Apt.Change("dpkg", "--force-confold", "--configure", "-a"), NoneWaitsAsync)) { Risk = RecipeRisk.Persistent, InContainers = true, NeedsPower = true, ByHand = (_, _) => "sudo dpkg --configure -a" },
        new("packages.fix-dependencies", "packages.dependencies", "Fix broken dependencies", "Installs the packages in this list and nothing else. It never removes one. Settings files that you changed stay as they are. Services can start.",
            "every package has what it needs", WithApt | TestedSystems.Leap16, new(BrokenAsync, Fit, NothingBrokenAsync)) { Risk = RecipeRisk.Persistent, InContainers = true, NeedsPower = true, RootLooks = TestedSystems.Leap16,
            ByHand = (system, _) => PackageManager.Of(system) == PackageKind.Zypper ? "sudo zypper verify" : "sudo apt-get install -f" },
        new("packages.refresh-lists", "packages.lists", "Refresh the package lists", "Asks every source which packages it has now. Nothing is installed.",
            "every source has answered", Everywhere, new(OldListsAsync, Refresh, NewListsAsync)) { InContainers = true, ByHand = (system, _) => "sudo " + PackageManager.Of(system) switch
            {
                PackageKind.Dnf => "dnf --refresh makecache",
                PackageKind.Zypper => "zypper refresh",
                _ => "apt-get update"
            } },
        new("packages.clear-downloads", "storage.space", "Delete downloaded package files", "Deletes the files that packages were installed from. Nothing that is installed changes. To go back to an older version, it has to be downloaded again.",
            "no downloaded package is kept", Everywhere, new(DownloadsAsync, Clean, NoDownloadsAsync)) { InContainers = true, ByHand = (system, _) => "sudo " + PackageManager.Of(system) switch
            {
                PackageKind.Dnf => "dnf clean packages",
                PackageKind.Zypper => "zypper clean",
                _ => "apt-get clean"
            } },
        new("packages.snap-old", "packages.snap", "Remove an old Snap version", "Removes the switched-off version that you pick. The app can't go back to it anymore.",
            "the old version is gone", Machines, new(OldSnapsAsync, (_, version) => new("snap", OldSnap(version)), OldSnapGoneAsync))
        {
            ByHand = (_, version) => "sudo snap " + string.Join(' ', OldSnap(version)),
            Choice = new("version", "The name and number of the old version", @"[a-z0-9][a-z0-9-]*(_[a-z0-9]{1,10})?_x?\d+"),
            Risk = RecipeRisk.Destructive
        },
        Flatpaks("packages.flatpak-repair-own", "Repair your own Flatpak apps", own: true),
        Flatpaks("packages.flatpak-repair", "Repair the Flatpak apps of the system", own: false)
    ];

    // An app and its number, such as firefox_4173. The name of a second copy has an underscore too.
    private static string[] OldSnap(string version) => ["remove", version[..version.LastIndexOf('_')], "--revision=" + version[(version.LastIndexOf('_') + 1)..]];

    private static async Task<PrimitiveResult> WaitingAsync(ILinuxSystem system, CancellationToken token)
    {
        if (PackageManager.Of(system) is not PackageKind.Apt) return Evidence.Absent($"Only systems with apt keep half-installed packages in their list.");
        PackageManager.RequireIdle(system);
        var (ready, stuck) = await Apt.WaitingAsync(system, token).ConfigureAwait(false);
        if (ready.Count == 0 && !Apt.Interrupted(system))
            return stuck.Count == 0 ? Evidence.Good($"No package is waiting to be set up.")
                : Evidence.Bad($"These packages can't be set up, because something they need is missing: {List(stuck)}.", $"See what is missing with: {Exact("apt-get -s install -f")}");
        if (Apt.FillsBoot(system, ready)) return FullBoot(system);
        return Evidence.Fixable(ready.Count == 0 ? (Phrase)$"The package manager was interrupted while it wrote its own list." : (Phrase)$"Packages that are waiting to be set up: {List(ready.Select(item => item.Label))}.", ready);
    }

    private static async Task<PrimitiveResult> NoneWaitsAsync(ILinuxSystem system, string nothing, CancellationToken token)
    {
        var (ready, _) = await Apt.WaitingAsync(system, token).ConfigureAwait(false);
        return ready.Count > 0 ? Evidence.Bad($"Still waiting to be set up: {List(ready.Select(item => item.Label))}.")
            : Apt.Interrupted(system) ? Evidence.Bad($"The package manager's own list still isn't finished.") : Evidence.Good($"No package is waiting to be set up.");
    }

    internal static PrimitiveResult FullBoot(ILinuxSystem system) => Evidence.Bad($"A kernel is waiting to be set up, and {Exact("/boot")} has no room for its startup file.", RoomInBoot(system));

    /// <summary>The way out of a full /boot is an old kernel. With only the running and the newest one there is none, and trying again would lead in a circle.</summary>
    internal static Phrase RoomInBoot(ILinuxSystem system) => Kernels.Installed(system).Count > 2 ? (Phrase)$"Remove an old kernel first."
        : (Phrase)$"There is nothing that can be removed safely, because only the kernels that are needed are left. {Exact("/boot")} has to become larger.";

    private static ToolCall Fit(ILinuxSystem system, string nothing) => PackageManager.Of(system) == PackageKind.Zypper ? Rpm.Verify()
        : Apt.Change("apt-get", "install", "--fix-broken", "--yes", "--no-remove", "--option", "Dpkg::Options::=--force-confold");

    // zypper has no word for "never remove one", so this look decides. It is repeated right before the change, with the same lists.
    private static async Task<PrimitiveResult> BrokenOnSuseAsync(ILinuxSystem system, CancellationToken token)
    {
        Phrase see = $"See everything that zypper would do, without doing it: {Exact("sudo zypper verify --dry-run")}";
        var doubled = await Rpm.DoubledAsync(system, token).ConfigureAwait(false);
        if (doubled.Count > 0) return Evidence.Bad($"These packages are there twice, because a change was cut off: {List(doubled.Select(item => item.Package))}. zypper takes the old entries away and leaves the new ones.", $"Do it with: {Exact("sudo zypper verify")}. Or see it first with: {Exact("sudo zypper verify --dry-run")}");
        var plan = await Rpm.VerifyPlanAsync(system, token).ConfigureAwait(false);
        if (plan.Refusal is not null) return Evidence.Bad($"zypper finds no way to repair the dependencies without removing something: {plan.Refusal}", see);
        if (plan.Removes.Count > 0) return Evidence.Bad($"zypper would remove these packages, so KillerBench leaves it to you: {List(plan.Removes)}.", see);
        if (plan.Switched.Count > 0) return Evidence.Bad($"These packages would become older or come from another vendor, so KillerBench leaves it to you: {List(plan.Switched)}.", see);
        if (plan.Installs.Count == 0) return Evidence.Good($"Every package has what it needs.");
        string[] starting = [.. plan.Installs.Select(item => item.Label).Where(Rpm.BelongsToStarting)];
        if (starting.Length > 0) return Evidence.Bad($"The computer starts with these packages, and that repair wasn't tried on this system: {List(starting)}.", see);
        return Evidence.Fixable($"Packages that zypper would install: {List(plan.Installs.Select(item => item.Label))}.", plan.Installs) with { Raw = plan.Output };
    }

    private static async Task<PrimitiveResult> BrokenAsync(ILinuxSystem system, CancellationToken token)
    {
        if (PackageManager.Of(system) is not (PackageKind.Apt or PackageKind.Zypper)) return Evidence.Absent($"This repair is for systems with apt or zypper.");
        PackageManager.RequireIdle(system);
        if (PackageManager.Of(system) == PackageKind.Zypper) return await BrokenOnSuseAsync(system, token).ConfigureAwait(false);
        const string First = "sudo dpkg --configure -a";
        Phrase see = $"See everything that apt would do, without doing it: {Exact("apt-get -s install -f")}";
        // The practice run doesn't notice this, and the real one refuses.
        if (Apt.Interrupted(system)) return Evidence.Bad($"The package manager was interrupted while it worked. That has to be finished first.", $"Finish it with: {Exact(First)}");
        var plan = await Apt.PlanAsync(system, token, "install", "-f").ConfigureAwait(false);
        if (plan.Refusal is not null) return Evidence.Bad($"apt finds no way to repair the dependencies: {plan.Refusal}", see);
        if (plan.Removes.Count > 0) return Evidence.Bad($"apt would remove these packages, so KillerBench leaves it to you: {List(plan.Removes)}.", see);
        if (plan.Installs.Count == 0) return plan.SetsUp ? Evidence.Bad($"Nothing is missing, but packages are waiting to be set up.", $"Finish them with: {Exact(First)}") : Evidence.Good($"Every package has what it needs.");
        if (Apt.FillsBoot(system, plan.Installs)) return FullBoot(system);
        // The whole plan goes into the record, with the versions from before.
        return Evidence.Fixable($"Packages that apt would install: {List(plan.Installs.Select(item => item.Label))}.", plan.Installs) with { Raw = plan.Output };
    }

    private static async Task<PrimitiveResult> NothingBrokenAsync(ILinuxSystem system, string nothing, CancellationToken token)
    {
        var plan = PackageManager.Of(system) == PackageKind.Zypper ? await Rpm.VerifyPlanAsync(system, token).ConfigureAwait(false) : await Apt.PlanAsync(system, token, "install", "-f").ConfigureAwait(false);
        return plan.Refusal is not null ? Evidence.Bad(plan.Refusal)
            : plan.Installs.Count + plan.Removes.Count > 0 ? Evidence.Bad($"These still don't fit: {List(plan.Installs.Select(item => item.Label).Concat(plan.Removes))}.")
            : plan.SetsUp ? Evidence.Bad($"Some packages are still waiting to be set up.") : Evidence.Good($"Every package has what it needs.");
    }

    private static Task<PrimitiveResult> OldListsAsync(ILinuxSystem system, CancellationToken token)
    {
        if (PackageManager.Of(system) is not null) PackageManager.RequireIdle(system);
        var lists = PackageChecks.Lists(system);
        return Task.FromResult(lists is { Value: Evidence.Problem, Detail: { } old } ? Evidence.Fixable(Phrase.From(old)) : lists);
    }

    // Each of them ends with an error when one source doesn't answer. dnf would leave out those that may be missing, and Fedora's may.
    // The other sources can have new lists by then, so the error doesn't mean that nothing was changed.
    private static ToolCall Refresh(ILinuxSystem system, string nothing) => PackageManager.Of(system) switch
    {
        PackageKind.Dnf => Rpm.Dnf("--refresh", "--setopt=*.skip_if_unavailable=0", "makecache"),
        PackageKind.Zypper => Rpm.Zypper("refresh"),
        _ => Apt.Change("apt-get", "update", "--error-on=any")
    } with { Untouched = null, Repeatable = true };

    private static ToolCall Clean(ILinuxSystem system, string nothing) => PackageManager.Of(system) switch
    {
        PackageKind.Dnf => Rpm.Dnf("clean", "packages"),
        PackageKind.Zypper => Rpm.Zypper("clean"),
        _ => Apt.Change("apt-get", "clean")
    };

    // The tool has already said that every source answered. This looks at what it left behind.
    private static Task<PrimitiveResult> NewListsAsync(ILinuxSystem system, string nothing, CancellationToken token) =>
        Task.FromResult(PackageChecks.Refreshed(system) is not { } refreshed ? Evidence.Bad($"There are still no package lists.")
            : system.Now - refreshed < TimeSpan.FromHours(1) ? Evidence.Good($"The package lists are new.") : Evidence.Bad($"The package lists are still {Say.Time(system.Now - refreshed)} old."));

    // Every file of a downloaded package: apt has one folder, dnf one for each source, and zypper folders inside of folders.
    private static IReadOnlyList<long> Downloads(ILinuxSystem system) => PackageManager.Of(system) switch
    {
        PackageKind.Apt => [.. Files(system, "/var/cache/apt/archives", ".deb", deeper: 0)],
        PackageKind.Dnf => [.. system.List("/var/cache/libdnf5").SelectMany(source => Files(system, "/var/cache/libdnf5/" + source + "/packages", ".rpm", deeper: 0))],
        _ => [.. Files(system, "/var/cache/zypp/packages", ".rpm", deeper: 6)]
    };

    private static IEnumerable<long> Files(ILinuxSystem system, string folder, string ending, int deeper)
    {
        foreach (string path in system.List(folder).Select(name => folder + "/" + name))
        {
            var file = system.Facts(path);
            if (path.EndsWith(ending, StringComparison.Ordinal)) yield return file?.Size ?? 0;
            else if (deeper > 0 && (file?.Mode & KindOfFile) != RegularFile) foreach (long size in Files(system, path, ending, deeper - 1)) yield return size;
        }
    }

    private static Task<PrimitiveResult> DownloadsAsync(ILinuxSystem system, CancellationToken token)
    {
        if (PackageManager.Of(system) is null) return Task.FromResult(PackageManager.Unknown);
        PackageManager.RequireIdle(system);
        var files = Downloads(system);
        return Task.FromResult(files.Count == 0 ? Evidence.Good($"No downloaded package is kept.") : Evidence.Fixable($"Downloaded packages take {Say.Size((ulong)files.Sum())}."));
    }

    private static Task<PrimitiveResult> NoDownloadsAsync(ILinuxSystem system, string nothing, CancellationToken token) =>
        Task.FromResult(Downloads(system) is { Count: > 0 } left ? Evidence.Bad($"Downloaded packages that are still there: {left.Count}.") : Evidence.Good($"No downloaded package is kept."));

    private static LinuxRepair Flatpaks(string id, string title, bool own) => new(id, "packages.flatpak", title,
        "Removes the damaged parts and downloads them again, which can take a long time. Your data in the apps isn't touched. If the internet goes away meanwhile, an app can stay incomplete until the next repair.",
        "every app is complete again", Everywhere, new((system, token) => DamagedAsync(system, own, token), (_, _) => new("flatpak", "repair", own ? "--user" : "--system"), async (system, _, token) => Judge(await PackageChecks.DamagedFlatpaksAsync(system, own, token).ConfigureAwait(false))))
    {
        Personal = own,
        InContainers = true,
        ByHand = own ? null : (_, _) => "sudo flatpak repair",
        Risk = RecipeRisk.Persistent,
        // Looking alone reads every file of every app.
        Patience = TimeSpan.FromMinutes(25)
    };

    private static async Task<PrimitiveResult> DamagedAsync(ILinuxSystem system, bool own, CancellationToken token)
    {
        if (!system.HasTool("flatpak")) return Evidence.Absent($"Flatpak isn't installed.");
        var found = Judge(await PackageChecks.DamagedFlatpaksAsync(system, own, token).ConfigureAwait(false));
        if (found is not { Value: Evidence.Problem, Detail: { } damage }) return found;
        return (await NetworkChecks.NameLookupAsync(system, token).ConfigureAwait(false)).Value == Evidence.Healthy ? Evidence.Fixable(Phrase.From(damage))
            : Evidence.Bad(Sentences(Phrase.From(damage), $"They have to be downloaded again, and this computer doesn't reach the internet."));
    }

    private static PrimitiveResult Judge(IReadOnlyList<ProbeChoice> damaged) =>
        damaged.Count == 0 ? Evidence.Good($"Every app is complete.") : Evidence.Bad($"Damaged: {List(damaged.Select(app => app.Label).Distinct(StringComparer.Ordinal))}.");

    private static async Task<PrimitiveResult> OldSnapsAsync(ILinuxSystem system, CancellationToken token)
    {
        if (!system.HasTool("snap")) return Evidence.Absent($"Snap isn't installed.");
        var old = await PackageChecks.OldSnapsAsync(system, token).ConfigureAwait(false);
        return old.Count == 0 ? Evidence.Good($"No old version of a snap is kept.") : Evidence.Fixable($"Old versions of snaps: {old.Count}.", old);
    }

    private static async Task<PrimitiveResult> OldSnapGoneAsync(ILinuxSystem system, string version, CancellationToken token) =>
        (await PackageChecks.OldSnapsAsync(system, token).ConfigureAwait(false)).Any(old => old.Value == version) ? Evidence.Bad($"{Exact(version)} is still there.") : Evidence.Good($"{Exact(version)} is gone.");
}
