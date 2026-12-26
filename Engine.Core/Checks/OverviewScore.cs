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

    /// <param name="notReached">How many checks a run that was cut off didn't get to. Nobody read them, so each one counts as unknown.</param>
    public static OverviewScore From(IEnumerable<CheckResult> results, int notReached = 0)
    {
        ArgumentNullException.ThrowIfNull(results);
        int total = notReached, unknown = notReached, attention = 0, fixable = 0;
        foreach (var result in results)
        {
            total++;
            if (result.Status == CheckStatus.Incomplete) unknown++;
            if (result.Status != CheckStatus.Problem) continue;
            attention++;
            if (result.CanFix) fixable++;
        }
        return new(total, unknown, attention, fixable);
    }
}
