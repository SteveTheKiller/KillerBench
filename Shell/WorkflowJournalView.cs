using System.IO;
using System.Text.Json;
using System.Windows;
using KillerBench.Engine;
using KillerBench.Engine.Core.Texts;
using static KillerBench.Engine.Core.Texts.Wording;

namespace KillerBench.Shell;

public partial class MainWindow
{
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<TextEvidence, WorkflowJournalSnapshot> historicalWorkflows = [];

    private static WorkflowResult BuildHistoricalWorkflowReport(WorkflowJournalSnapshot review)
    {
        var kind = Enum.Parse<WorkflowKind>(review.Kind);
        return new WorkflowResult(kind, review.Machine, review.StartedUtc,
            "Historical evidence - current verification required",
            [
                new WorkflowCheck((Phrase)$"Current health", CheckState.Unknown, OnlyAFile),
                new WorkflowCheck((Phrase)$"Recorded status", CheckState.Information, (Phrase)$"The saved file says: {(UnfinishedOnly(review) ? NothingWrong : Recorded(review.RecordedStatus))}."),
                new WorkflowCheck((Phrase)$"What is in the file", CheckState.Information, (Phrase)$"Checks: {review.CheckCount}. Repairs: {review.RepairCount}."),
                new WorkflowCheck((Phrase)$"File", CheckState.Information, review.Source)
            ], [], review.Source);
    }

    private static Phrase NothingWrong => $"Nothing wrong was found in what was checked";

    /// <summary>The same for a saved result. One whose checks can't be read keeps the status it was saved with.</summary>
    private static bool UnfinishedOnly(WorkflowJournalSnapshot saved)
    {
        if (saved.RecordedStatus != WorkflowStatus.NeedsAttention) return false;
        try { return UnfinishedOnly(saved.ReadWorkflow()); }
        catch (Exception error) when (error is InvalidDataException or InvalidOperationException or NotSupportedException) { return false; }
    }

    // Those that InWords takes from the window's own texts can't stand inside a sentence of the engine.
    private static Phrase Recorded(string status) => Ending(status) ?? status switch
    {
        WorkflowStatus.NeedsAttention => NeedsALook,
        WorkflowStatus.NoIssues => NothingWrong,
        WorkflowStatus.RepairsVerified => Confirmed,
        WorkflowStatus.RestartRequired => NeedsRestart,
        _ => Exact(status)
    };

    private void ShowSavedWorkflow(WorkflowJournalSnapshot review)
    {
        string text = "SAVED WORKFLOW / HISTORICAL EVIDENCE\n" + WorkflowJournalSnapshot.Scope +
            "\nRecorded machine: " + review.Machine + "\nWorkflow: " + review.Kind +
            "\nRecorded status: " + review.RecordedStatus + "\nStarted: " + review.StartedUtc.ToString("O") +
            "\nRecorded checks: " + review.CheckCount + " | Recorded repairs: " + review.RepairCount +
            "\nSource: " + review.Source + "\n\n" + JsonSerializer.Serialize(review.Record, Capture.JsonOptions);
        var source = new TextEvidence(review.Source, text.Split('\n'), false);
        var report = BuildHistoricalWorkflowReport(review);
        historicalWorkflows.Add(source, review);
        workflowSummaries.Add(source, report);
        RegisterSource(source);
        ShowEvidence();
        ModeLabel.Text = Controls.LocalizedText.Get("Str_Mode_Historical");
        RenderNamedWorkflowReport(report, null);
        SetOutputView();
    }

    private async void OnOpenWorkflowJournal(object sender, RoutedEventArgs e)
    {
        if (readCancellation is not null) return;
        var picker = new Controls.FileDialog(Controls.FileDialogMode.Open) { Title = Controls.LocalizedText.Get("Str_Advanced_OpenWorkflow"), Filter = Controls.LocalizedText.Get("Str_Advanced_Workflows") + " (JSON)|*.json", CheckFileExists = true };
        if (picker.ShowDialog(this) == true) await OpenSavedWorkflowAsync(picker.FileName);
    }

    private async Task OpenSavedWorkflowAsync(string file)
    {
        if (readCancellation is not null) return;
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        readCancellation = stop;
        SetCaptureBusy(true);
        Report(Controls.LocalizedText.Format("Str_Ui_Reading", Controls.LocalizedText.Get("Str_Advanced_Workflows")));
        try
        {
            var review = await Task.Run(() => WorkflowJournalReview.ReadAsync(file, stop.Token), stop.Token);
            stop.Token.ThrowIfCancellationRequested();
            ShowSavedWorkflow(review);
            Report(Controls.LocalizedText.Get("Str_Ui_SavedWorkflow"));
        }
        catch (Exception error) when (error is OperationCanceledException or IOException or InvalidDataException or
            UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            Report(error is OperationCanceledException ? Controls.LocalizedText.Get("Str_Ui_ReadStopped")
                : Controls.LocalizedText.Format("Str_Ui_Error", Controls.LocalizedText.Get("Str_Advanced_OpenWorkflow"), error.Message));
        }
        finally
        {
            readCancellation = null;
            SetCaptureBusy(false);
            SetScanLight("incomplete", Controls.LocalizedText.Get("Str_Tkp_ReferenceOnly"));
            if (closeAfterOperation) Close();
        }
    }
}
