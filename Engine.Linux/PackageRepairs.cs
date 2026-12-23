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
        }
    ];

    private static async Task<PrimitiveResult> OldSnapsAsync(ILinuxSystem system, CancellationToken token)
    {
        if (!system.HasTool("snap")) return Evidence.Absent($"Snap isn't installed.");
        var old = await PackageChecks.OldSnapsAsync(system, token).ConfigureAwait(false);
        return old.Count == 0 ? Evidence.Good($"No old version of a snap is kept.") : Evidence.Fixable($"Old versions of snaps: {old.Count}.", old);
    }

    private static async Task<PrimitiveResult> OldSnapGoneAsync(ILinuxSystem system, string version, CancellationToken token) =>
        (await PackageChecks.OldSnapsAsync(system, token).ConfigureAwait(false)).Any(old => old.Value == version) ? Evidence.Bad($"{version} is still there.") : Evidence.Good($"{version} is gone.");
}
