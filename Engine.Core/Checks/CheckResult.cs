using System.Text.Json.Serialization;

namespace KillerBench.Engine.Core.Checks;

/// <summary>What one check found. Incomplete means that nobody knows, and it is never shown as healthy.</summary>
public enum CheckStatus { Healthy, Problem, Information, NotPresent, Incomplete }

/// <summary>The result of one check, in a form that every window, command line and report can show.</summary>
public sealed record CheckResult(string Id, string Area, string Title, CheckStatus Status, string Detail)
{
    /// <summary>The single things that were found, such as each failed service.</summary>
    public IReadOnlyList<ProbeChoice> Items { get; init; } = [];
    /// <summary>How full each disk is, the full ones first. Null for a check that doesn't measure that.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<DiskRoom>? Disks { get; init; }
    /// <summary>What a person can do about it. Null when there is nothing to do.</summary>
    public string? Next { get; init; }
    /// <summary>The names of the repairs that KillerBench offers for this here.</summary>
    public IReadOnlyList<string> Repairs { get; init; } = [];
    /// <summary>True when KillerBench can put it right. Set it where the check knows that and doesn't name a repair. It isn't saved.</summary>
    [JsonIgnore]
    public bool CanFix { get => field || Repairs.Count > 0; init; }
}

/// <summary>All results of one scan, in the order of the list of checks.</summary>
public sealed record ScanResult(string System, DateTimeOffset StartedUtc, TimeSpan Elapsed, IReadOnlyList<CheckResult> Checks)
{
    public int Count(CheckStatus status) => Checks.Count(check => check.Status == status);
}
