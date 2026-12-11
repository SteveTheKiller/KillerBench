namespace KillerBench.Engine.Workflows;

/// <summary>
/// A progress observer that also takes a run's position as numbers: <paramref name="done"/> of
/// <paramref name="total"/> steps finished. The text a step reports stays on IProgress&lt;string&gt;;
/// this is what lets a progress bar fill instead of guessing from the words.
/// </summary>
public interface IStepProgress
{
    void ReportStep(int done, int total);
}

public static class StepProgress
{
    /// <summary>Reports a position to an observer that takes one, and does nothing for one that doesn't.</summary>
    public static void Step(IProgress<string>? progress, int done, int total)
    {
        if (progress is IStepProgress steps && total > 0) steps.ReportStep(Math.Clamp(done, 0, total), total);
    }
}
