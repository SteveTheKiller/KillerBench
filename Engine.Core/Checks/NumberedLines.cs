using System.Text;

namespace KillerBench.Engine.Core.Checks;

/// <summary>Lines of a report or a log with their numbers, as the raw output shows them.</summary>
public static class NumberedLines
{
    private const int Most = 2000;

    /// <param name="lines">All lines.</param>
    /// <param name="query">Only lines with this in them. Empty for all.</param>
    /// <param name="matches">How many lines there are, also when not all of them are shown.</param>
    public static string Of(IReadOnlyList<string> lines, string query, out int matches)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(query);
        var result = new StringBuilder();
        matches = 0;
        for (int i = 0; i < lines.Count; i++)
        {
            if (query.Length != 0 && !lines[i].Contains(query, StringComparison.OrdinalIgnoreCase)) continue;
            matches++;
            if (matches <= Most) result.Append(i + 1).Append("  ").AppendLine(lines[i]);
        }
        if (matches > Most) result.AppendLine("[Display limited to 2,000 matching lines. Refine the search.]");
        return result.ToString();
    }
}
