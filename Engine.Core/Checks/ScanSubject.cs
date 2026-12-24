namespace KillerBench.Engine.Core.Checks;

/// <summary>What a report is about when it isn't a whole scan, such as one problem or one repair.</summary>
/// <param name="Title">The problem or the repair in a person's words.</param>
/// <param name="Advice">What a person can do next. Null when there is nothing to add.</param>
/// <param name="Changed">True when something was changed, so the report doesn't say that nothing was.</param>
public sealed record ScanSubject(string Title, string? Advice = null, bool Changed = false)
{
    /// <summary>True when it was cut off, so what is missing is unknown and not fine.</summary>
    public bool Stopped { get; init; }
}
