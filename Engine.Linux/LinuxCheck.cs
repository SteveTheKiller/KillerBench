namespace KillerBench.Engine.Linux;

/// <summary>What a check needs for its full answer.</summary>
public enum CheckAccess { Anyone, LogGroup, Password }

/// <summary>One check. The same check is a line in the scan, a probe for the recipe engine and a step in a list of problems.</summary>
public sealed record LinuxCheck(string Id, string Area, string Title, Func<ILinuxSystem, CancellationToken, Task<PrimitiveResult>> Look)
{
    public CheckAccess Access { get; init; } = CheckAccess.Anyone;
    /// <summary>Takes minutes, so it runs only when it is asked for by name.</summary>
    public bool Slow { get; init; }
    /// <summary>What it looks at, in one sentence.</summary>
    public string About => CheckTexts.About[Id];
    /// <summary>What it looks at, one by one. Empty where the sentence says it all.</summary>
    public IReadOnlyList<ToolDetail> Looks => CheckTexts.Looks.GetValueOrDefault(Id, []);

    /// <summary>How the engine judges what the check found. A problem that someone has can be stricter than the scan.</summary>
    internal static ExpectSpec Expect(ProbeVerdict information = ProbeVerdict.Information, ProbeVerdict notPresent = ProbeVerdict.Information, ProbeVerdict repairable = ProbeVerdict.Attention) => new(
    [
        new("equals", Evidence.Healthy, ProbeVerdict.Clear),
        new("equals", Evidence.Problem, ProbeVerdict.Attention),
        new("equals", Evidence.Repairable, repairable),
        new("equals", Evidence.Information, information),
        new("equals", Evidence.NotPresent, notPresent)
    ]);
}

/// <summary>A check as the recipe engine sees it. The one place where an unanswered question becomes "incomplete".</summary>
/// <param name="progress">Hears the check's name when it begins, for a person who watches.</param>
internal sealed class LinuxProbe(LinuxCheck check, ILinuxSystem system, IProgress<string>? progress = null) : IProbePrimitive
{
    public string Name => check.Id;
    public IReadOnlyList<PrimitiveParameter> Parameters => [];

    public async Task<PrimitiveResult> ObserveAsync(IReadOnlyDictionary<string, string> parameters, TimeSpan timeout, CancellationToken token)
    {
        progress?.Report(check.Title);
        try { return await check.Look(system, token).ConfigureAwait(false); }
        catch (Exception error) when (IncompleteException.Explain(error) is { } why) { return PrimitiveResult.Unavailable(why); }
    }
}
