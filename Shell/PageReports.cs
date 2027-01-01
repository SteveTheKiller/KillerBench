using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using KillerBench.Controls;
using KillerBench.Engine;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Symptoms;
using KillerBench.Engine.Evidence;
using KillerBench.Engine.Windows;
using KillerBench.Services;

namespace KillerBench.Shell;

// Reports of the pages that aren't one of the checks. They live with the checks' reports: live output, the table, History and saving.
// They have no workflow, so nothing they find is ever counted for an area on Home.
public partial class MainWindow
{
    /// <summary>What a page came to. Key is the tab it belongs to.</summary>
    private sealed record PageReport(string Key, string Title, ScanResult Scan)
    {
        /// <summary>The title in the window's language.</summary>
        public string ShownTitle => LocalizedText.Of(Title);
        public Symptom? Problem { get; init; }
        public RepairLook? Repair { get; init; }
        /// <summary>Repairs that first want to be told what to repair, so nothing was looked at for them.</summary>
        public IReadOnlyList<string> Offers { get; init; } = [];
        public bool Stopped { get; init; }
        public string? Advice { get; init; }
        public ResultsTable Table => ResultsTable.From(Scan.Checks, stopped: Stopped);
    }

    private readonly ConditionalWeakTable<TextEvidence, PageReport> pageReports = [];
    // The tab of a page that is running. A check's tab is found by the check instead.
    private CheckTab? runningPage;

    private void BeginPageRun(CheckTab tab)
    {
        runningPage = tab;
        SetCaptureBusy(true);
        ModeLabel.SetResourceReference(TextBlock.TextProperty, "Str_Mode_InProgress");
        runningWorkflowName = tab.Title;
        EvidenceTitle.Text = LocalizedText.Format("Str_Output_LiveRunning", tab.Title);
        workflowOutputActive = true;
        SourcesList.SelectedIndex = -1;
        SourcesList.IsEnabled = false;
        SearchBox.IsEnabled = false;
        EvidenceBox.Text = tab.Title + " / RUNNING\nTHIS PC: " + (App.DemoMode ? DemoWorkflow.MachineName : Environment.MachineName) + "\n\n";
        CoverageLabel.Text = LocalizedText.Get("Str_Output_LiveCoverage");
        ShowRawOutput();
    }

    private void FailPageRun(Exception error)
    {
        AppendWorkflowOutput(error.Message);
        SetScanLight("incomplete", LocalizedText.Get("Str_Ui_UnverifiedResult"));
    }

    private void EndPageRun()
    {
        readCancellation = null;
        workflowOutputActive = false;
        runningPage = null;
        SourcesList.IsEnabled = true;
        SearchBox.IsEnabled = true;
        SetCaptureBusy(false);
        ModeLabel.SetResourceReference(TextBlock.TextProperty, App.DemoMode ? "Str_Mode_DemoDiagnosis" : "Str_Mode_Ended");
        if (closeAfterOperation) Close();
    }

    private void RegisterPageReport(PageReport report, string raw)
    {
        // The raw output is what was read. The lines that came by while it ran say nothing more.
        EvidenceBox.Text = raw;
        // The list shows only the last path segment, so a title never carries a separator.
        string source = string.Join(' ', report.Title.Split('/', '\\', ':')) + " " + report.Scan.StartedUtc.ToLocalTime().ToString("HH.mm.ss");
        var text = new TextEvidence(source, raw.Replace("\r\n", "\n").Split('\n'), false);
        reports.Add(text, Investigation.Analyze(text));
        pageReports.Add(text, report);
        CompleteWorkflowOutput();
        RegisterSource(text);
        // The report lands under its own tab, even when another one was opened while it ran.
        if (OnToolsPage && checkTabs.FirstOrDefault(tab => tab.Key == report.Key) is { } own) CheckTabs.SelectedItem = own;
        RenderPageReport(report);
        SetOutputView();
        Report(() => report.ShownTitle + ": " + PageVerdict(report).Headline);
        SetScanLight(report.Repair is { } look ? RepairLight(look) : report.Table.Verdict switch { ResultsVerdict.Problems => "attention", ResultsVerdict.Incomplete => "incomplete", _ => "ready" }, () => PageVerdict(report).Headline);
    }

    private TextEvidence? LatestPageSource(string key) => sources.LastOrDefault(source => pageReports.TryGetValue(source, out var report) && report.Key == key);

    private bool OpenPageReport(string key)
    {
        if (LatestPageSource(key) is not { } source || !pageReports.TryGetValue(source, out var report)) return false;
        int index = sources.IndexOf(source);
        if (SourcesList.SelectedIndex == index)
        {
            evidence = source;
            ShowEvidence();
        }
        else SourcesList.SelectedIndex = index;
        AreaEvidencePanel.Visibility = Visibility.Collapsed;
        RenderPageReport(report);
        SetOutputView();
        return true;
    }

    private void RenderPageReport(PageReport report)
    {
        SetOutputOpen(true);
        rawView = false;
        BuildPageReport(report);
    }

    private void BuildPageReport(PageReport report)
    {
        reportAvailable = true;
        rebuildReport = () => BuildPageReport(report);
        ReportContent.Children.Clear();
        ShowReportMore(report);
        var host = new StackPanel();
        ReportContent.Children.Add(host);
        AddVerdict(host, PageVerdict(report), report.ShownTitle, report.Scan.StartedUtc);
        var actions = new WrapPanel { Margin = new Thickness(0, 4, 0, 12) };
        if (report.Problem is { } problem)
            foreach (var button in ProblemButtons(report, problem)) actions.Children.Add(button);
        if (report.Repair is { } look) AddRepairActions(host, actions, look);
        foreach (var button in actions.Children.OfType<Button>()) button.Margin = new Thickness(0, 0, 8, 6);
        if (actions.Children.Count > 0) host.Children.Add(actions);
        if (report.Scan.Checks.Count > 0)
        {
            NoteEnglish(host, report.Table.Rows.Select(row => row.Detail), detail => detail);
            host.Children.Add(BuildResultsTable(report.Table.Rows, name => name, detail => detail));
        }
        if (string.IsNullOrWhiteSpace(report.Advice)) return;
        host.Children.Add(Heading(LocalizedText.Get("Str_Report_NextStep"), 13));
        host.Children.Add(Body(LocalizedText.Of(report.Advice), 13, new Thickness(0, 0, 0, 12)));
    }

    private (string Headline, string Explain, string Tone) PageVerdict(PageReport report)
    {
        if (report.Repair is { } look) return RepairVerdict(look, report.ShownTitle);
        var table = report.Table;
        // Somebody has this problem, so "everything checked out" would be the wrong thing to say to them.
        return report.Problem is not null && table.Verdict == ResultsVerdict.AllGood
            ? (LocalizedText.Get("Str_Problem_NoCause"), LocalizedText.Get("Str_Problem_NoCauseDetail"), "StatusClearTextBrush")
            : VerdictWords(table, table.Rows.Count(row => row.CanFix), report.ShownTitle);
    }

    private SessionEntry PageEntry(TextEvidence source, PageReport report) => new(source, report.ShownTitle + " · " + report.Scan.StartedUtc.ToLocalTime().ToString("t"))
    {
        Summary = PageVerdict(report).Headline,
        Checks = report.Table.Rows.Select(row => HistoryRow(LocalizedText.Of(row.Title), row.Status switch
        {
            CheckStatus.Problem => row.CanFix ? CheckState.Repairable : CheckState.Attention,
            CheckStatus.Incomplete => CheckState.Unknown,
            CheckStatus.Healthy => CheckState.Clear,
            _ => CheckState.Information
        })).ToArray()
    };

    /// <summary>The selected page's report as it is saved: a web page or plain text. Null when the selection isn't one.</summary>
    private string? PageExport(bool html)
    {
        if (evidence is null || !pageReports.TryGetValue(evidence, out var report)) return null;
        var scan = report.Scan with { Checks = report.Table.Rows };
        var subject = new ScanSubject(report.Title, report.Advice, report.Repair?.Changed == true) { Stopped = report.Stopped };
        var language = LocalizedText.ForReport with { Note = EnglishNote(scan.Checks.Select(row => row.Detail), detail => detail) };
        return html ? ScanHtml.Write(scan, AppInfo.Version, subject, language) : ScanText.Write(scan, subject, language);
    }

    /// <summary>A check's report as it is saved, with the names that the window has for everything in it.</summary>
    /// <param name="source">The file of a saved report that is shown again.</param>
    private static string WorkflowPage(WorkflowResult result, bool html, bool repairs, string? source)
    {
        var answers = result.Checks.Select(check => check.Detail).Concat(result.Actions.Select(action => action.Detail)).Concat(result.Recipes.Select(recipe => recipe.Detail));
        var words = new WorkflowReportWords(LocalizedText.ForReport with { Note = EnglishNote(answers, Answer) })
        {
            Title = scope => LocalizedText.Get(scope == WorkflowReportScope.Diagnostics ? "Str_Ui_DiagnosticReport" : "Str_Ui_DiagnosticRepairReport"),
            Check = LocalizedText.Workflow, Status = status => status == result.Status ? InWords(result) : InWords(status), Row = DisplayReportCheckName, Answer = answer => LocalizedText.Of(Answer(answer)), Next = text => Known(LocalizeReportGuidance(text)),
            State = state => LocalizedText.Choice(state), Outcome = DescribeRecipeOutcome, Repair = RecipeName,
            Theme = name => LocalizedText.Get("Str_Theme_" + (name == "98SE" ? "SE98" : name.Replace(" ", "", StringComparison.Ordinal))), Accent = name => LocalizedText.Get("Str_Accent_" + name)
        };
        var scope = repairs ? WorkflowReportScope.DiagnosticsAndRepairs : WorkflowReportScope.Diagnostics;
        return html ? WorkflowReportExport.BuildHtml(result, scope, ThemeManager.Current.ToString(), ThemeManager.AccentChoiceFor(ThemeManager.Current).ToString(), source, words)
            : WorkflowReportExport.BuildText(result, scope, source, words);

        string Answer(string detail) => ShownAnswer(result.Kind, detail);
    }
}
