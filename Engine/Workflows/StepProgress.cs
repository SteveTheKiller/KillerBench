namespace KillerBench.Engine.Workflows;

/// <summary>
/// A progress observer that also takes a run's position as numbers: <paramref name="done"/> of
/// <paramref name="total"/> steps finished. The text a step reports stays on IProgress&lt;string&gt;;
/// this is what lets a progress bar fill instead of guessing from the words.
/// </summary>
public interface IStepProgress
{
    void ReportStep(int done, int total);

    /// <summary>A run in several counted phases (a full scan's areas, then its repair checks) announces
    /// their sizes first, so one bar can cover the whole run instead of refilling for each phase.</summary>
    void ReportPlan(IReadOnlyList<int> phaseTotals) { }
}

public static class StepProgress
{
    /// <summary>Reports a position to an observer that takes one, and does nothing for one that doesn't.</summary>
    public static void Step(IProgress<string>? progress, int done, int total)
    {
        if (progress is IStepProgress steps && total > 0) steps.ReportStep(Math.Clamp(done, 0, total), total);
    }

    /// <summary>Announces a run's counted phases, in the order they will report.</summary>
    public static void Plan(IProgress<string>? progress, params int[] phaseTotals)
    {
        if (progress is IStepProgress steps && phaseTotals.Count(total => total > 0) > 1)
            steps.ReportPlan(Array.AsReadOnly(phaseTotals.Where(total => total > 0).ToArray()));
    }
}

/// <summary>
/// Turns a run's step reports into one fraction for one bar. With a plan, each phase fills its share
/// of the bar in order; a count that starts over, or a total that matches the next phase, moves on to
/// that phase. A step that fits no plan clears it and fills its own fraction.
/// </summary>
public sealed class StepPlan
{
    private int[] phases = [];
    private int phase = -1;
    private int lastDone = -1;

    public void SetPlan(IReadOnlyList<int> phaseTotals)
    {
        phases = [.. phaseTotals.Where(total => total > 0)];
        phase = -1;
        lastDone = -1;
    }

    public double Fraction(int done, int total)
    {
        if (total <= 0) return 0;
        done = Math.Clamp(done, 0, total);
        if (phases.Length > 0)
        {
            int start = phase < 0 ? 0 : phases[phase] == total && done >= lastDone ? phase : phase + 1;
            int found = Array.FindIndex(phases, Math.Min(start, phases.Length), item => item == total);
            if (found >= 0)
            {
                phase = found;
                lastDone = done;
                double before = phases.Take(found).Sum();
                return (before + done) / phases.Sum();
            }
            SetPlan([]);
        }
        return (double)done / total;
    }
}
