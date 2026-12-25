namespace KillerBench.Engine.Core.Checks;

/// <summary>The one sentence above a table of results.</summary>
public enum ResultsVerdict { Problems, Fixed, Incomplete, AllGood }

/// <summary>Results in the order in which a person needs them, and what they come to. Every window shows them this way.</summary>
public sealed class ResultsTable
{
    private ResultsTable(IReadOnlyList<CheckResult> rows, ResultsVerdict verdict, bool stopped) => (Rows, Verdict, Stopped) = (rows, verdict, stopped);

    /// <summary>What can be put right, what needs a look, what nobody knows, what is fine, and what is only a note. By title within each.</summary>
    public IReadOnlyList<CheckResult> Rows { get; }
    public ResultsVerdict Verdict { get; }
    /// <summary>True when the run was cut off. The counts alone would read as if everything was looked at.</summary>
    public bool Stopped { get; }

    public int Count(CheckStatus status) => Rows.Count(row => row.Status == status);

    /// <param name="results">What the checks found.</param>
    /// <param name="repaired">True only when a repair ran and was proven.</param>
    /// <param name="stopped">True when the run was cut off, so what is missing is unknown.</param>
    public static ResultsTable From(IEnumerable<CheckResult> results, bool repaired = false, bool stopped = false)
    {
        ArgumentNullException.ThrowIfNull(results);
        CheckResult[] rows = [.. results.OrderBy(Rank).ThenBy(row => row.Title, StringComparer.Ordinal)];
        bool Any(CheckStatus status) => rows.Any(row => row.Status == status);
        return new(rows, Any(CheckStatus.Problem) ? ResultsVerdict.Problems
            : repaired ? ResultsVerdict.Fixed
            : Any(CheckStatus.Incomplete) || stopped || rows.Length == 0 ? ResultsVerdict.Incomplete
            : ResultsVerdict.AllGood, stopped);
    }

    private static int Rank(CheckResult row) => row.Status switch
    {
        CheckStatus.Problem => row.CanFix ? 0 : 1,
        CheckStatus.Incomplete => 2,
        CheckStatus.Healthy => 3,
        CheckStatus.Information => 4,
        _ => 5
    };
}
