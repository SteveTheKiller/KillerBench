using KillerBench.Engine.Workflows;

namespace KillerBench.Shell;

/// <summary>
/// A run's progress on the window's thread: the text goes to the output, and a step count, when the
/// engine has one, fills the footer bar. A run in phases fills the bar once across all of them.
/// Built on the UI thread, so it posts back there the way Progress&lt;string&gt; does, in the order
/// the engine reported.
/// </summary>
internal sealed class ShellProgress(Action<string> text, Action<double> fraction) : IProgress<string>, IStepProgress
{
    private readonly SynchronizationContext context = SynchronizationContext.Current ?? new SynchronizationContext();
    private readonly StepPlan plan = new();

    public void Report(string value) => context.Post(_ => text(value), null);

    public void ReportStep(int done, int total) => context.Post(_ => fraction(plan.Fraction(done, total)), null);

    public void ReportPlan(IReadOnlyList<int> phaseTotals) => context.Post(_ => plan.SetPlan(phaseTotals), null);
}
