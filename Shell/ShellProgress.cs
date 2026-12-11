using KillerBench.Engine.Workflows;

namespace KillerBench.Shell;

/// <summary>
/// A run's progress on the window's thread: the text goes to the output, and a step count, when the
/// engine has one, fills the footer bar. Built on the UI thread, so it posts back there the way
/// Progress&lt;string&gt; does, in the order the engine reported.
/// </summary>
internal sealed class ShellProgress(Action<string> text, Action<int, int> step) : IProgress<string>, IStepProgress
{
    private readonly SynchronizationContext context = SynchronizationContext.Current ?? new SynchronizationContext();

    public void Report(string value) => context.Post(_ => text(value), null);

    public void ReportStep(int done, int total) => context.Post(_ => step(done, total), null);
}
