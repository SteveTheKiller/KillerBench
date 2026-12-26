// What this account can't read, root can. A row that says so has a button, and one password answers for every such row of the report.
// The command line does the same with --deeper.
using KillerBench.Controls;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Linux;

namespace KillerBench.Shell;

public partial class MainWindow
{
    /// <summary>The button for a row that this account couldn't read. Null where root can't help either, or where nothing here asks for a password.</summary>
    private Button? DeeperOffer(PageReport report, CheckResult row)
    {
        if (report.Deeper || report.FromBefore || !DeeperLook.IsClosed(row) || Desk.Current.NoHelper is not null) return null;
        var button = OfferButton(LocalizedText.Get("Str_Deeper_Look"));
        button.Click += async (_, _) => await LookDeeperAsync(report, row);
        return button;
    }

    private async Task LookDeeperAsync(PageReport report, CheckResult row)
    {
        if (!MayRun() || LinuxChecks.Find(row.Id) is not { } check) return;
        if (report.Problem is not null || report.Repair is not null)
        {
            // There a check is judged for the problem or the repair, so its full answer comes on its own page.
            ShowToolsWorkspace();
            OpenCheck(new BenchTool(check.Id, check.Title));
            report = new(CheckKey + check.Id, () => check.Title, report.Scan with { Checks = [row] }, [check]);
        }
        using var stop = new CancellationTokenSource();
        BeginRun(stop, report.Key, report.Name(), null);
        AppendOutput(LocalizedText.Get("Str_Repair_Password"));
        HelperAnswer? answer = null;
        ScanResult? full = null;
        string? wrong = null;
        try
        {
            answer = await Desk.Current.AskAsync(new(HelperRequest.CurrentVersion, HelperTask.Deeper) { Checks = DeeperLook.In(report.Scan) }, new Progress<HelperReply>(), stop.Token);
            if (answer.Reply?.Scan is { } root)
            {
                // The report can be an old one, so both halves of an answer are read now.
                LinuxCheck[] again = [.. DeeperLook.Again(report.Scan, root).Select(LinuxChecks.Find).OfType<LinuxCheck>()];
                var now = again.Length == 0 ? null : await Desk.Current.ScanAsync(again, new Progress<CheckResult>(), stop.Token);
                full = DeeperLook.Merge(report.Scan with { Checks = [.. report.Scan.Checks.Select(old => now?.Checks.FirstOrDefault(result => result.Id == old.Id) ?? old)] }, root);
            }
        }
        catch (OperationCanceledException) { answer = null; }
        catch (Exception error) { wrong = error.Message; }
        EndRun(null);
        if (full is not null) { Register(report with { Scan = full, Deeper = true }, show: true); return; }
        // The report from before comes back, and the footer says why there is nothing new. Stop can come before the password or after it.
        ShowReport(report);
        string why = LocalizedText.Of(wrong ?? (answer is null ? LocalizedText.Get("Str_Repair_StoppedDetail") : answer.Kind == HelperEnd.Dismissed ? LocalizedText.Get("Str_Deeper_None") : answer.Reply?.Text ?? answer.Explain()));
        SetScanLight("incomplete", why);
        Report(why);
    }
}
