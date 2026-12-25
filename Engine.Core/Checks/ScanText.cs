using System.Text;
using KillerBench.Engine.Core.Texts;

namespace KillerBench.Engine.Core.Checks;

/// <summary>A scan as plain text, for a terminal and for a text report.</summary>
public static class ScanText
{
    private const int MostItems = 20;
    /// <summary>What a report says when it was stopped. Its counts alone would read as if everything was looked at.</summary>
    internal static Phrase CutOff => $"Stopped before the end. What isn't listed here was not checked.";
    internal static Phrase Next(string advice) => $"Next: {Phrase.From(advice)}";

    /// <param name="language">The language of a report that a window saves. The raw output and the command line are English.</param>
    public static string Write(ScanResult result, ScanSubject? subject = null, ReportLanguage? language = null)
    {
        ArgumentNullException.ThrowIfNull(result);
        var said = language ?? ReportLanguage.English;
        var text = new StringBuilder(result.System).AppendLine();
        if (subject is not null) text.AppendLine(said.Plainly(subject.Title));
        foreach (var area in result.Checks.GroupBy(check => check.Area))
        {
            text.AppendLine().AppendLine(said.Plainly(area.Key));
            foreach (var check in area) Add(text, check, said);
        }
        text.AppendLine().Append(Summary(result, said));
        if (subject?.Stopped == true) text.Append(' ').Append(said.Text(CutOff));
        if (subject?.Advice is { } advice) text.AppendLine().AppendLine().Append(said.Text(Next(advice)));
        if (said.Note is { } note) text.AppendLine().AppendLine().Append(ReportLanguage.Plain(note));
        return text.ToString();
    }

    /// <summary>One check: how it ended, what was found and what to do next.</summary>
    public static void Add(StringBuilder text, CheckResult check, ReportLanguage? language = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(check);
        var said = language ?? ReportLanguage.English;
        int width = Enum.GetValues<CheckStatus>().Max(status => said.Plainly(Name(status)).Length) + 1;
        text.Append("  ").Append(said.Plainly(Name(check.Status)).PadRight(width)).AppendLine(said.Plainly(check.Title));
        Line(said.Plainly(check.Detail));
        if (check.Items.Any(item => item.Detail is not null))
        {
            foreach (var item in check.Items.Take(MostItems)) Line("- " + said.Plainly(item.Label) + (item.Detail is null ? "" : ": " + said.Plainly(item.Detail)));
            if (check.Items.Count > MostItems) Line("- " + said.Text($"and {check.Items.Count - MostItems} more"));
        }
        if (check.Next is not null) Line(said.Text(Next(check.Next)));

        void Line(string line) => text.Append(' ', width + 2).AppendLine(line);
    }

    public static string Name(CheckStatus status) => status == CheckStatus.NotPresent ? "Not here" : status.ToString();

    /// <summary>How many checks ended in which way, worst first. A way that didn't happen isn't mentioned.</summary>
    public static string Summary(ScanResult result, ReportLanguage? language = null)
    {
        ArgumentNullException.ThrowIfNull(result);
        return string.Join(". ", new[] { CheckStatus.Problem, CheckStatus.Incomplete, CheckStatus.Healthy, CheckStatus.Information, CheckStatus.NotPresent }
            .Where(status => result.Count(status) > 0).Select(status => (language ?? ReportLanguage.English).Plainly(Name(status)) + ": " + result.Count(status))) + ".";
    }
}
