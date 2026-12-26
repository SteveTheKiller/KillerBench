// Finished runs from before this session. They are kept on the disk (Engine.Linux/SavedReports.cs) and stand in History under "Results from before".
// An old one is only something to read: it colors nothing on Home and offers no repair.
using System.Globalization;
using System.IO;
using KillerBench.Controls;
using KillerBench.Engine.Linux;

namespace KillerBench.Shell;

public partial class MainWindow
{
    private IReadOnlyList<PageReport> savedReports = [];
    /// <summary>The last file that is being written. The window waits for it before it closes.</summary>
    private Task keeping = Task.CompletedTask;

    private async Task KeepAsync(PageReport report)
    {
        // How a repair ended has a record of its own, and a log file is still where it was.
        if (report.Repair is not null || report.Log is not null ||Desk.Current.Kept is not { } kept) return;
        var saved = new SavedReport(report.Key, report.Name(), report.Scan) { Problem = report.Problem?.Id, Plan = [.. report.Plan.Select(check => check.Id)], Stopped = report.Stopped };
        var writing = keeping = Task.Run(() => kept.Save(saved));
        try { await writing; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        { Report(LocalizedText.Format("Str_Ui_Error", LocalizedText.Get("Str_Ui_DiagnosticReport"), error.Message)); }
    }

    private void FinishKeeping()
    {
        try { keeping.Wait(TimeSpan.FromSeconds(3)); }
        catch (AggregateException) { }   // KeepAsync has said it
    }

    private async Task ReadSavedReportsAsync()
    {
        var found = Desk.Current.Kept is { } kept ? await Task.Run(kept.Read) : [];
        savedReports = [.. found.Select(FromBefore)];
        ShowHistoryMore();
    }

    private static PageReport FromBefore(SavedReport saved)
    {
        LinuxCheck[] plan = [.. saved.Plan.Select(LinuxChecks.Find).OfType<LinuxCheck>()];
        var problem = saved.Problem is { } id ? LinuxSymptoms.Catalog.FindSymptom(id) : null;
        // The names of an area and of the full scan are the window's own words, so they come from there again.
        var area = ToolCategories.FirstOrDefault(one => saved.Key == "area " + one.Id);
        Func<string> name = area is not null ? () => area.Title : saved.Key == CheckTab.FullScan ? () => CheckTab.ForFullScan().EnglishTitle : () => saved.Title;
        // What could be repaired then may not be there anymore, so nothing is called repairable now.
        return new(saved.Key, name, saved.Scan with { Checks = [.. saved.Scan.Checks.Select(check => check with { Repairs = [] })] }, plan) { Problem = problem, Stopped = saved.Stopped, FromBefore = true };
    }

    /// <summary>Every kept run that isn't in this session's own list, the newest first.</summary>
    private MoreGroup SavedGroup() => new(LocalizedText.Get("Str_More_Saved"),
        [.. savedReports.Where(old => !session.Any(own => own.Key == old.Key && own.Scan.StartedUtc == old.Scan.StartedUtc)).Select(old =>
            new MoreItem(old.Title + " · " + old.Scan.StartedUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture), Words(old).Headline, () => OpenSavedReport(old)))]) { Whole = true };

    private void OpenSavedReport(PageReport report)
    {
        if (!Idle) return;
        ShowReport(report);
        SetScanLight("incomplete", () => LocalizedText.Get("Str_Ui_SavedWorkflow"));
        Report(() => LocalizedText.Get("Str_Ui_SavedWorkflow"));
    }
}
