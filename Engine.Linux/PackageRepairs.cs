namespace KillerBench.Engine.Linux;

/// <summary>Repairs of apps and packages.</summary>
internal static class PackageRepairs
{
    private const TestedSystems Machines = TestedSystems.Debian13 | TestedSystems.Ubuntu2604;

    internal static IReadOnlyList<LinuxRepair> All { get; } =
    [
        new("packages.snap-old", "packages.snap", "Remove an old Snap version", "Removes the switched-off version that you pick. The app can't go back to it any more.",
            "the old version is gone", Machines, new(OldSnapsAsync, (_, version) => new("snap", "remove", version[..version.LastIndexOf('_')], "--revision=" + version[(version.LastIndexOf('_') + 1)..]), OldSnapGoneAsync))
        {
            Choice = new("version", "The name and number of the old version", @"[a-z0-9][a-z0-9-]*(_[a-z0-9]{1,10})?_x?\d+"),
            Risk = RecipeRisk.Destructive
        },
        Flatpaks("packages.flatpak-repair-own", "Repair your own Flatpak apps", own: true),
        Flatpaks("packages.flatpak-repair", "Repair the Flatpak apps of the system", own: false)
    ];

    private static LinuxRepair Flatpaks(string id, string title, bool own) => new(id, "packages.flatpak", title,
        "Removes the damaged parts and downloads them again, which can take a long time. Your data in the apps isn't touched. If the internet goes away meanwhile, an app can stay incomplete until the next repair.",
        "every app is complete again", Machines, new((system, token) => DamagedAsync(system, own, token), (_, _) => new("flatpak", "repair", own ? "--user" : "--system"), async (system, _, token) => Judge(await PackageChecks.DamagedFlatpaksAsync(system, own, token).ConfigureAwait(false))))
    {
        Personal = own,
        Risk = RecipeRisk.Persistent,
        // Looking alone reads every file of every app.
        Patience = TimeSpan.FromMinutes(25)
    };

    private static async Task<PrimitiveResult> DamagedAsync(ILinuxSystem system, bool own, CancellationToken token)
    {
        if (!system.HasTool("flatpak")) return Evidence.Absent($"Flatpak isn't installed.");
        var found = Judge(await PackageChecks.DamagedFlatpaksAsync(system, own, token).ConfigureAwait(false));
        if (found.Value != Evidence.Problem) return found;
        return (await NetworkChecks.NameLookupAsync(system, token).ConfigureAwait(false)).Value == Evidence.Healthy ? Evidence.Fixable($"{found.Detail}")
            : Evidence.Bad($"{found.Detail} They have to be downloaded again, and this computer doesn't reach the internet.");
    }

    private static PrimitiveResult Judge(IReadOnlyList<ProbeChoice> damaged) =>
        damaged.Count == 0 ? Evidence.Good($"Every app is complete.") : Evidence.Bad($"Damaged: {string.Join(", ", damaged.Select(app => app.Label).Distinct(StringComparer.Ordinal))}.");

    private static async Task<PrimitiveResult> OldSnapsAsync(ILinuxSystem system, CancellationToken token)
    {
        if (!system.HasTool("snap")) return Evidence.Absent($"Snap isn't installed.");
        var old = await PackageChecks.OldSnapsAsync(system, token).ConfigureAwait(false);
        return old.Count == 0 ? Evidence.Good($"No old version of a snap is kept.") : Evidence.Fixable($"Old versions of snaps: {old.Count}.", old);
    }

    private static async Task<PrimitiveResult> OldSnapGoneAsync(ILinuxSystem system, string version, CancellationToken token) =>
        (await PackageChecks.OldSnapsAsync(system, token).ConfigureAwait(false)).Any(old => old.Value == version) ? Evidence.Bad($"{version} is still there.") : Evidence.Good($"{version} is gone.");
}
