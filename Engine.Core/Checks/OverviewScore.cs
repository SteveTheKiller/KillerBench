namespace KillerBench.Engine.Core.Checks;

/// <summary>Worst state across a session, used to color the Overview gauge.</summary>
public enum OverviewTone { NotChecked, Clear, Incomplete, Review, Fixable }

/// <summary>
/// The two Overview numbers: how much of the machine was actually read, and how many findings need a look.
/// They stay separate on purpose. Unread evidence lowers coverage and is never folded into a health figure.
/// </summary>
public sealed record OverviewScore(int Total, int Unknown, int NeedsAttention, int Fixable)
{
    public int Ran => Total - Unknown;

    // Rounded down so a single unread check can never show as 100%.
    public int CheckedPercent => Total == 0 ? 0 : Ran * 100 / Total;

    public OverviewTone Tone =>
        Total == 0 ? OverviewTone.NotChecked
        : Fixable > 0 ? OverviewTone.Fixable
        : NeedsAttention > 0 ? OverviewTone.Review
        : Unknown > 0 ? OverviewTone.Incomplete
        : OverviewTone.Clear;

    /// <param name="stopped">True when the run was cut off. What it didn't get to counts as one more thing that nobody read.</param>
    public static OverviewScore From(IEnumerable<CheckResult> results, bool stopped = false)
    {
        ArgumentNullException.ThrowIfNull(results);
        int total = 0, unknown = 0, attention = 0, fixable = 0;
        foreach (var result in results)
        {
            total++;
            if (result.Status == CheckStatus.Incomplete) unknown++;
            if (result.Status != CheckStatus.Problem) continue;
            attention++;
            if (result.CanFix) fixable++;
        }
        return stopped ? new(total + 1, unknown + 1, attention, fixable) : new(total, unknown, attention, fixable);
    }
}
