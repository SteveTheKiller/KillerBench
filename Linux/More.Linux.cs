// What stands under each page of the Linux window (Shell/MoreSection.cs): where a person may want to go from there. Every sentence comes
// from the engine's own lists, and what a check came to comes from this session. Shell/MorePages.cs does this for Windows.
using System.Globalization;
using KillerBench.Controls;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Symptoms;
using KillerBench.Engine.Linux;

namespace KillerBench.Shell;

public partial class MainWindow
{
    private const string CheckKey = "check ";

    // ---- One of each ----

    private MoreItem CheckItem(BenchTool check)
    {
        var (state, tone) = LastResult(check);
        return new(check.Title, check.About, () => { ShowToolsWorkspace(); OpenCheck(check); SetOutputOpen(false); }) { State = state, Tone = tone };
    }

    private MoreItem ProblemItem(Symptom problem)
    {
        var last = LatestReport(ProblemKey(problem));
        return new(problem.Title, problem.Description, () => { ShowToolsWorkspace(); OpenProblem(problem); SetOutputOpen(false); })
        {
            State = last is null ? null : CheckedAt(Words(last).Headline, last),
            Tone = last is null ? "MutedTextBrush" : Words(last).Tone
        };
    }

    private static string CheckedAt(string headline, PageReport report) =>
        LocalizedText.Format("Str_Results_Checked", headline, report.Scan.StartedUtc.ToLocalTime().ToString("t", CultureInfo.CurrentCulture));

    /// <summary>What the newest run with this check in it says about it. A run that was cut off before it got there says that nobody knows.</summary>
    private (string? State, string Tone) LastResult(BenchTool check)
    {
        if (session.FindLast(report => report.Plan.Any(own => own.Id == check.Id)) is not { } last) return (null, "MutedTextBrush");
        if (last.Scan.Checks.FirstOrDefault(result => result.Id == check.Id) is not { } result) return (CheckedAt(LocalizedText.Get("Str_Choice_CheckState_Unknown"), last), "TextBrush");
        return (CheckedAt(LocalizedText.Get(StateWord(result)), last), result.Status switch
        {
            CheckStatus.Problem => result.CanFix ? "StatusFixTextBrush" : "StatusLookTextBrush",
            CheckStatus.Healthy => "StatusClearTextBrush",
            _ => "TextBrush"
        });
    }

    // ---- The groups ----

    private MoreGroup ProblemGroup(string title, IEnumerable<Symptom> problems) => new(title, [.. problems.Select(ProblemItem)]);

    /// <summary>What else the area looks at.</summary>
    private MoreGroup AreaGroup(ToolCategory area, params IEnumerable<string> except) =>
        new(LocalizedText.Format("Str_More_Area", area.Title), [.. area.Tools.Where(tool => !except.Contains(tool.Id, StringComparer.Ordinal)).Select(CheckItem)]);

    /// <summary>The rest of the area's problems, then those of the other areas. None that stands on the page already.</summary>
    private MoreGroup[] OtherProblems(ToolCategory area, params IEnumerable<Symptom> shown)
    {
        Symptom[] here = [.. LinuxSymptoms.Index.In(area.Name).Except(shown)];
        return [ProblemGroup(LocalizedText.Format("Str_More_AreaProblems", area.Title), here), ProblemGroup(LocalizedText.Get("Str_More_Problems"), SomeProblems(here.Concat(shown)))];
    }

    // The first of every area, then the second of every area, and so on, so that each part of the computer has its turn.
    private static IEnumerable<T> InTurns<T>(Func<ToolCategory, IEnumerable<T>> of) =>
        ToolCategories.SelectMany(area => of(area).Select((item, place) => (item, place))).OrderBy(found => found.place).Select(found => found.item);

    private static IEnumerable<Symptom> SomeProblems(params IEnumerable<Symptom> except) => InTurns(area => LinuxSymptoms.Index.In(area.Name).Except(except));

    /// <summary>For a check: the problems it helps with, its neighbors, and then other problems.</summary>
    private MoreGroup[] AfterCheck(LinuxCheck check)
    {
        var helps = LinuxSymptoms.Index.For(check.Id);
        return [ProblemGroup(LocalizedText.Get("Str_More_Helps"), helps), AreaGroup(AreaOf(check), check.Id), .. OtherProblems(AreaOf(check), helps)];
    }

    /// <summary>For a problem: the ones it could be instead, and the checks of its area that it doesn't look at.</summary>
    private MoreGroup[] AfterProblem(Symptom problem)
    {
        var area = AreaOf(LinuxSymptoms.Checks(problem.Id)[0]);
        var like = LinuxSymptoms.Index.Like(problem);
        return [ProblemGroup(LocalizedText.Get("Str_More_Similar"), like), .. OtherProblems(area, [problem, .. like]), AreaGroup(area, LinuxSymptoms.Index.ToolsOf(problem))];
    }

    /// <summary>For a look at a whole area or at everything.</summary>
    private MoreGroup[] AfterScan(ToolCategory? area)
    {
        Symptom[] here = area is null ? [] : [.. LinuxSymptoms.Index.In(area.Name)];
        return
        [
            ProblemGroup(area is null ? "" : LocalizedText.Format("Str_More_AreaProblems", area.Title), here),
            ProblemGroup(LocalizedText.Get(area is null ? "Str_Guided_Title" : "Str_More_Problems"), SomeProblems(here))
        ];
    }

    // ---- The pages ----

    /// <summary>What the open tab leads on to. Built again whenever a result arrives, because the cards say how each one went.</summary>
    private void ShowTabMore()
    {
        if (CheckTabs.SelectedItem is not CheckTab { IsArea: false } tab) return;
        ShowMore(PageMore, PageScroll, tab.Problem is { } problem ? AfterProblem(problem) : tab.Checks is [var only] ? AfterCheck(only) : AfterScan(null));
    }

    private void ShowReportMore(PageReport report) => ShowMore(ReportMore, ReportScroll,
        report.Problem is { } problem ? AfterProblem(problem)
        : report.Key.StartsWith(CheckKey, StringComparison.Ordinal) && report.Plan is [var only] ? AfterCheck(only)
        : AfterScan(ToolCategories.FirstOrDefault(area => report.Key == "area " + area.Id)));

    /// <summary>History leads to a first result while it is empty, and to the next one afterward.</summary>
    private void ShowHistoryMore() => ShowMore(HistoryMore, HistoryScroll,
        ProblemGroup(LocalizedText.Get("Str_Guided_Title"), SomeProblems()),
        new(LocalizedText.Get("Str_Shell_Tools"), [.. InTurns(area => area.Tools).Select(CheckItem)]));
}
