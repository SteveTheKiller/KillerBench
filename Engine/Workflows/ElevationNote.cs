using System.Text.Json;
using System.Text.Json.Nodes;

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
        return check.State == CheckState.Unknown && Refused(check.Evidence, isAdministrator)
            ? check with { RequiresElevation = true, Detail = Sentence + " " + check.Detail }
            : check;
    }

    /// <summary>The JSON of a command that prints a list of its own instead of results. Its note is the text that says what is missing.</summary>
    public static JsonObject Answer(object list, ToolResult evidence, bool isAdministrator)
    {
        var answer = JsonSerializer.SerializeToNode(list, Capture.JsonOptions)?.AsObject() ?? throw new ArgumentNullException(nameof(list));
        if (Refused(evidence, isAdministrator))
        {
            answer["requiresElevation"] = true;
            answer["note"] = Sentence + " " + (string?)answer["note"];
        }
        return answer;
    }

    private static bool Refused(ToolResult? evidence, bool isAdministrator) => !isAdministrator &&
        evidence is { ExitCode: > 0, TimedOut: false, Truncated: false } && evidence.Error?.Contains("ObjectNotFound", StringComparison.Ordinal) != true;
}
