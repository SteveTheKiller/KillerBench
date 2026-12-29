namespace KillerBench.Engine.Workflows;

/// <summary>
/// For checks that Windows only answers for administrators. The checks that need it call this on what they found, so a result
/// that is unknown for this reason says so. Windows' own message isn't enough: it comes in the language of Windows, and some
/// providers only report a failed start.
/// </summary>
public static class ElevationNote
{
    public const string Sentence = "This check needs administrator rights. Run KillerBench as administrator and check again.";

    public static WorkflowCheck WithElevationNote(this WorkflowCheck check) => check.WithElevationNote(WindowsState.IsAdministrator());

    /// <summary>Leaves the check alone when it got an answer, when KillerBench already runs as administrator, when the tool never ran to its end,
    /// or when what it asked for doesn't exist on this computer. PowerShell writes "ObjectNotFound" in every language.</summary>
    public static WorkflowCheck WithElevationNote(this WorkflowCheck check, bool isAdministrator)
    {
        ArgumentNullException.ThrowIfNull(check);
        return !isAdministrator && check.State == CheckState.Unknown && check.Evidence is { ExitCode: > 0, TimedOut: false, Truncated: false } evidence &&
            evidence.Error?.Contains("ObjectNotFound", StringComparison.Ordinal) != true
            ? check with { RequiresElevation = true, Detail = Sentence + " " + check.Detail }
            : check;
    }
}
