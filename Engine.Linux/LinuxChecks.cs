namespace KillerBench.Engine.Linux;

/// <summary>Every check KillerBench has for Linux, in the order in which they are shown.</summary>
public static class LinuxChecks
{
    public static IReadOnlyList<LinuxCheck> All { get; } = [.. PackageChecks.All, .. ServiceChecks.All, .. StorageChecks.All, .. BootChecks.All, .. NetworkChecks.All, .. DeviceChecks.All, .. HealthChecks.All];

    /// <summary>The areas, in the order in which they are shown.</summary>
    public static IReadOnlyList<string> Areas { get; } = [.. All.Select(check => check.Area).Distinct(StringComparer.Ordinal)];

    /// <summary>What an area is about, in one sentence.</summary>
    public static string AboutArea(string area) => CheckTexts.Areas[area];

    public static LinuxCheck? Find(string id) => All.FirstOrDefault(check => string.Equals(check.Id, id, StringComparison.Ordinal));
}
