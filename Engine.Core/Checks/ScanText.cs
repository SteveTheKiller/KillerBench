using System.Text;

namespace KillerBench.Engine.Core.Checks;

/// <summary>A scan as plain text, for a terminal and for a text report.</summary>
public static class ScanText
{
    private const int MostItems = 20;
    /// <summary>What a report says when it was stopped. Its counts alone would read as if everything was looked at.</summary>
    internal const string CutOff = "Stopped before the end. What isn't listed here was not checked.";

    public static string Write(ScanResult result, ScanSubject? subject = null)
    {
        ArgumentNullException.ThrowIfNull(result);
        var text = new StringBuilder(result.System).AppendLine();
        if (subject is not null) text.AppendLine(subject.Title);
        foreach (var area in result.Checks.GroupBy(check => check.Area))
        {
            text.AppendLine().AppendLine(area.Key);
            foreach (var check in area) Add(text, check);
        }
        text.AppendLine().Append(Summary(result));
        if (subject?.Stopped == true) text.Append(' ').Append(CutOff);
        if (subject?.Advice is { } advice) text.AppendLine().AppendLine().Append("Next: ").Append(advice);
        return text.ToString();
    }

    /// <summary>One check: how it ended, what was found and what to do next.</summary>
    public static void Add(StringBuilder text, CheckResult check)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(check);
        text.Append("  ").Append(Name(check.Status).PadRight(12)).AppendLine(check.Title);
        Add(text, check.Detail);
        if (check.Items.Any(item => item.Detail is not null))
        {
            foreach (var item in check.Items.Take(MostItems)) Add(text, "- " + item.Label + (item.Detail is null ? "" : ": " + item.Detail));
            if (check.Items.Count > MostItems) Add(text, "- and " + (check.Items.Count - MostItems) + " more");
        }
        if (check.Next is not null) Add(text, "Next: " + check.Next);
    }

    public static string Name(CheckStatus status) => status == CheckStatus.NotPresent ? "Not here" : status.ToString();

    /// <summary>How many checks ended in which way, worst first. A way that didn't happen isn't mentioned.</summary>
    public static string Summary(ScanResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return string.Join(". ", new[] { CheckStatus.Problem, CheckStatus.Incomplete, CheckStatus.Healthy, CheckStatus.Information, CheckStatus.NotPresent }
            .Where(status => result.Count(status) > 0).Select(status => Name(status) + ": " + result.Count(status))) + ".";
    }

    private static void Add(StringBuilder text, string line) => text.Append(' ', 14).AppendLine(line);
}
