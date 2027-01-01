using System.IO;
using System.Windows.Controls;
using KillerBench.Controls;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Symptoms;
using KillerBench.Engine.Evidence;
using KillerBench.Engine.Windows;
using KillerBench.Engine.Workflows;

namespace KillerBench.Shell;

// What stands under each page of the Windows window (MoreSection.cs): where a person may want to go from there. Every sentence comes from
// a list that the app has anyway, and what a check came to comes from this session. Opening a page reads nothing from the computer.
public partial class MainWindow
{
    /// <summary>Where finished checks are kept from session to session. Null in the demo and in the checks of the window, which show nobody's old results.</summary>
    internal static string? SavedResults { get; set; }
    private const int MostSavedResults = 12, MostProblems = 24;
    private sealed record SavedResult(string Path, string Kind, string Status, bool Unfinished, DateTimeOffset At);
    private IReadOnlyList<SavedResult> savedResults = [];

    private ProblemIndex Problems => field ??= WindowsBench.Problems(Desk);

    // ---- One of each ----

    private MoreItem CheckItem(WorkflowDefinition check)
    {
        var (state, tone) = LastResult(LatestCheckSource(check.Kind));
        return new(LocalizedText.Workflow(check.Kind), LocalizedText.Of(WindowsBench.List.Find(check.Key)?.About ?? ""), () => { ShowToolsWorkspace(); OpenCheck(check.Kind); SetOutputOpen(false); }) { State = state, Tone = tone };
    }

    private MoreItem ToolItem(BenchTool tool)
    {
        if (WorkflowCatalog.Find(tool.Id) is { } check) return CheckItem(check);
        var (state, tone) = LastResult(LatestPageSource("repair " + tool.Id));
        return new(LocalizedText.Of(tool.Title), LocalizedText.Of(tool.About), () => { ShowToolsWorkspace(); OpenRepair(tool); SetOutputOpen(false); }) { State = state, Tone = tone };
    }

    private MoreItem ProblemItem(Symptom problem)
    {
        var (state, tone) = LastResult(LatestPageSource("problem " + problem.Id));
        return new(LocalizedText.Of(problem.Title), LocalizedText.Of(problem.Description), () => { ShowToolsWorkspace(); OpenProblem(problem); SetOutputOpen(false); }) { State = state, Tone = tone };
    }

    /// <summary>How a check or a page ended the last time in this session, and when. Nothing for a result from an earlier day.</summary>
    private (string? State, string Tone) LastResult(TextEvidence? source)
    {
        if (source is null || historicalWorkflows.TryGetValue(source, out _)) return (null, "MutedTextBrush");
        ((string Headline, string Explain, string Tone) Words, DateTimeOffset At)? last =
            pageReports.TryGetValue(source, out var page) ? (PageVerdict(page), page.Scan.StartedUtc)
            : workflowSummaries.TryGetValue(source, out var result) ? (CheckVerdict(result, LocalizedText.Workflow(result.Kind)), result.StartedUtc) : null;
        return last is { } known ? (LocalizedText.Format("Str_Results_Checked", known.Words.Headline, known.At.ToLocalTime().ToString("t")), known.Words.Tone) : (null, "MutedTextBrush");
    }

    // ---- The groups ----

    private MoreGroup ProblemGroup(string title, IEnumerable<Symptom> problems) => new(title, [.. problems.Select(ProblemItem)]);

    /// <summary>What else the area has.</summary>
    private MoreGroup AreaGroup(string area, params IEnumerable<string> except) => new(LocalizedText.Format("Str_More_Area", TitleOf(area)),
        [.. WindowsBench.List.Areas.Single(own => own.Id == area).Tools.Where(tool => !except.Contains(tool.Id, StringComparer.Ordinal)).Select(ToolItem)]);

    private static string TitleOf(string area) => ToolCategories.Single(own => own.Id == area).Title;
    private static string TitleOf(BenchTool tool) => WorkflowCatalog.Find(tool.Id) is { } check ? LocalizedText.Workflow(check.Kind) : LocalizedText.Of(tool.Title);
    private static IReadOnlyList<BenchTool> ToolsOf(string area) => WindowsBench.List.Areas.Single(own => own.Id == area).Tools;

    /// <summary>For an area itself: everything it has, its problems, and what its checks can fix and look at. Nothing from another area, however much
    /// room is left: a problem with the printer is no help to somebody who looks at the privacy settings.</summary>
    private MoreGroup[] InArea(ToolCategory area) =>
    [
        new("", [.. area.Tools.Select(kind => CheckItem(WorkflowCatalog.All.Single(check => check.Kind == kind)))]) { Whole = true },
        new(LocalizedText.Get("Str_Advanced_Repairs"), [.. area.Repairs.Select(ToolItem)]) { Whole = true },
        ProblemGroup(LocalizedText.Get("Str_Search_Problems"), Problems.In(area.Id)) with { Whole = true },
        ProblemGroup(LocalizedText.Get("Str_More_Helps"), HelpedIn(area.Id)),
        NeedsGroup(area.Id),
        .. AboutArea(area.Id)
    ];

    /// <summary>The problems whose page stands in another area, and that a check or a repair of this one helps with.</summary>
    private IEnumerable<Symptom> HelpedIn(string area) => ToolsOf(area).SelectMany(tool => Problems.For(tool.Id)).Distinct().Except(Problems.In(area));

    /// <summary>What the area needs from other ones.</summary>
    private MoreGroup NeedsGroup(string area) => new(LocalizedText.Get(area == "BitLocker" ? "Str_More_BeforeEncrypting" : "Str_More_NewComputer"), [.. WindowsBench.Needs(area).Select(ToolItem)]);

    /// <summary>What the area's checks can fix, for a page that is about something else in it. It comes last.</summary>
    /// <param name="own">The check whose page it is.</param>
    private static MoreGroup AreaFixes(string area, WorkflowDefinition? own = null) => FixGroup(LocalizedText.Format("Str_More_AreaFixes", TitleOf(area)), ToolsOf(area), own);

    /// <summary>What is only said about an area: what its checks can fix, what each of them looks at, and what can be changed there.</summary>
    private static MoreGroup[] AboutArea(string area)
    {
        var tools = ToolsOf(area);
        return
        [
            FixGroup(LocalizedText.Get("Str_More_CanFix"), tools),
            .. tools.SelectMany(tool => AboutTool(tool, tools.Count == 1 ? LocalizedText.Get("Str_More_Looks") : LocalizedText.Format("Str_More_LooksOf", TitleOf(tool))))
        ];
    }

    /// <summary>What some checks can fix.</summary>
    /// <param name="own">The check whose page it is. That page says its own repairs above.</param>
    private static MoreGroup FixGroup(string title, IEnumerable<BenchTool> tools, WorkflowDefinition? own = null) =>
        new(title, [.. tools.Select(tool => WorkflowCatalog.Find(tool.Id)).OfType<WorkflowDefinition>().SelectMany(FixesOf).Distinct().Except(own is null ? [] : FixesOf(own)).Select(fix => new MoreItem(fix.Title, fix.About))]);

    private static MoreGroup[] AboutTool(BenchTool tool, string title) =>
    [
        new(title, [.. tool.Looks.Select(look => DetailItem(tool, look))]),
        new(LocalizedText.Get("Str_More_Changes"), [.. tool.Changes.Select(change => DetailItem(tool, change))])
    ];

    /// <summary>The privacy settings have names in every language already, the ones that stand in the options of their check.</summary>
    private static MoreItem DetailItem(BenchTool tool, ToolDetail detail) =>
        new((tool.Id == "privacy" ? PrivacyTextConverter.NameOf(detail.Name) : null) ?? LocalizedText.Of(detail.Name), LocalizedText.Of(detail.About));

    /// <summary>The rest of the area's problems, without the ones that stand on the page already.</summary>
    private MoreGroup OtherProblems(string area, params IEnumerable<Symptom> shown) =>
        ProblemGroup(LocalizedText.Format("Str_More_AreaProblems", TitleOf(area)), Problems.In(area).Concat(HelpedIn(area)).Except(shown));

    /// <summary>Problems of the whole computer: the first of every area, then the second of every area, and so on. The search has them all.
    /// Only for a page that is about the whole computer itself.</summary>
    private IEnumerable<Symptom> SomeProblems() =>
        ToolCategories.SelectMany(area => Problems.In(area.Id).Select((problem, place) => (problem, place))).OrderBy(found => found.place).Select(found => found.problem).Take(MostProblems);

    /// <summary>For a check or a repair: the problems it helps with, what it looks at, its neighbors, their problems, and what these can fix.</summary>
    private MoreGroup[] AfterTool(string id)
    {
        string area = WindowsBench.List.AreaOf(id).Id;
        // The full scan goes through every area.
        if (WorkflowCatalog.Find(id) is { Kind: WorkflowKind.CommonProblems })
            return [AreaGroup(area, id), ProblemGroup(LocalizedText.Get("Str_Guided_Title"), SomeProblems())];
        var helps = Problems.For(id);
        MoreGroup[] own = WindowsBench.List.Find(id) is { } tool ? AboutTool(tool, LocalizedText.Get("Str_More_Looks")) : [];
        return [ProblemGroup(LocalizedText.Get("Str_More_Helps"), helps), .. own, NeedsGroup(area), AreaGroup(area, id), OtherProblems(area, helps), AreaFixes(area, WorkflowCatalog.Find(id))];
    }

    /// <summary>For a problem: its repairs that ask something first, the checks that go further, and the problems it could be instead.</summary>
    /// <param name="named">What the page has a button for already.</param>
    private MoreGroup[] AfterProblem(Symptom problem, params IEnumerable<string> named)
    {
        BenchTool[] tools = [.. Problems.ToolsOf(problem).Select(WindowsBench.List.Find).OfType<BenchTool>()];
        BenchTool[] left = [.. tools.Where(tool => !named.Contains(tool.Id, StringComparer.Ordinal))];
        string area = WindowsBench.AreaOf(problem);
        var like = Problems.Like(problem);
        return
        [
            new(LocalizedText.Get("Str_More_Fixes"), [.. left.Where(tool => WindowsRepairs.All.Contains(tool.Id)).Select(ToolItem)]),
            new(LocalizedText.Get("Str_More_Checks"), [.. left.Where(tool => !WindowsRepairs.All.Contains(tool.Id)).Select(ToolItem)]),
            ProblemGroup(LocalizedText.Get("Str_More_Similar"), like),
            OtherProblems(area, [problem, .. like]),
            AreaGroup(area, tools.Select(tool => tool.Id)),
            AreaFixes(area)
        ];
    }

    // ---- The pages ----

    /// <summary>What the open tab leads on to. Built again whenever a result arrives, because the cards say how each one went.</summary>
    private void ShowTabMore()
    {
        if (CheckTabs.SelectedItem is not CheckTab tab) return;
        if (tab.Problem is { } problem) ShowMore(PageMore, PageScroll, AfterProblem(problem));
        else if (tab.Repair is { } repair) ShowMore(PageMore, PageScroll, AfterTool(repair.Id));
        else if (tab.Workflow is { } check) ShowMore(ToolMore, ToolScroll, AfterTool(check.Key));
        else if (CurrentArea is { } area) ShowMore(AreaMore, AreaCheckScroll, InArea(area));
    }

    /// <summary>What an area leads on to when it was opened from Home. Once it has been checked, its results stand above that.</summary>
    private void ShowAreaSummaryMore(ToolCategory area, bool recorded) =>
        ShowMore(AreaSummaryMore, AreaEvidencePanel, recorded ? [AreaGroup(area.Id), OtherProblems(area.Id), .. AboutArea(area.Id)] : InArea(area));

    private void ShowReportMore(PageReport report)
    {
        if (report.Problem is { } problem) ShowMore(ReportMore, ReportScroll, AfterProblem(problem, ToolsNamedIn(report, problem)));
        else if (report.Repair is { } look) ShowMore(ReportMore, ReportScroll, AfterTool(look.Recipe.Id));
    }

    /// <summary>History leads to a first result while it is empty, and to the next one afterward.</summary>
    private void ShowHistoryMore() => ShowMore(HistoryMore, HistoryScroll,
        new(LocalizedText.Get("Str_Guided_Title"), [.. GuidedSymptoms.Select(symptom => CheckItem(WorkflowCatalog.All.Single(check => check.Kind == symptom.Workflow)) with { Title = symptom.Title, About = symptom.Description })]),
        // What was checked in this session stands in the list above already.
        new(LocalizedText.Get("Str_More_Saved"), [.. savedResults.Where(saved => !sources.Any(source => workflowSummaries.TryGetValue(source, out var result) && result.StartedUtc == saved.At)).Select(SavedItem)]),
        ProblemGroup(LocalizedText.Get("Str_Search_Problems"), SomeProblems()));

    private MoreItem SavedItem(SavedResult saved) => new(
        (Enum.TryParse<WorkflowKind>(saved.Kind, out var kind) ? LocalizedText.Workflow(kind) : saved.Kind) + " · " + saved.At.ToLocalTime().ToString("g"),
        saved.Unfinished ? LocalizedText.Get("Str_Results_Incomplete") : InWords(saved.Status), async () => await OpenSavedWorkflowAsync(saved.Path));

    /// <summary>Lists the newest results of earlier sessions. A file that can't be read is left out here, and Open workflow says what is wrong with it.</summary>
    private async Task ReadSavedResultsAsync()
    {
        if (SavedResults is not { } folder) return;
        savedResults = await Task.Run(async () =>
        {
            var found = new List<SavedResult>();
            try
            {
                if (!Directory.Exists(folder)) return found;
                foreach (var file in new DirectoryInfo(folder).EnumerateFiles("workflow-*.json").OrderByDescending(file => file.LastWriteTimeUtc).Take(MostSavedResults))
                {
                    try
                    {
                        var saved = await WorkflowJournalReview.ReadAsync(file.FullName).ConfigureAwait(false);
                        found.Add(new(file.FullName, saved.Kind, saved.RecordedStatus, UnfinishedOnly(saved), saved.StartedUtc));
                    }
                    catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or OperationCanceledException) { }
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
            return found;
        });
        ShowHistoryMore();
    }
}
