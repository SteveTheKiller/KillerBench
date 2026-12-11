namespace KillerBench.Engine.Workflows;

internal sealed class DiagnosticProgress(IProgress<string> observer) : IProgress<string>, IStepProgress
{
    public void Report(string value)
    {
        try { observer.Report(value); }
        catch (Exception error) when (error is not OutOfMemoryException and not StackOverflowException) { }
    }

    public void ReportStep(int done, int total)
    {
        try { StepProgress.Step(observer, done, total); }
        catch (Exception error) when (error is not OutOfMemoryException and not StackOverflowException) { }
    }

    public void ReportPlan(IReadOnlyList<int> phaseTotals)
    {
        try { if (observer is IStepProgress steps) steps.ReportPlan(phaseTotals); }
        catch (Exception error) when (error is not OutOfMemoryException and not StackOverflowException) { }
    }
}
