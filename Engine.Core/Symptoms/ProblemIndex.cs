namespace KillerBench.Engine.Core.Symptoms;

/// <summary>What one problem has to do with: the names of its checks and repairs, the ones it looks at first in front.</summary>
public sealed record ProblemLinks(Symptom Problem, string Area, IReadOnlyList<string> LooksAt);

/// <summary>The list of problems, asked from the other side: which ones lead to a check, and which ones are like another one.
/// Each system fills it once, and every page of a window reads it the same way.</summary>
public sealed class ProblemIndex(IReadOnlyList<ProblemLinks> links)
{
    /// <summary>The problems that a check or a repair helps with. The ones that look at it first come first.</summary>
    public IReadOnlyList<Symptom> For(string tool) =>
        [.. links.Select(link => (link.Problem, At: Place(link.LooksAt, tool))).Where(link => link.At >= 0).OrderBy(link => link.At).Select(link => link.Problem)];

    /// <summary>The problems that can have the same cause, because they look at the same things. The ones that share the most come first.</summary>
    public IReadOnlyList<Symptom> Like(Symptom problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        if (links.FirstOrDefault(link => link.Problem.Id == problem.Id) is not { } own) return [];
        return [.. links.Where(link => link.Problem.Id != problem.Id).Select(link => (Link: link, Shared: link.LooksAt.Intersect(own.LooksAt, StringComparer.Ordinal).Count()))
            .Where(other => other.Shared > 0).OrderByDescending(other => other.Shared).Select(other => other.Link.Problem)];
    }

    /// <summary>The checks and repairs that a problem has to do with, in the order in which it looks at them.</summary>
    public IReadOnlyList<string> ToolsOf(Symptom problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        return links.FirstOrDefault(link => link.Problem.Id == problem.Id)?.LooksAt ?? [];
    }

    /// <summary>What else the problems of a check look at, for somebody whom that check didn't help. What the most of them share comes first.</summary>
    public IReadOnlyList<string> Beside(string tool) =>
        [.. links.Where(link => link.LooksAt.Contains(tool, StringComparer.Ordinal)).SelectMany(link => link.LooksAt).Where(other => other != tool)
            .GroupBy(other => other, StringComparer.Ordinal).OrderByDescending(other => other.Count()).Select(other => other.Key)];

    /// <summary>The problems whose page stands in this area.</summary>
    public IReadOnlyList<Symptom> In(string area) => [.. links.Where(link => link.Area == area).Select(link => link.Problem)];

    private static int Place(IReadOnlyList<string> tools, string tool)
    {
        for (int at = 0; at < tools.Count; at++) if (tools[at] == tool) return at;
        return -1;
    }
}
