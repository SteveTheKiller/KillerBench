using System.Windows;
using KillerBench.Engine;
using KillerBench.Engine.Core.Texts;

namespace KillerBench.Shell;

public partial class MainWindow
{
    private static Phrase OneTransfer => $"Background transfer";
    private static Phrase AnotherTry => $"Another try for a transfer";
    private static Phrase LookAtTheTransfer => $"See how the transfer is doing, also in the app that it belongs to, before you ask for another try.";

    private BitsInventoryResult? bitsInventory;
    private void OnBitsSelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        BitsRetryConsent?.IsChecked = false;
        RefreshBitsRetryAvailability();
    }
    private void RefreshBitsRetryAvailability()
    {
        if (BitsRetryButton is null || BitsRetryConsent is null || BitsRetryAvailability is null) return;
        bool eligible = false;
        string detail = Controls.LocalizedText.Get("Str_Bits_RetryAvailability");
        if (bitsInventory is { } inventory && BitsSelection.SelectedItem is Guid id)
        {
            eligible = BitsRetry.IsEligible(inventory, id, new WindowsBitsRetryHost().OwnerAccount);
            Phrase why = eligible ? (Phrase)$"You can ask Windows to try this transfer again. KillerBench looks at it once more right before, and may still say no."
                : (Phrase)$"Windows can't be asked to try this transfer again. That only works when everything about it could be read, when it belongs to your own account, and when it ended with an error. A paused transfer stays paused.";
            detail = Controls.LocalizedText.Of(why);
        }
        BitsRetryConsent.IsEnabled = eligible;
        BitsRetryButton.IsEnabled = eligible;
        BitsRetryAvailability.Text = detail;
    }
    private void SetBitsInventory(BitsInventoryResult? inventory)
    {
        bitsInventory = inventory;
        BitsSelection.ItemsSource = inventory?.Jobs.Select(job => job.Id).ToArray();
        BitsSelection.SelectedIndex = -1;
        RefreshBitsRetryAvailability();
    }
    private void OnBitsScopeChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (BitsSelection is not null) SetBitsInventory(null);
    }
    private void OnReviewBitsJob(object sender, RoutedEventArgs e)
    {
        if (readCancellation is not null) return;
        if (bitsInventory is null || BitsSelection.SelectedItem is not Guid id)
        { Report(Controls.LocalizedText.Format("Str_Ui_RunFirst", Controls.LocalizedText.Workflow(WorkflowKind.BackgroundTransfers)) + " " + Controls.LocalizedText.Get("Str_Bits_Review")); return; }
        var review = BitsJobReview.Review(bitsInventory, id);
        var selected = review.Selected;
        string text = "BITS JOB REVIEW / RETAINED SNAPSHOT\n" + id + "\nScope: " + review.Scope +
            "\nName: " + selected?.Name + "\nOwner: " + selected?.Owner + "\nState: " + selected?.State +
            "\nError: " + selected?.Error + "\n\n" + string.Join("\n", review.Notes);
        BeginWorkflowOutput(WorkflowKind.BackgroundTransfers);
        AppendWorkflowOutput(text);
        var checks = new[]
        {
            new WorkflowCheck("Selected transfer", CheckState.Information,
                "Name: " + (selected?.Name ?? "Not reported") + ". Owner: " + (selected?.Owner ?? "Not reported") + ". State: " + (selected?.State ?? "Not reported") + "."),
            new WorkflowCheck("Snapshot review", selected is null ? CheckState.Unknown : CheckState.Information,
                selected is null ? "The selected transfer was not found in the retained snapshot. Refresh the transfer list before relying on it." : string.Join(" ", review.Notes)),
            new WorkflowCheck("Change boundary", CheckState.Information,
                "This is a retained snapshot review only. No transfer was resumed, completed, canceled, deleted, or reassigned.")
        };
        RegisterLook(WorkflowKind.BackgroundTransfers, OneTransfer, Checked, checks, "Read-only transfer snapshot review. No journal was written.");
        Report(Checked);
    }

    private async void OnObserveBitsJob(object sender, RoutedEventArgs e)
    {
        if (readCancellation is not null) return;
        if (BitsSelection.SelectedItem is not Guid id)
        { Report(Controls.LocalizedText.Format("Str_Ui_RunFirst", Controls.LocalizedText.Workflow(WorkflowKind.BackgroundTransfers)) + " " + Controls.LocalizedText.Get("Str_Bits_Observe")); return; }
        bool allUsers = BitsScopeChoice.SelectedIndex == 1;
        BitsRetryConsent.IsChecked = false;
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(95));
        readCancellation = stop;
        SetCaptureBusy(true);
        BitsSettings.IsEnabled = false;
        BeginWorkflowOutput(WorkflowKind.BackgroundTransfers);
        ModeLabel.SetResourceReference(System.Windows.Controls.TextBlock.TextProperty, "Str_Mode_InProgress");
        try
        {
            int collected = 0;
            var progress = new Progress<string>(AppendWorkflowOutput);
            var result = await Task.Run(() => BitsObservation.ObserveAsync(id, async token =>
            {
                ((IProgress<string>)progress).Report(Controls.LocalizedText.Get("Str_Bits_ObserveTip") + " (" + ++collected + "/2)");
                var inventory = await BitsDiagnostics.ReadAsync(allUsers, token);
                if (collected == 1) ((IProgress<string>)progress).Report(Controls.LocalizedText.Get("Str_Bits_ObserveTip"));
                return inventory;
            }, TimeSpan.FromSeconds(5), stop.Token));
            stop.Token.ThrowIfCancellationRequested();
            var comparison = result.Comparison;
            string observationOutput = string.Join("\n", new[]
            {
                "BITS / TWO-SNAPSHOT OBSERVATION", "Selected transfer: " + id,
                "First collected: " + result.FirstCollected.ToString("O"), "Second collected: " + result.SecondCollected.ToString("O"),
                "Bytes advanced: " + (comparison.BytesAdvanced?.ToString() ?? "Unknown"), comparison.Detail,
                "Before state: " + comparison.Before.Selected?.State, "After state: " + comparison.After.Selected?.State,
                "No job changed. Existing retry guards remain in place.", "",
                "FIRST EVIDENCE", result.BeforeEvidence.Output, result.BeforeEvidence.Error,
                "SECOND EVIDENCE", result.AfterEvidence.Output, result.AfterEvidence.Error
            });
            AppendWorkflowOutput(observationOutput);
            bool complete = !result.BeforeEvidence.Truncated && !result.AfterEvidence.Truncated &&
                string.IsNullOrWhiteSpace(result.BeforeEvidence.Error) && string.IsNullOrWhiteSpace(result.AfterEvidence.Error);
            var checks = new[]
            {
                new WorkflowCheck("Selected transfer", CheckState.Information, "The same transfer was observed twice: " + id + "."),
                new WorkflowCheck("Observation result", CheckState.Information, comparison.Detail),
                new WorkflowCheck("Observation coverage", complete ? CheckState.Clear : CheckState.Unknown,
                    complete ? "Both retained snapshots completed without reported truncation or collection errors." : "One or both retained snapshots were incomplete. Review Console evidence before drawing a conclusion."),
                new WorkflowCheck("Change boundary", CheckState.Information,
                    "No transfer was changed. Retry remains a separate guarded action that requires fresh eligibility and explicit consent.")
            };
            Phrase status = $"Looked at twice, nothing was changed. Read the result before you ask for another try";
            RegisterLook(WorkflowKind.BackgroundTransfers, OneTransfer, status, checks, "Read-only two-snapshot transfer observation. No retry journal was written.");
            Report(status);
            SetScanLight("incomplete", Controls.LocalizedText.Get("Str_Ui_UnverifiedResult") + " " + Controls.LocalizedText.Get("Str_Tkp_ReferenceOnly"));
        }
        catch (Exception error) when (error is OperationCanceledException or System.IO.IOException or System.IO.InvalidDataException or UnauthorizedAccessException or NotSupportedException or InvalidOperationException)
        {
            string detail = error is OperationCanceledException ? "Transfer observation stopped or timed out." : "Transfer observation unavailable: " + error.Message;
            AppendWorkflowOutput(detail);
            RegisterLook(WorkflowKind.BackgroundTransfers, OneTransfer, CutShort, [new WorkflowCheck("Transfer observation", CheckState.Unknown, detail),
                new WorkflowCheck("Change boundary", CheckState.Information,
                    "No transfer was changed. Retry remains a separate guarded action that requires fresh eligibility and explicit consent.")],
                "Review the retained console output before considering another transfer observation or retry.");
            SetScanLight("incomplete", Said(CutShort, detail));
        }
        finally
        {
            workflowOutputActive = false;
            readCancellation = null;
            BitsSettings.IsEnabled = true;
            SourcesList.IsEnabled = true;
            SearchBox.IsEnabled = true;
            SetCaptureBusy(false);
            ModeLabel.SetResourceReference(System.Windows.Controls.TextBlock.TextProperty, "Str_Mode_Ended");
            if (closeAfterOperation) Close();
        }
    }

    private async void OnRetryBitsJob(object sender, RoutedEventArgs e)
    {
        if (readCancellation is not null) return;
        if (!BitsRetryButton.IsEnabled || BitsRetryConsent.IsChecked != true || bitsInventory is not { } inventory || BitsSelection.SelectedItem is not Guid id)
        { Report(Controls.LocalizedText.Get("Str_Bits_RetryAvailability")); return; }
        BitsRetryConsent.IsChecked = false;
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        readCancellation = stop;
        repairRunning = true;
        SetCaptureBusy(true);
        BitsSettings.IsEnabled = false;
        BeginWorkflowOutput(WorkflowKind.BackgroundTransfers);
        ModeLabel.SetResourceReference(System.Windows.Controls.TextBlock.TextProperty, "Str_Mode_InProgress");
        string folder = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KillerBench", "BitsRetry");
        try
        {
            var progress = new Progress<string>(AppendWorkflowOutput);
            string pending = System.IO.Path.Combine(folder, id.ToString("N") + ".pending.json");
            if (System.IO.File.Exists(pending))
            {
                ModeLabel.SetResourceReference(System.Windows.Controls.TextBlock.TextProperty, "Str_Mode_CheckingRecovery");
                var recovery = await Task.Run(() => BitsRetryReconciliation.RunAsync(folder, id,
                    new WindowsBitsRetryHost(), progress: progress, token: stop.Token));
                var ended = Came(recovery.Outcome);
                RegisterGuardedActionReport(WorkflowKind.BackgroundTransfers, AnotherTry, ended,
                    string.Join("\n", new[] { "BITS RETRY RECOVERY / " + recovery.Outcome, id.ToString(), recovery.Detail,
                        "Record: " + (recovery.ArchivePath ?? recovery.PendingPath), "No retry was requested during recovery." }),
                    recovery.Detail, recovery.ArchivePath ?? recovery.PendingPath,
                    recovery.Outcome == BitsRetryReconciliationOutcome.TransferReported, LookAtTheTransfer);
                SetBitsInventory(null);
                SetScanLight(recovery.Outcome == BitsRetryReconciliationOutcome.TransferReported ? "ready" : "incomplete", Said(ended, recovery.Detail));
                return;
            }
            var result = await Task.Run(() => BitsRetry.RunAsync(inventory, id, new WindowsBitsRetryHost(), new BitsRetryJournal(folder), progress, token: stop.Token));
            var came = Came(result.Outcome);
            RegisterGuardedActionReport(WorkflowKind.BackgroundTransfers, AnotherTry, came,
                string.Join("\n", new[] { "BITS RETRY / " + result.Outcome, id.ToString(), result.Detail,
                    "Journal: " + folder, "Application completion is unverified. Existing attempts remain guarded." }),
                result.Detail, folder, result.Outcome == BitsRetryOutcome.TransferReported, LookAtTheTransfer);
            SetBitsInventory(null);
            SetScanLight(result.Outcome == BitsRetryOutcome.TransferReported ? "ready" : "incomplete", Said(came, result.Detail));
        }
        catch (Exception error) when (error is OperationCanceledException or System.IO.IOException or System.IO.InvalidDataException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException or TimeoutException or System.ComponentModel.Win32Exception or System.Security.SecurityException)
        {
            string detail = "Retry outcome unavailable: " + error.Message;
            RegisterGuardedActionReport(WorkflowKind.BackgroundTransfers, AnotherTry, Unsure,
                string.Join("\n", new[] { "BITS RETRY / OUTCOME UNVERIFIED", "Selected transfer: " + id, detail,
                    "Journal: " + folder, "A request may still be active. Review the saved attempt and owning application before another retry. Application completion remains unverified." }),
                detail, folder, false, LookAtTheTransfer);
            SetScanLight("incomplete", Controls.LocalizedText.Get("Str_Ui_UnverifiedResult"));
        }
        finally
        {
            workflowOutputActive = false;
            readCancellation = null;
            SetBitsInventory(null);
            repairRunning = false;
            BitsSettings.IsEnabled = true;
            SourcesList.IsEnabled = true;
            SearchBox.IsEnabled = true;
            SetCaptureBusy(false);
            ModeLabel.SetResourceReference(System.Windows.Controls.TextBlock.TextProperty, "Str_Mode_Ended");
            if (closeAfterOperation) Close();
        }
    }
}
