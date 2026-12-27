// Repairs that were started and that nothing has confirmed, at the top of History. The records are the ones of the command line too, so one
// that was cut off there shows up here. Looking again repairs nothing, and only a person closes a record. The person's own records need no
// password. Those of the system belong to root, so they show only when somebody asks for them. Shell/OpenRepairsView.cs does this for Windows.
using System.Globalization;
using System.IO;
using KillerBench.Controls;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Recipes;
using KillerBench.Engine.Core.Texts;
using KillerBench.Engine.Linux;

namespace KillerBench.Shell;

public partial class MainWindow
{
    /// <summary>What a look said. A look counts only for the record as it was then. Seen is false when nobody could look.</summary>
    private sealed record RecordLook(RecordAnswer Record, CheckResult Row, bool Seen, bool Confirmed);

    private const string ListingRecords = "list";
    private readonly Dictionary<string, RecordLook> recordLooks = new(StringComparer.Ordinal);
    private IReadOnlyList<RecordAnswer> ownRecords = [];
    // Null until somebody asked for them, and again after a repair, because that can have left or closed one.
    private IReadOnlyList<RecordAnswer>? systemRecords;
    private bool systemMayHaveRecords;
    private string? recordsNote, runningRecord;

    /// <summary>What was looked at before is out of date when somebody comes back to History. The list of the system stays, so nobody types the password twice for it.</summary>
    private async Task ShowOpenRepairsAsync()
    {
        if (runningRecord is not null) return;
        recordLooks.Clear();
        recordsNote = null;
        await ReadOwnRecordsAsync();
        BuildOpenRepairs();
    }

    private async Task ReadOwnRecordsAsync()
    {
        try { (ownRecords, systemMayHaveRecords) = await Desk.Current.OpenRepairsAsync(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { (ownRecords, recordsNote) = ([], error.Message); }
    }

    private void BuildOpenRepairs()
    {
        static string L(string key) => LocalizedText.Get(key);
        bool shownBefore = OpenRepairs.Visibility == Visibility.Visible;
        OpenRepairs.Children.Clear();
        OpenRepairs.Visibility = Visibility.Collapsed;
        RecordAnswer[] shown = [.. ownRecords, .. systemRecords ?? [], .. recordLooks.Values.Where(look => look.Confirmed).Select(look => look.Record)];
        if (shown.Length == 0 && !systemMayHaveRecords && recordsNote is null) return;

        OpenRepairs.Visibility = Visibility.Visible;
        if (!shownBefore) Anim.FadeIn(OpenRepairs);
        OpenRepairs.Children.Add(Heading(L("Str_Review_Title"), 13));
        if (recordsNote is not null) OpenRepairs.Children.Add(Body(LocalizedText.Of(recordsNote), 13, new Thickness(0, 0, 0, 6)));
        if (shown.Length > 0) OpenRepairs.Children.Add(Body(L("Str_Review_Hint") + (systemRecords is { Count: > 0 } ? " " + L("Str_Review_Asks") : ""), 12, new Thickness(0, 0, 0, 8), "MutedTextBrush"));
        else if (systemRecords is not null) OpenRepairs.Children.Add(Body(L("Str_Review_None"), 13, new Thickness(0, 0, 0, 8)));
        foreach (var record in shown) OpenRepairs.Children.Add(RecordCard(record));
        if (!systemMayHaveRecords || systemRecords is not null) return;

        OpenRepairs.Children.Add(Body(L("Str_Review_Locked"), 13, new Thickness(0, 0, 0, 6)));
        bool listing = runningRecord == ListingRecords;
        var show = ResultsButton(L(listing ? "Str_Main_Stop" : "Str_Review_Show"), "OutlineButton");
        System.Windows.Automation.AutomationProperties.SetName(show, L(listing ? "Str_Main_Stop" : "Str_Review_Show"));
        System.Windows.Automation.AutomationProperties.SetHelpText(show, L("Str_Review_Locked"));
        show.HorizontalAlignment = HorizontalAlignment.Left;
        show.Margin = new Thickness(0, 0, 0, 10);
        show.IsEnabled = listing || Idle;
        show.Click += async (_, _) =>
        {
            if (listing) readCancellation?.Cancel();
            else await ListSystemRecordsAsync();
        };
        OpenRepairs.Children.Add(show);
    }

    private Border RecordCard(RecordAnswer record)
    {
        string title = LocalizedText.Of(RecordTitle(record));
        var look = recordLooks.GetValueOrDefault(record.Id);
        string about = string.Join(" ", new[]
        {
            record.StartedUtc is { } started ? LocalizedText.Format("Str_Review_Started", started.ToLocalTime().ToString("g", CultureInfo.CurrentCulture)) : null,
            record.InUse ? LocalizedText.Get("Str_Review_InUse") : record.State switch
            {
                OpenRepairState.WaitsForRestart when look is not { Confirmed: true } => LocalizedText.Get("Str_Review_RestartFirst"),
                OpenRepairState.Unreadable => LocalizedText.Get("Str_Review_Damaged"),
                _ => null
            }
        }.OfType<string>());
        return Review(new(title, about)
        {
            Answer = look is null ? null : ReviewAnswer(look.Row, title),
            Confirmed = look is { Confirmed: true },
            InUse = record.InUse,
            Running = runningRecord == record.Id,
            Free = Idle,
            CanLook = record.State != OpenRepairState.Unreadable,
            // Nobody can look at a damaged record, so that one can be closed right away.
            CanClose = look is { Seen: true } || record.State == OpenRepairState.Unreadable,
            Look = async () => await CheckRecordAsync(record),
            Close = async () => await CloseRecordAsync(record),
            Stop = () => readCancellation?.Cancel()
        });
    }

    private static string RecordTitle(RecordAnswer record) =>
        RepairRun.Named(record.Repair is { } repair ? LinuxRepairs.Find(repair)?.Title ?? repair : LocalizedText.Get("Str_Review_Unknown"), record.Target);

    private async Task ListSystemRecordsAsync()
    {
        if (!MayRun()) return;
        recordsNote = null;
        var answer = await AskAboutRecordsAsync(ListingRecords, new(HelperRequest.CurrentVersion, HelperTask.Records));
        if (answer?.Reply?.Records is { } records) systemRecords = records;
        else if (answer is not null) recordsNote = answer.Reply?.Text ?? answer.ExplainLook();
        SetScanLight(systemRecords is null ? "incomplete" : systemRecords.Count == 0 ? "ready" : "attention", LocalizedText.Get("Str_Review_Title"));
        BuildOpenRepairs();
    }

    private async Task CheckRecordAsync(RecordAnswer record)
    {
        if (!MayRun()) return;
        string title = RecordTitle(record);
        var answer = await AskAboutRecordsAsync(record.Id, new(HelperRequest.CurrentVersion, HelperTask.Review) { Record = record.Id });
        string said = LocalizedText.Get("Str_Repair_StoppedDetail");
        var status = CheckStatus.Incomplete;
        if (answer?.Reply is { Kind: HelperReplyKind.Review } review)
        {
            // When the record isn't open anymore, the look has proven the repair and closed it.
            var open = review.Records is [{ } still] ? still : null;
            (said, status) = (review.Text ?? "", review.Status ?? CheckStatus.Incomplete);
            recordLooks[record.Id] = new(open ?? record, Row(status), Seen: true, Confirmed: open is null);
            Replace(record, open);
        }
        else if (answer?.Reply is { } refused)
        {
            // Such as one that was closed on the command line in the meantime.
            said = refused.Text ?? "";
            Forget(record, About(title, said));
        }
        else if (answer is not null)
        {
            said = answer.ExplainLook();
            recordLooks[record.Id] = new(record, Row(status), Seen: false, Confirmed: false);
        }
        await ReadOwnRecordsAsync();
        Report(() => LocalizedText.Of(About(title, said)));
        SetScanLight(status switch { CheckStatus.Problem => "attention", CheckStatus.Incomplete => "incomplete", _ => "ready" }, () => LocalizedText.Of(said));
        BuildOpenRepairs();

        CheckResult Row(CheckStatus stands) => new(record.Id, "", title, stands, said);
    }

    private static string About(string title, string said) => (Phrase)$"{Phrase.From(title)}: {Phrase.From(said)}";

    /// <summary>Closes the record as it was when somebody looked at it. When it has changed since, it stays open.</summary>
    private async Task CloseRecordAsync(RecordAnswer record)
    {
        if (!MayRun()) return;
        string title = RecordTitle(record);
        Func<string> said;
        var seen = recordLooks.GetValueOrDefault(record.Id)?.Record ?? record;
        var answer = await AskAboutRecordsAsync(record.Id, new(HelperRequest.CurrentVersion, HelperTask.Close) { Record = record.Id, Fingerprint = seen.Fingerprint });
        if (answer?.Reply?.Closed is { } closed)
        {
            said = () => LocalizedText.Format(closed == CloseRepairOutcome.Closed ? "Str_Review_Closed" : "Str_Review_NotClosed", LocalizedText.Of(title));
            recordLooks.Remove(record.Id);
            if (closed == CloseRepairOutcome.Closed) Replace(record, null);
        }
        else
        {
            string why = About(title, answer is null ? LocalizedText.Get("Str_Repair_StoppedDetail") : answer.Reply?.Text ?? answer.Explain());
            said = () => LocalizedText.Of(why);
            // Without an answer nobody knows whether it was closed.
            if (answer is { Kind: HelperEnd.Answered or HelperEnd.GoesOn or HelperEnd.Lost }) Forget(record, why);
        }
        await ReadOwnRecordsAsync();
        Report(said);
        SetScanLight(answer?.Reply?.Closed == CloseRepairOutcome.Closed ? "ready" : "incomplete", said);
        BuildOpenRepairs();
    }

    private void Replace(RecordAnswer record, RecordAnswer? now) =>
        systemRecords = systemRecords is null ? null : [.. systemRecords.Select(one => one.Id == record.Id ? now : one).OfType<RecordAnswer>()];

    // What is known about this record isn't true anymore. One of the system is only seen again with the password.
    private void Forget(RecordAnswer record, string why)
    {
        recordLooks.Remove(record.Id);
        recordsNote = why;
        if (systemRecords?.Any(one => one.Id == record.Id) == true) systemRecords = null;
    }

    /// <summary>Null when it was stopped before anything had started.</summary>
    private async Task<HelperAnswer?> AskAboutRecordsAsync(string running, HelperRequest request)
    {
        using var stop = new CancellationTokenSource();
        readCancellation = stop;
        runningRecord = running;
        SetBusy(true);
        SetScanLight("running", LocalizedText.Get("Str_Review_Title"));
        BuildOpenRepairs();
        try { return await Desk.Current.AskAsync(request, new Progress<HelperReply>(), stop.Token); }
        catch (OperationCanceledException) { return null; }
        catch (Exception error) { return new(HelperEnd.Lost) { Said = error.Message }; }
        finally
        {
            readCancellation = null;
            runningRecord = null;
            SetBusy(false);
        }
    }
}
