using System.Text;
using KillerBench.Engine.Core.Checks;

namespace KillerBench.Engine.Workflows;

/// <summary>The language of a saved report, and what it calls the things in it. A window gives the names that it shows itself, and the command line keeps the engine's English.</summary>
public sealed record WorkflowReportWords(ReportLanguage Language)
{
    public static WorkflowReportWords English { get; } = new(ReportLanguage.English);

    public Func<WorkflowReportScope, string> Title { get; init; } = scope => scope == WorkflowReportScope.Diagnostics ? "Diagnostic report" : "Diagnostic and repair report";
    public Func<WorkflowKind, string> Check { get; init; } = kind => Spaced(kind.ToString());
    /// <summary>How a check or a repair ended.</summary>
    public Func<string, string> Status { get; init; } = status => status;
    /// <summary>The name of a row or of something that was done.</summary>
    public Func<string, string> Row { get; init; } = name => name;
    /// <summary>What was found. Most of it is there in English only.</summary>
    public Func<string, string> Answer { get; init; } = answer => answer;
    public Func<string, string> Next { get; init; } = next => next;
    public Func<CheckState, string> State { get; init; } = state => Spaced(state.ToString());
    public Func<RecipeResult, string> Outcome { get; init; } = recipe => Spaced(recipe.EffectiveOutcome.ToString());
    /// <summary>The name of a repair by its id.</summary>
    public Func<string, string> Repair { get; init; } = Spaced;
    /// <summary>The name of a theme and of an accent color, for the buttons that switch them.</summary>
    public Func<string, string> Theme { get; init; } = name => name;
    public Func<string, string> Accent { get; init; } = name => name;

    /// <summary>A name from the code with spaces between its words.</summary>
    private static string Spaced(string name)
    {
        var said = new StringBuilder();
        for (int at = 0; at < name.Length; at++)
        {
            if (at > 0 && char.IsUpper(name[at]) && !char.IsUpper(name[at - 1])) said.Append(' ');
            said.Append(name[at] is '.' or '-' ? ' ' : name[at]);
        }
        return said.ToString();
    }
}
