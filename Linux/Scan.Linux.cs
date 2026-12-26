// Running checks and showing what they came to.
using System.Globalization;
using System.IO;
using System.Windows.Input;
using KillerBench.Controls;
using KillerBench.Engine.Core;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Symptoms;
using KillerBench.Engine.Linux;
using KillerBench.Services;
using KillerFamily.Compat;

namespace KillerBench.Shell;

/// <summary>What a run came to. Key is the tab or the area it belongs to.</summary>
/// <param name="Name">Its title. That of a check, a problem or a repair is English, as the raw output.</param>
/// <param name="Plan">The checks it was to run. "Check again" runs them once more. Empty for a problem: its checks are judged for the
/// problem and not for the computer, so no area is scored by them.</param>
internal sealed record PageReport(string Key, Func<string> Name, ScanResult Scan, IReadOnlyList<LinuxCheck> Plan)
{
    public bool Stopped { get; init; }
    /// <summary>The same in the language of the moment.</summary>
    public string Title => LocalizedText.Of(Name());
    public ResultsTable Table => ResultsTable.From(Scan.Checks, stopped: Stopped);
    /// <summary>The problem that was looked into, when it was one.</summary>
    public Symptom? Problem { get; init; }
    /// <summary>The repair, when the report is about a look at one or about the repair itself.</summary>
    public RepairRun? Repair { get; init; }
    /// <summary>The answers of root are in it, so nobody is asked for the password again.</summary>
    public bool Deeper { get; init; }
    /// <summary>It is from before this session, so it can only be read.</summary>
    public bool FromBefore { get; init; }
    /// <summary>The log file that it is about, when somebody opened one. It says nothing about this computer.</summary>
    public SavedLog? Log { get; init; }
    /// <summary>Its title and what to try next, for the text and for the file that is saved.</summary>
    public ScanSubject Subject => new(Name(), Problem?.Guidance, Repair?.Changed == true) { Stopped = Stopped };
    public string Raw => ScanText.Write(Scan, Subject);
    /// <summary>What is saved: a web page or plain text, in the language that the window shows it in.</summary>
    public string Saved(bool html) => html ? ScanHtml.Write(Scan with { Checks = Table.Rows }, AppInfo.Version, Subject, LocalizedText.ForReport)
        : ScanText.Write(Scan, Subject, LocalizedText.ForReport) + Environment.NewLine;
}

/// <summary>One line of a report in History: a check, how it stands, and the color that goes with it.</summary>
public sealed record SessionCheck(string Name, string State, Brush Tone);

/// <summary>A report of this session, as History lists it.</summary>
public sealed record SessionReport(string Label, string Summary, IReadOnlyList<SessionCheck> Checks)
{
    internal PageReport? Report { get; init; }
    public Visibility ChecksVisibility => Checks.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    public override string ToString() => Label;
}

public partial class MainWindow
{
    private const int MostReports = 50;
    private readonly List<PageReport> session = [];
    /// <summary>The last answer of each check, and the checks whose last run was cut off before they had one.</summary>
    private readonly Dictionary<string, CheckResult> latest = [];
    private readonly HashSet<string> cutOff = [];
    private readonly Dictionary<ToolCategory, DateTimeOffset> looked = [];
    private PageReport? shown;
    private string? runningKey;

    private bool Idle => readCancellation is null && !workflowOutputActive;

    /// <summary>Asked by everything that starts a run. An update that is about to end the program would cut it off, so then the footer says why nothing starts.</summary>
    private bool MayRun() => Idle && !RefuseForUpdate();

    // ---- Running ----

    private async void OnMainGo(object? sender, RoutedEventArgs e)
    {
        if (CheckTabs.SelectedItem is CheckTab { Repair: { } repair }) await LookAtRepairAsync(repair);
        else if (CheckTabs.SelectedItem is CheckTab { Problem: { } problem }) await RunProblemAsync(problem);
        else if (CheckTabs.SelectedItem is CheckTab { Checks: { } checks } tab) await RunChecksAsync(tab.Key, () => tab.EnglishTitle, checks);
    }

    private async void OnOverviewCheck(object? sender, RoutedEventArgs e)
    {
        if (!MayRun()) return;
        ShowToolsWorkspace();
        OpenPage(CheckTab.FullScan, _ => CheckTab.ForFullScan());
        if (CheckTabs.SelectedItem is CheckTab { Checks: { } checks } tab) await RunChecksAsync(tab.Key, () => tab.EnglishTitle, checks);
    }

    /// <summary>Runs checks and shows their report. With a part of Home, Home stays and the part shows how it went.</summary>
    private async Task RunChecksAsync(string key, Func<string> name, IReadOnlyList<LinuxCheck> checks, ToolCategory? part = null)
    {
        if (!MayRun()) return;
        using var stop = new CancellationTokenSource();
        var found = new List<CheckResult>();
        var started = DateTimeOffset.UtcNow;
        BeginRun(stop, key, name(), part);
        var ends = Enum.GetValues<CheckStatus>().ToDictionary(status => status, status => LocalizedText.Of(ScanText.Name(status)));
        int widest = ends.Values.Max(word => word.Length);
        // Made on the window's thread, so every answer arrives there and in order.
        var progress = new Progress<CheckResult>(result =>
        {
            found.Add(result);
            AppendOutput("  " + ends[result.Status].PadRight(widest) + " " + LocalizedText.Of(result.Title));
            SetScanFraction((double)found.Count / checks.Count);
        });
        PageReport report;
        try { report = new(key, name, await Desk.Current.ScanAsync(checks, progress, stop.Token), checks); }
        catch (Exception error)
        {
            // Stopped, or something nobody expected. What was read still counts, and the rest is unknown.
            if (error is not OperationCanceledException) AppendOutput(error.Message);
            string system = await Task.Run(() => Desk.Current.SystemName);
            CheckResult[] read = [.. checks.Select(check => found.Find(result => result.Id == check.Id)).OfType<CheckResult>()];
            report = new(key, name, new(system, started, DateTimeOffset.UtcNow - started, read), checks) { Stopped = true };
        }
        EndRun(part);
        Register(report, show: part is null);
        // Someone who went to another page meanwhile stays there. The part's color waits on Home.
        if (part is not null && WorkspaceNavigation.SelectedIndex == 0 && TerminalPanel.Visibility != Visibility.Visible) ShowHome();
    }

    private static string ProblemKey(Symptom problem) => "problem " + problem.Id;

    private void OpenProblem(Symptom problem) => OpenPage(ProblemKey(problem), key => CheckTab.ForProblem(key, problem));

    /// <summary>Looks for the cause of a problem and shows the report under its tab.</summary>
    private async Task RunProblemAsync(Symptom problem)
    {
        if (!MayRun()) return;
        using var stop = new CancellationTokenSource();
        var started = DateTimeOffset.UtcNow;
        BeginRun(stop, ProblemKey(problem), problem.Title, null);
        var progress = new Progress<string>(AppendOutput);
        PageReport report;
        try
        {
            var result = await Desk.Current.LookAsync(problem, progress, stop.Token);
            report = new(ProblemKey(problem), () => problem.Title, result.Scan, []) { Problem = problem, Stopped = result.Stopped };
        }
        catch (Exception error)
        {
            // Nobody expected this, so nothing is known, and it isn't called fine.
            AppendOutput(error.Message);
            string system = await Task.Run(() => Desk.Current.SystemName);
            report = new(ProblemKey(problem), () => problem.Title, new(system, started, DateTimeOffset.UtcNow - started, []), []) { Problem = problem, Stopped = true };
        }
        EndRun(null);
        Register(report, show: true);
    }

    private void BeginRun(CancellationTokenSource stop, string key, string title, ToolCategory? part)
    {
        title = LocalizedText.Of(title);
        readCancellation = stop;
        runningKey = key;
        runningWorkflowName = title;
        homeScanPart = part;
        if (part is not null) { part.IsRunning = true; part.Refresh(); }
        SetBusy(true);
        SetScanLight("running", title);
        Report(title + ": " + LocalizedText.Get("Str_Status_Running"));
        shown = null;
        EvidenceTitle.Text = LocalizedText.Format("Str_Output_LiveRunning", title);
        EvidenceBox.Text = title + "\n\n";
        CoverageLabel.Text = "";
        workflowOutputActive = true;
        SearchBox.IsEnabled = false;
        ShowRawOutput();
        if (part is not null) ShowHome();
    }

    private void EndRun(ToolCategory? part)
    {
        workflowOutputActive = false;
        readCancellation = null;
        runningKey = null;
        homeScanPart = null;
        if (part is not null) part.IsRunning = false;
        SearchBox.IsEnabled = true;
        SetBusy(false);
    }

    private void SetBusy(bool busy)
    {
        MainGo.IsEnabled = CheckTabs.IsEnabled = OverviewCheckButton.IsEnabled = WorkspaceNavigation.IsEnabled = SessionHistory.IsEnabled = !busy;
        // A run that began on Home keeps the machine live, so its part can pulse. Clicks on it wait.
        SystemAreas.IsEnabled = !busy || homeScanPart is not null;
        CancelButton.IsEnabled = busy;
        TitleSearchBox.IsEnabled = !busy;
        EnableMore(!busy);
        if (busy) CloseTitleSearch();
        RefreshCheckActions();
    }

    private void MarkRunningCheckTab(bool running)
    {
        Mark(runningCheckTab, false);
        runningCheckTab = running ? checkTabs.FirstOrDefault(tab => tab.Key == runningKey) : null;
        Mark(runningCheckTab, true);

        void Mark(CheckTab? tab, bool runs)
        {
            if (tab is null) return;
            tab.IsRunning = runs;
            ShowTabState(CheckTabs.ContainerFromItem(tab));
        }
    }

    /// <summary>What a person follows while something runs, so it is in their language. The report's own text replaces it afterward.</summary>
    private void AppendOutput(string line)
    {
        EvidenceBox.AppendText(LocalizedText.Of(line) + "\n");
        EvidenceBox.ScrollToEnd();
    }

    private void Register(PageReport report, bool show)
    {
        session.Add(report);
        if (session.Count > MostReports) session.RemoveAt(0);
        // Root answers for some checks of a report that can be an old one. The others may have been checked since, so they stay as they are.
        foreach (var check in report.Plan.Where(check => !report.Deeper || DeeperLook.Needs(check.Id)))
        {
            // An answer from before a run that was cut off is older than what nobody read now, so it doesn't stand in for it.
            if (report.Scan.Checks.FirstOrDefault(result => result.Id == check.Id) is { } result) { latest[check.Id] = result; cutOff.Remove(check.Id); }
            else if (!report.Deeper) { latest.Remove(check.Id); cutOff.Add(check.Id); }
        }
        foreach (var area in ToolCategories.Where(area => report.Plan.Any(area.Has)))
            if (!report.Deeper || !looked.ContainsKey(area)) looked[area] = report.Scan.StartedUtc;
        RefreshMap();
        RefreshSessionHistory();
        if (show)
        {
            // The report lands under its own tab, even when another one was opened while it ran.
            if (OnToolsPage && checkTabs.FirstOrDefault(tab => tab.Key == report.Key) is { } own) CheckTabs.SelectedItem = own;
            ShowReport(report);
        }
        RefreshCheckResultsButton();
        Report(() => report.Title + ": " + Words(report).Headline);
        SetScanLight(report.Log is not null ? "incomplete" : report.Repair is { } run ?RepairLight(run) : report.Table.Verdict switch { ResultsVerdict.Problems => "attention", ResultsVerdict.Incomplete => "incomplete", _ => "ready" }, () => Words(report).Headline);
        _ = KeepAsync(report);   // SavedReports.Linux.cs
    }

    // ---- The report ----

    private static (string Headline, string Explain, string Tone) Words(PageReport report)
    {
        if (report.Repair is { } run) return RepairWords(report, run);
        var table = report.Table;
        if (report.Log is not null)
            return (table.Verdict == ResultsVerdict.Problems ? VerdictWords(table, 0, report.Title).Headline : LocalizedText.Get("Str_Results_Incomplete"), LocalizedText.Get("Str_Tkp_ReferenceOnly"), table.Verdict == ResultsVerdict.Problems ? "StatusLookTextBrush" : "TextBrush");
        // Somebody has this problem, so "everything checked out" would be the wrong thing to say to them.
        if (report.Problem is not null && table.Verdict == ResultsVerdict.AllGood)
            return (LocalizedText.Get("Str_Problem_NoCause"), LocalizedText.Get("Str_Problem_NoCauseDetail"), "StatusClearTextBrush");
        // A note can offer a repair too, but it isn't one of the problems that are counted here.
        return VerdictWords(table, table.Rows.Count(row => row is { Status: CheckStatus.Problem, CanFix: true }), report.Title);
    }

    private void ShowReport(PageReport report, bool raw = false)
    {
        shown = report;
        AreaEvidencePanel.Visibility = Visibility.Collapsed;
        ShowEvidence();
        BuildReport(report);
        rawView = raw;
        SetOutputView();
    }

    private void BuildReport(PageReport report)
    {
        reportAvailable = true;
        rebuildReport = () => { ShowEvidence(); BuildReport(report); };
        ReportContent.Children.Clear();
        ShowReportMore(report);
        var host = new StackPanel();
        ReportContent.Children.Add(host);
        var words = Words(report);
        // What can be repaired now is for a new check to say.
        if (report.FromBefore) words.Explain = LocalizedText.Get("Str_Ui_SavedWorkflow") + (report.Stopped ? " " + LocalizedText.Of(ScanText.CutOff) : "");
        AddVerdict(host, words, report.Title, report.Scan.StartedUtc, dated: report.FromBefore);
        if (report.Repair is { } run)
        {
            AddRepairActions(host, report, run);
            // The check that ran again can still offer the repair whose end nobody knows. That one has to be looked into first.
            host.Children.Add(BuildResultsTable(report.Table.Rows, name => name, detail => detail, offer: row => Offers(report, row, run.IsOpen ? run.Repair : null)));
            return;
        }
        var again = ResultsButton(LocalizedText.Get("Str_Results_CheckAgain"), "OutlineButton");
        again.Margin = new Thickness(0, 0, 8, 6);
        again.Click += async (_, _) =>
        {
            if (report.Problem is not { } problem) { await RunChecksAsync(report.Key, report.Name, report.Plan); return; }
            if (!MayRun()) return;
            // From History the page isn't open, and what runs always shows under its own tab.
            ShowToolsWorkspace();
            OpenProblem(problem);
            await RunProblemAsync(problem);
        };
        // A later version may not have the checks of an old report anymore.
        if (report.Problem is not null || report.Plan.Count > 0) host.Children.Add(new WrapPanel { Margin = new Thickness(0, 4, 0, 12), Children = { again } });
        if (report.Scan.Checks.Count > 0) host.Children.Add(BuildResultsTable(report.Table.Rows, name => name, detail => detail, offer: row => Offers(report, row)));
        if (report.Problem is not { Guidance.Length: > 0 } asked) return;
        host.Children.Add(Heading(LocalizedText.Get("Str_Report_NextStep"), 13));
        host.Children.Add(Body(LocalizedText.Of(asked.Guidance), 13, new Thickness(0, 0, 0, 12)));
    }

    /// <summary>The report's text with numbered lines, and only those that have the filter's word.</summary>
    private void ShowEvidence()
    {
        if (shown is not { } report || workflowOutputActive) return;
        EvidenceTitle.Text = report.Title;
        EvidenceBox.Text = NumberedLines.Of(report.Log?.Lines ?? report.Raw.ReplaceLineEndings("\n").Split('\n'),SearchBox.Text ?? "", out int matches);
        CoverageLabel.Text = LocalizedText.Format("Str_Output_WorkflowCoverage", Words(report).Headline, report.Scan.Checks.Count, report.Repair?.Changed == true ? 1 : 0, matches.ToString("N0", CultureInfo.CurrentCulture));
    }

    private void OnFind(object? sender, RoutedEventArgs e) => ShowEvidence();

    private PageReport? LatestReport(string key) => session.FindLast(report => report.Key == key);

    private bool OpenTabReport(CheckTab tab)
    {
        if (LatestReport(tab.Key) is not { } report) return false;
        ShowReport(report);
        return true;
    }

    private void RefreshCheckResultsButton() =>
        CheckResultsButton.Visibility = CheckTabs.SelectedItem is CheckTab tab && LatestReport(tab.Key) is not null ? Visibility.Visible : Visibility.Collapsed;

    private void OnCheckResults(object? sender, RoutedEventArgs e)
    {
        if (Idle && CheckTabs.SelectedItem is CheckTab tab) OpenTabReport(tab);
    }

    // ---- Home: the machine, and one area's summary ----

    private CheckResult[] AnswersOf(ToolCategory area) => [.. LinuxChecks.All.Where(area.Has).Select(check => latest.GetValueOrDefault(check.Id)).OfType<CheckResult>()];
    private int NotReached(ToolCategory area) => LinuxChecks.All.Count(check => area.Has(check) && cutOff.Contains(check.Id));

    private void RefreshMap()
    {
        foreach (var area in ToolCategories)
        {
            var answers = AnswersOf(area);
            int notReached = NotReached(area);
            area.Score = answers.Length + notReached == 0 ? null : OverviewScore.From(answers, notReached);
            area.StateKey = area.Score is null ? "Str_Workspace_NotChecked" : App.DemoMode ? "Str_Mode_DemoDiagnosis" : "Str_Session_ReadableReport";
            area.Refresh();
        }
        RefreshOverviewHero(OverviewScore.From(latest.Values, cutOff.Count));
    }

    /// <summary>All that is known about one area, put together from the last answer of each of its checks.</summary>
    private PageReport AreaReport(ToolCategory area) =>
        new("area " + area.Id, () => area.Title, new(session.FindLast(report => report.Log is null)?.Scan.System ?? "", looked[area], TimeSpan.Zero, AnswersOf(area)), area.Scan) { Stopped = NotReached(area) > 0 };

    private void ShowAreaEvidence()
    {
        if (!Idle || SystemAreas.SelectedItem is not ToolCategory area) return;
        // The sidebar marks the area whose summary is open, and the page behind it is that area's too.
        SelectAreaTab();
        MarkArea(area);
        AreaTitle.Text = area.Title;
        SelectedAreaArt.Id = area.Id;
        AreaDescription.Text = area.Description;
        AreaReviewCards.Children.Clear();
        AreaCoverageChart.Children.Clear();
        AreaCoverageChart.ColumnDefinitions.Clear();
        AreaMetricChart.Children.Clear();
        AreaMetricChart.Visibility = Visibility.Collapsed;
        bool recorded = area.Score is not null;
        AreaCoverageChart.Visibility = AreaDetailActions.Visibility = AreaStateChart.Visibility = AreaStateLegend.Visibility = recorded ? Visibility.Visible : Visibility.Collapsed;
        AreaBeforeCheck.Visibility = recorded ? Visibility.Collapsed : Visibility.Visible;
        AreaSectionTitle.SetResourceReference(TextBlock.TextProperty, recorded ? "Str_Area_ReviewNext" : "Str_Area_ChooseChecks");
        if (area.Score is { } score)
        {
            AreaState.Text = area.EvidenceState + ", " + looked[area].ToLocalTime().ToString("g", CultureInfo.CurrentCulture);
            AddAreaCoverage("Str_Report_Checked", score.Ran, score.Total, 0);
            AddAreaCoverage("Str_Report_NeedsReview", score.NeedsAttention, score.Total, 1);
            AddAreaCoverage("Str_Report_Incomplete", score.Unknown, score.Total, 2);
            BuildAreaStateChart(score);
            var report = AreaReport(area);
            foreach (var disk in report.Scan.Checks.Where(check => check.Status != CheckStatus.Incomplete).SelectMany(check => check.Disks ?? []).Where(disk => disk.Total > 0).Take(6))
                AreaMetricChart.Children.Add(SpaceBar(LocalizedText.Format("Str_Area_SpaceUsed", disk.Name, LocalizedText.Of(Say.Size(disk.Used)), LocalizedText.Of(Say.Size(disk.Total))), (double)disk.Used / disk.Total, disk.IsFull ? "WarnBrush" : "OkBrush"));
            if (AreaMetricChart.Children.Count > 0) AreaMetricChart.Visibility = Visibility.Visible;
            CheckResult[] review = [.. report.Table.Rows.Where(row => row.Status is CheckStatus.Problem or CheckStatus.Incomplete)];
            foreach (var row in review.Take(2)) AreaReviewCards.Children.Add(ReviewCard(LocalizedText.Of(row.Title), LocalizedText.Get(StateWord(row)), LocalizedText.Of(row.Detail)));
            if (review.Length == 0) AreaReviewCards.Children.Add(AreaCard(Body(Words(report).Explain, 13, new Thickness(0))));
            if (review.Length > 2) AreaReviewCards.Children.Add(Body(LocalizedText.Format("Str_Report_MoreReviewItems", review.Length - 2), 12, new Thickness(0, 0, 0, 8), "MutedTextBrush"));
        }
        else AreaState.SetResourceReference(TextBlock.TextProperty, "Str_Workspace_NotChecked");
        ShowAreaSummaryMore(area, recorded);
        SetAreaEvidenceMode(true);
        ReportPane.Visibility = ConsolePane.Visibility = StartGuide.Visibility = ConsoleSearchPanel.Visibility = Visibility.Collapsed;
        SetOutputOpen(true);
    }

    private void OnAreaOpenReport(object? sender, RoutedEventArgs e)
    {
        if (!Idle || SystemAreas.SelectedItem is not ToolCategory { Score: not null } area) return;
        SetAreaEvidenceMode(false);
        ShowReport(AreaReport(area), raw: sender is Button { Tag: "raw" });
    }

    // A press on a part selects it before the click says what to do, so only the keyboard opens the summary by moving to a part.
    private bool pointerSelects;

    private void OnMachinePartDown(object sender, MouseButtonEventArgs e)
    {
        pointerSelects = true;
        Dispatcher.BeginInvoke(new Action(() => pointerSelects = false), System.Windows.Threading.DispatcherPriority.Background);
    }

    private void OnSystemAreaSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (!pointerSelects) ShowAreaEvidence();
    }

    private void OnMachinePartUp(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source || ItemsControl.ContainerFromElement(SystemAreas, source)?.DataContext is not ToolCategory part) return;
        e.Handled = true;
        OpenOrRunPart(part);
    }

    private void OnMachinePartKey(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Space) || SystemAreas.SelectedItem is not ToolCategory part) return;
        e.Handled = true;
        OpenOrRunPart(part);
    }

    /// <summary>A part that was looked at shows what was found. Any other gets checked, while Home stays.</summary>
    private async void OpenOrRunPart(ToolCategory part)
    {
        if (!Idle) return;
        pointerSelects = true;
        SystemAreas.SelectedItem = part;
        pointerSelects = false;
        if (part.Score is not null) { SetAreaEvidenceMode(false); ShowReport(AreaReport(part)); }
        else await RunChecksAsync("area " + part.Id, () => part.Title, part.Scan, part);
    }

    // ---- History ----

    private static string StateWord(CheckResult row) => "Str_Choice_CheckState_" + row.Status switch
    {
        CheckStatus.Problem => row.CanFix ? "Repairable" : "Attention",
        CheckStatus.Incomplete => "Unknown",
        CheckStatus.Healthy => "Clear",
        _ => "Information"
    };

    private static string StateBrush(CheckResult row) => row.Status switch
    {
        CheckStatus.Problem => row.CanFix ? "DangerRed" : "WarnBrush",
        CheckStatus.Incomplete => "MutedTextBrush",
        CheckStatus.Healthy => "OkBrush",
        _ => "TextBrush"
    };

    private void RefreshSessionHistory()
    {
        var selected = (SessionHistory.SelectedItem as SessionReport)?.Report;
        SessionReport[] rows = [.. session.Select(report => new SessionReport(report.Title + " · " + report.Scan.StartedUtc.ToLocalTime().ToString("t", CultureInfo.CurrentCulture), Words(report).Headline,
            [.. report.Table.Rows.Select(row => new SessionCheck(LocalizedText.Of(row.Title), LocalizedText.Get(StateWord(row)), (Brush)FindResource(StateBrush(row))))]) { Report = report })];
        SessionHistory.ItemsSource = rows;
        SessionHistory.SelectedItem = rows.FirstOrDefault(row => ReferenceEquals(row.Report, selected));
        HistoryEmpty.Visibility = rows.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        ShowHistoryMore();
        ShowTabMore();
    }

    // The row opens in place with its outcome and checks. The full report opens from the row's own buttons.
    private void OnHistorySelected(object? sender, SelectionChangedEventArgs e) { }

    private void OnHistoryOpenReport(object? sender, RoutedEventArgs e)
    {
        if (!Idle || (sender as FrameworkElement)?.DataContext is not SessionReport { Report: { } report } row) return;
        SessionHistory.SelectedItem = row;
        ShowReport(report, raw: sender is Button { Tag: "raw" });
    }

    // ---- Saving ----

    private async void OnExportReport(object? sender, RoutedEventArgs e)
    {
        if (shown is not { } report || workflowOutputActive) return;
        string kind = LocalizedText.Get("Str_Ui_DiagnosticReport");
        var picker = new Controls.FileDialog(FileDialogMode.Save)
        {
            Filter = kind + " (HTML)|*.html|" + kind + " (TXT)|*.txt", FileName = "KillerBench-report", AddExtension = true, Title = LocalizedText.Get("Str_ExportReport")
        };
        if (picker.ShowDialog(this) != true) return;
        await SaveAsync(picker.FileName, report.Saved(html: picker.FilterIndex == 1), kind);
    }

    private async void OnExportActivity(object? sender, RoutedEventArgs e)
    {
        var entries = activity.ToArray();
        string kind = LocalizedText.Get("Str_ExportActivityHint");
        var picker = new Controls.FileDialog(FileDialogMode.Save)
        {
            Title = kind, Filter = "TXT (*.txt)|*.txt|CSV (*.csv)|*.csv|HTML (*.html)|*.html", DefaultExt = ".txt", AddExtension = true,
            FileName = "KillerBench-activity-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)
        };
        if (picker.ShowDialog(this) != true) return;
        var format = picker.FilterIndex switch { 2 => SessionActivityFormat.Csv, 3 => SessionActivityFormat.Html, _ => SessionActivityFormat.Text };
        await SaveAsync(picker.FileName, SessionActivityExport.Format(entries, format), kind);
    }

    private async Task SaveAsync(string path, string text, string kind)
    {
        try
        {
            await ReportFile.SaveAsync(path, text);
            Report(LocalizedText.Format("Str_Ui_Saved", kind, path));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        { Report(LocalizedText.Format("Str_Ui_Error", kind, ReportFile.Why(error, path))); }
    }
}
