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
        return new(LocalizedText.Of(check.Title), LocalizedText.Of(check.About), () => { ShowToolsWorkspace(); OpenCheck(check); SetOutputOpen(false); }) { State = state, Tone = tone };
    }

    private MoreItem ProblemItem(Symptom problem)
    {
        var last = LatestReport(ProblemKey(problem));
        return new(LocalizedText.Of(problem.Title), LocalizedText.Of(problem.Description), () => { ShowToolsWorkspace(); OpenProblem(problem); SetOutputOpen(false); })
        {
            State = last is null ? null : CheckedAt(Words(last).Headline, last),
            Tone = last is null ? "MutedTextBrush" : Words(last).Tone
        };
    }

    private MoreItem RepairItem(LinuxRepair repair)
    {
        var last = LatestReport(RepairKey(repair));
        return new(LocalizedText.Of(repair.Title), LocalizedText.Of(repair.Effects), () => { if (Idle) ShowRepair(repair); })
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

    /// <summary>The repairs that this system is offered and that belong to an area, in the order of its checks.</summary>
    private static LinuxRepair[] RepairsIn(ToolCategory area) => [.. area.Tools.SelectMany(tool => Desk.Current.Repairs.Where(repair => repair.Check == tool.Id))];

    /// <summary>For an area itself: all of its checks and repairs, its problems, and what its checks look at. Nothing from another area, however
    /// much room is left. A problem looks at up to ten checks here, so that one of the area's checks is among them doesn't make it the area's.</summary>
    private MoreGroup[] InArea(ToolCategory area) =>
    [
        new("", [.. area.Tools.Select(CheckItem)]) { Whole = true },
        new(LocalizedText.Get("Str_Advanced_Repairs"), [.. RepairsIn(area).Select(RepairItem)]) { Whole = true },
        ProblemGroup(LocalizedText.Get("Str_Search_Problems"), LinuxSymptoms.Index.In(area.Name)) with { Whole = true },
        .. AboutArea(area)
    ];

    /// <summary>What is only said about an area: what each of its checks looks at.</summary>
    private static IEnumerable<MoreGroup> AboutArea(ToolCategory area) => area.Tools.Select(check => LooksGroup(LocalizedText.Format("Str_More_LooksOf", LocalizedText.Of(check.Title)), check.Looks));

    private static MoreGroup LooksGroup(string title, IReadOnlyList<ToolDetail> looks) => new(title, [.. looks.Select(look => new MoreItem(LocalizedText.Of(look.Name), LocalizedText.Of(look.About)))]);

    /// <summary>The rest of the area's problems, without the ones that stand on the page already.</summary>
    private MoreGroup OtherProblems(ToolCategory area, params IEnumerable<Symptom> shown) =>
        ProblemGroup(LocalizedText.Format("Str_More_AreaProblems", area.Title), LinuxSymptoms.Index.In(area.Name).Except(shown));

    // The first of every area, then the second of every area, and so on, so that each part of the computer has its turn.
    private static IEnumerable<T> InTurns<T>(Func<ToolCategory, IEnumerable<T>> of) =>
        ToolCategories.SelectMany(area => of(area).Select((item, place) => (item, place))).OrderBy(found => found.place).Select(found => found.item);

    /// <summary>Problems of the whole computer. Only for a page that is about the whole computer itself.</summary>
    private static IEnumerable<Symptom> SomeProblems() => InTurns(area => LinuxSymptoms.Index.In(area.Name));

    /// <summary>The other repairs of this check. Only those that were tried on this system.</summary>
    private MoreGroup RepairGroup(LinuxCheck check, LinuxRepair? except = null) =>
        new(LocalizedText.Get("Str_More_CanFix"), [.. Desk.Current.Repairs.Where(repair => repair.Check == check.Id && repair.Id != except?.Id).Select(RepairItem)]);

    /// <summary>For a check: what can be repaired there, the problems it helps with, what it looks at, what else these problems look at, its neighbors,
    /// and their problems.</summary>
    private MoreGroup[] AfterCheck(LinuxCheck check)
    {
        var helps = LinuxSymptoms.Index.For(check.Id);
        var beside = LinuxSymptoms.Index.Beside(check.Id);
        return
        [
            RepairGroup(check),
            ProblemGroup(LocalizedText.Get("Str_More_Helps"), helps),
            LooksGroup(LocalizedText.Get("Str_More_Looks"), check.Looks),
            BesideGroup(beside),
            AreaGroup(AreaOf(check), [check.Id, .. beside]),
            OtherProblems(AreaOf(check), helps),
            AreaFixes(AreaOf(check), check.Id)
        ];
    }

    /// <summary>For a repair: what else can be repaired there, the problems it can be good for, what else these look at, and the checks of its area,
    /// its own first.</summary>
    private MoreGroup[] AfterRepair(LinuxRepair repair)
    {
        if (LinuxChecks.Find(repair.Check) is not { } check) return [];
        var helps = LinuxSymptoms.Index.For(check.Id);
        var beside = LinuxSymptoms.Index.Beside(check.Id);
        return [RepairGroup(check, repair), ProblemGroup(LocalizedText.Get("Str_More_Helps"), helps), BesideGroup(beside), AreaGroup(AreaOf(check), beside), OtherProblems(AreaOf(check), helps), AreaFixes(AreaOf(check), check.Id)];
    }

    /// <summary>The area's other repairs, for a page that is about something else in it. They come last.</summary>
    /// <param name="shown">The checks whose repairs stand on the page already.</param>
    private MoreGroup AreaFixes(ToolCategory area, params IEnumerable<string> shown) =>
        new(LocalizedText.Format("Str_More_AreaFixes", area.Title), [.. RepairsIn(area).Where(repair => !shown.Contains(repair.Check, StringComparer.Ordinal)).Select(RepairItem)]);

    /// <summary>The other checks that somebody with one of these problems needs.</summary>
    private MoreGroup BesideGroup(IReadOnlyList<string> checks) =>
        new(LocalizedText.Get("Str_More_Beside"), [.. checks.SelectMany(id => ToolCategories.SelectMany(area => area.Tools).Where(tool => tool.Id == id)).Select(CheckItem)]);

    /// <summary>For a problem: what can be repaired there, the ones it could be instead, and the checks of its area that it doesn't look at.</summary>
    /// <param name="looked">Its report has the repairs next to what was found.</param>
    private MoreGroup[] AfterProblem(Symptom problem, bool looked)
    {
        var area = AreaOf(LinuxSymptoms.Checks(problem.Id)[0]);
        var like = LinuxSymptoms.Index.Like(problem);
        var checks = LinuxSymptoms.Index.ToolsOf(problem);
        LinuxRepair[] fixes = looked ? [] : [.. checks.SelectMany(check => Desk.Current.Repairs.Where(repair => repair.Check == check))];
        return
        [
            new(LocalizedText.Get("Str_More_Fixes"), [.. fixes.Select(RepairItem)]),
            ProblemGroup(LocalizedText.Get("Str_More_Similar"), like),
            OtherProblems(area, [problem, .. like]),
            AreaGroup(area, checks),
            AreaFixes(area, checks)
        ];
    }

    /// <summary>For a look at a whole area or at everything.</summary>
    private MoreGroup[] AfterScan(ToolCategory? area) =>
        area is null ? [ProblemGroup(LocalizedText.Get("Str_Guided_Title"), SomeProblems())] : [OtherProblems(area), AreaGroup(area)];

    // ---- The pages ----

    /// <summary>What the open tab leads on to. Built again whenever a result arrives, because the cards say how each one went.</summary>
    private void ShowTabMore()
    {
        if (CheckTabs.SelectedItem is not CheckTab tab) return;
        if (!tab.IsArea) ShowMore(PageMore, PageScroll, tab.Repair is { } repair ? AfterRepair(repair) : tab.Problem is { } problem ? AfterProblem(problem, looked: false) : tab.Checks is [var only] ? AfterCheck(only) : AfterScan(null));
        else if (CurrentArea is { } area) ShowMore(AreaMore, AreaCheckScroll, InArea(area));
    }

    /// <summary>What an area leads on to when it was opened from Home. Once it has been checked, its results stand above that.</summary>
    private void ShowAreaSummaryMore(ToolCategory area, bool recorded) =>
        ShowMore(AreaSummaryMore, AreaEvidencePanel, recorded ? [AreaGroup(area), OtherProblems(area), .. AboutArea(area)] : InArea(area));

    private void ShowReportMore(PageReport report) => ShowMore(ReportMore, ReportScroll,
        report.Repair is { } run ? AfterRepair(run.Repair)
        : report.Problem is { } problem ? AfterProblem(problem, looked: true)
        : report.Key.StartsWith(CheckKey, StringComparison.Ordinal) && report.Plan is [var only] ? AfterCheck(only)
        : AfterScan(ToolCategories.FirstOrDefault(area => report.Key == "area " + area.Id)));

    /// <summary>History leads to a first result while it is empty, and to the next one afterward.</summary>
    private void ShowHistoryMore() => ShowMore(HistoryMore, HistoryScroll,
        SavedGroup(),
        ProblemGroup(LocalizedText.Get("Str_Guided_Title"), SomeProblems()),
        new(LocalizedText.Get("Str_Shell_Tools"), [.. InTurns(area => area.Tools).Select(CheckItem)]));
}
