using KillerBench.Engine;
using KillerBench.Engine.Core.Texts;
using System.Windows;
using System.IO;

namespace KillerBench.Shell;

public partial class MainWindow
{
    // What the reports of this page are called, and what to do when nobody knows how an update ended.
    private static Phrase WindowsUpdates => $"Windows updates";
    private static Phrase UnfinishedUpdate => $"Unfinished update";
    private static Phrase UpdateDatabase => $"Repair of the update database";
    private static Phrase AppUpdate => $"App update";
    private static Phrase LookAtTheUpdate => $"Check the interrupted update and the saved record before you try again.";

    private UpdateSearchResult? availableUpdateResult;
    private ThirdPartyUpdateResult? thirdPartyUpdateResult;
    private UpdateSearchResult? classificationSource;
    private bool updatingUpdateFilters;
    private sealed record UpdateClassificationChoice(Guid? Id, string Label)
    {
        public string Name => Id is null ? Controls.LocalizedText.Get("Str_Advanced_All") : Label;
    }

    private static string UpdateStoreFolder() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KillerBench", "UpdateDataStoreReset");

    private static string ThirdPartyUpdateFolder() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KillerBench", "ThirdPartyUpdates");

    private void SetThirdPartyUpdateResult(ThirdPartyUpdateResult? result)
    {
        thirdPartyUpdateResult = result;
        ThirdPartyUpdateList.UnselectAll();
        ThirdPartyUpdateList.ItemsSource = result?.Candidates;
        ThirdPartyUpdateVersion.ItemsSource = null;
        ThirdPartyUpdateAgreements.IsChecked = false;
        ThirdPartyUpdateCount.Text = result is null ? Controls.LocalizedText.Get("Str_Update_ThirdPartyPrompt") :
            result.ProviderAvailable && result.Complete
                ? Controls.LocalizedText.Format("Str_Ui_UpdateCandidates", result.Candidates.Count, result.Scanned)
                : Controls.LocalizedText.Get("Str_Ui_DiscoveryIncomplete");
        RefreshThirdPartyUpdateActions();
    }

    private void OnThirdPartyUpdateSelectionChanged(object sender, RoutedEventArgs e)
    {
        if (ReferenceEquals(sender, ThirdPartyUpdateList))
        {
            ThirdPartyUpdateVersion.ItemsSource = (ThirdPartyUpdateList.SelectedItem as ThirdPartyUpdateCandidate)?.AvailableVersions;
            ThirdPartyUpdateVersion.SelectedIndex = ThirdPartyUpdateVersion.Items.Count > 0 ? 0 : -1;
            ThirdPartyUpdateAgreements.IsChecked = false;
        }
        RefreshThirdPartyUpdateActions();
    }

    private bool TrySelectedThirdPartyUpdate(out ThirdPartyUpdateSelection? selection)
    {
        selection = null;
        if (ThirdPartyUpdateList.SelectedItem is not ThirdPartyUpdateCandidate candidate ||
            ThirdPartyUpdateVersion.SelectedItem is not string version) return false;
        selection = new(candidate.Id, candidate.Source, version);
        return true;
    }

    private void RefreshThirdPartyUpdateActions()
    {
        if (ThirdPartyUpdatePreview is null || ThirdPartyUpdateInstall is null || ThirdPartyUpdateStatus is null) return;
        ThirdPartyUpdatePreview.IsEnabled = false;
        ThirdPartyUpdateInstall.IsEnabled = false;
        ThirdPartyUpdateStatus.Text = Controls.LocalizedText.Get("Str_Update_ThirdPartyBoundary");
        if (thirdPartyUpdateResult is null || !TrySelectedThirdPartyUpdate(out var selection) || selection is null) return;
        try
        {
            var plan = ThirdPartyUpdatePlanning.Create(thirdPartyUpdateResult, selection);
            ThirdPartyUpdatePreview.IsEnabled = true;
            ThirdPartyUpdateInstall.IsEnabled = plan.Eligible && ThirdPartyUpdateAgreements.IsChecked == true;
            ThirdPartyUpdateStatus.Text = plan.Eligible
                ? Controls.LocalizedText.Get("Str_Ui_RecheckBeforeAction") + " " + Controls.LocalizedText.Get("Str_Update_AcceptAgreements")
                : string.Join(" ", plan.Blockers.Take(2).Select(Controls.LocalizedText.Of));
        }
        catch (ArgumentException error) { ThirdPartyUpdateStatus.Text = Mistake(error); }
    }

    private void RefreshUpdateStoreRecovery()
    {
        if (UpdateStoreRecoveryPanel is null || UpdateStoreRecoveryStatus is null || UpdateStoreRecoveryConsent is null ||
            UpdateStoreResetButton is null || UpdateStoreReconcileButton is null) return;
        bool pending = File.Exists(Path.Combine(UpdateStoreFolder(), "update-store-reset.pending.json"));
        bool eligible = availableUpdateResult is not null && UpdateDataStoreReset.IsEligible(availableUpdateResult, out _);
        UpdateStoreRecoveryPanel.Visibility = eligible || pending ? Visibility.Visible : Visibility.Collapsed;
        UpdateStoreRecoveryConsent.IsEnabled = eligible && !pending;
        UpdateStoreResetButton.IsEnabled = eligible && !pending;
        UpdateStoreReconcileButton.IsEnabled = pending;
        UpdateStoreResetButton.Content = Controls.LocalizedText.Get(UpdateStoreRecoveryConsent.IsChecked == true ? "Str_Ui_RunRecovery" : "Str_Update_PreviewRecovery");
        UpdateStoreRecoveryStatus.Text = pending
            ? Controls.LocalizedText.Get("Str_Ui_PendingRecovery")
            : eligible
                ? Controls.LocalizedText.Format("Str_Ui_EvidenceFound", availableUpdateResult?.FailureHResult is { } failure ? WindowsUpdateErrorCatalog.Find(failure)?.Symbol : null)
                : Controls.LocalizedText.Format("Str_Ui_RunFirst", Controls.LocalizedText.Workflow(WorkflowKind.AvailableUpdates));
    }

    private void OnUpdateStoreRecoveryConsentChanged(object sender, RoutedEventArgs e) => RefreshUpdateStoreRecovery();

    private void OnUpdateFilterChanged(object sender, RoutedEventArgs e) => ApplyUpdateFilter();

    private void OnUpdateSelectionChanged(object sender, RoutedEventArgs e) => RefreshUpdateActions();

    private void RefreshUpdateActions()
    {
        if (UpdatePreviewButton is null || UpdateInstallButton is null || UpdateSelectionStatus is null || UpdateAllowRestart is null || UpdateAllowFeatureUpgrade is null || UpdateInstallConsent is null) return;
        UpdatePreviewButton.IsEnabled = availableUpdateResult is not null && AvailableUpdateList.SelectedItems.Count > 0;
        UpdateInstallButton.IsEnabled = false;
        UpdateSelectionStatus.Text = Controls.LocalizedText.Get("Str_Update_SelectionStatus");
        if (availableUpdateResult is not { } found || !UpdatePreviewButton.IsEnabled) return;
        try
        {
            var selections = AvailableUpdateList.SelectedItems.Cast<AvailableUpdate>().Select(update => new UpdateSelection(Guid.Parse(update.Id), update.Revision));
            var plan = UpdatePlanning.Create(found, selections,
                new(UpdateAllowRestart.IsChecked == true, UpdateAllowFeatureUpgrade.IsChecked == true));
            UpdateInstallButton.IsEnabled = plan.Eligible && UpdateInstallConsent.IsChecked == true;
            UpdateSelectionStatus.Text = plan.Eligible ? UpdateInstallConsent.IsChecked == true
                ? Controls.LocalizedText.Format("Str_Ui_SelectedReady", plan.Updates.Count)
                : Controls.LocalizedText.Format("Str_Ui_SelectedReady", plan.Updates.Count) + " " +
                    Controls.LocalizedText.Format("Str_Ui_ConfirmFirst", Controls.LocalizedText.Get("Str_Update_InstallConsent")) :
                string.Join(" ", plan.Updates.SelectMany(update => update.Blockers).Distinct().Take(2).Select(Controls.LocalizedText.Of));
        }
        catch (Exception error) when (error is ArgumentException or FormatException)
        { UpdateSelectionStatus.Text = Mistake(error); }
    }

    private void ApplyUpdateFilter()
    {
        if (updatingUpdateFilters || AvailableUpdateList is null || UpdateTitleFilter is null || UpdateDownloadedOnly is null || UpdateFilterCount is null || UpdateClassificationFilter is null || UpdateProductFilter is null) return;
        if (!ReferenceEquals(classificationSource, availableUpdateResult) || UpdateClassificationFilter.ItemsSource is null || UpdateProductFilter.ItemsSource is null)
        {
            updatingUpdateFilters = true;
            try
            {
                classificationSource = availableUpdateResult;
                UpdateClassificationFilter.ItemsSource = new[] { new UpdateClassificationChoice(null, "") }
                    .Concat((availableUpdateResult?.GetClassifications() ?? []).Select(category => new UpdateClassificationChoice(Guid.Parse(category.Id), category.Name))).ToArray();
                UpdateClassificationFilter.SelectedIndex = 0;
                UpdateProductFilter.ItemsSource = new[] { new UpdateClassificationChoice(null, "") }
                    .Concat((availableUpdateResult?.GetProducts() ?? []).Select(product => new UpdateClassificationChoice(Guid.Parse(product.Id), product.Name))).ToArray();
                UpdateProductFilter.SelectedIndex = 0;
            }
            finally { updatingUpdateFilters = false; }
        }
        AvailableUpdateList.UnselectAll();
        try
        {
            var visible = availableUpdateResult?.Filter(UpdateTitleFilter.Text, UpdateDownloadedOnly.IsChecked == true,
                (UpdateClassificationFilter.SelectedItem as UpdateClassificationChoice)?.Id,
                (UpdateProductFilter.SelectedItem as UpdateClassificationChoice)?.Id) ?? [];
            AvailableUpdateList.ItemsSource = visible;
            UpdateFilterCount.Text = availableUpdateResult is null ? Controls.LocalizedText.Format("Str_Ui_RunFirst", Controls.LocalizedText.Workflow(WorkflowKind.AvailableUpdates)) :
                Controls.LocalizedText.Format("Str_Ui_ShowingCount", visible.Count, availableUpdateResult.Updates.Count) + " " +
                (availableUpdateResult.Partial ? Controls.LocalizedText.Get("Str_Ui_DiscoveryIncomplete") :
                    visible.Count == 0 ? Controls.LocalizedText.Get("Str_Ui_NoUpdatesMatch") :
                    Controls.LocalizedText.Get("Str_Update_SelectionStatus"));
        }
        catch (ArgumentException error)
        {
            AvailableUpdateList.ItemsSource = null;
            UpdateFilterCount.Text = Mistake(error);
        }
        RefreshUpdateActions();
        RefreshUpdateStoreRecovery();
    }

    private async void OnUpdateStoreReset(object sender, RoutedEventArgs e)
    {
        if (readCancellation is not null) return;
        if (availableUpdateResult is null)
        { Report(Controls.LocalizedText.Format("Str_Ui_RunFirst", Controls.LocalizedText.Workflow(WorkflowKind.AvailableUpdates))); return; }
        if (!UpdateDataStoreReset.IsEligible(availableUpdateResult, out string reason))
        { Report(reason); return; }
        bool execute = UpdateStoreRecoveryConsent.IsChecked == true;
        using var stop = new CancellationTokenSource();
        readCancellation = stop;
        repairRunning = execute;
        SetCaptureBusy(true);
        RepairPanel.IsEnabled = false;
        BeginWorkflowOutput(WorkflowKind.AvailableUpdates);
        ModeLabel.Text = Controls.LocalizedText.Get("Str_Update_DatabaseRecovery") + " / " +
            Controls.LocalizedText.Get(execute ? "Str_Mode_InProgress" : "Str_Dlg_Preview");
        try
        {
            var progress = new Progress<string>(AppendWorkflowOutput);
            var result = await Task.Run(() => UpdateDataStoreReset.RunAsync(availableUpdateResult, execute,
                UpdateStoreFolder(), new WindowsUpdateDataStoreResetHost(), progress, stop.Token));
            string output = "WINDOWS UPDATE DATABASE RECOVERY / " + result.Outcome + "\n" + result.Detail +
                "\nRetained store: " + (result.RetainedStorePath ?? "No store retained in preview or blocked result.") +
                "\nJournal: " + (result.JournalPath ?? "No execution journal created.") +
                "\nNo update was installed and Windows was not restarted.";
            var came = Came(result.Outcome);
            if (execute)
                RegisterGuardedActionReport(WorkflowKind.AvailableUpdates, UpdateDatabase, came,
                    output, result.Detail, result.JournalPath ?? "No execution journal created.", result.Outcome == UpdateDataStoreResetOutcome.Verified,
                    $"Search for updates again before you install any.");
            else
            {
                AppendWorkflowOutput(output);
                CheckState state = result.Outcome == UpdateDataStoreResetOutcome.Preview ? CheckState.Information :
                    result.Outcome == UpdateDataStoreResetOutcome.Blocked ? CheckState.Attention : CheckState.Unknown;
                RegisterLook(WorkflowKind.AvailableUpdates, UpdateDatabase, came,
                    [new WorkflowCheck("Database recovery preview", state, result.Detail),
                     new WorkflowCheck("Change boundary", CheckState.Information,
                        "Preview did not stop services, retain the update store, install updates or restart Windows.")],
                    "Read-only Windows Update database recovery preview. No execution journal was written.");
            }
            Report(Said(came, result.Detail));
            SetScanLight(result.Outcome is UpdateDataStoreResetOutcome.Verified or UpdateDataStoreResetOutcome.Preview
                ? "ready" : result.Outcome == UpdateDataStoreResetOutcome.Blocked ? "attention" : "incomplete", Said(came, result.Detail));
            if (execute) availableUpdateResult = result.After ?? result.Before;
        }
        catch (OperationCanceledException)
        {
            AppendWorkflowOutput("Recovery stopped. Check the pending operation before another attempt.");
            SetScanLight("incomplete", Controls.LocalizedText.Get("Str_Ui_UnverifiedResult"));
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or
            InvalidOperationException or NotSupportedException or System.ComponentModel.Win32Exception or System.Security.SecurityException)
        {
            AppendWorkflowOutput("Recovery unavailable: " + error.Message);
            SetScanLight("incomplete", Controls.LocalizedText.Get("Str_Ui_UnverifiedResult"));
        }
        finally
        {
            readCancellation = null;
            repairRunning = false;
            workflowOutputActive = false;
            SetCaptureBusy(false);
            RepairPanel.IsEnabled = true;
            UpdateStoreRecoveryConsent.IsChecked = false;
            ApplyUpdateFilter();
            ModeLabel.SetResourceReference(System.Windows.Controls.TextBlock.TextProperty, "Str_Mode_Ended");
            if (closeAfterOperation) Close();
        }
    }

    private async void OnRecoverUpdateStore(object sender, RoutedEventArgs e)
    {
        if (readCancellation is not null) return;
        using var stop = new CancellationTokenSource();
        readCancellation = stop;
        SetCaptureBusy(true);
        RepairPanel.IsEnabled = false;
        BeginWorkflowOutput(WorkflowKind.AvailableUpdates);
        ModeLabel.SetResourceReference(System.Windows.Controls.TextBlock.TextProperty, "Str_Mode_CheckingRecovery");
        try
        {
            var progress = new Progress<string>(AppendWorkflowOutput);
            var result = await Task.Run(() => UpdateDataStoreResetReconciliation.RunAsync(UpdateStoreFolder(),
                new WindowsUpdateDataStoreResetHost(), progress, stop.Token));
            string output = "WINDOWS UPDATE DATABASE RECONCILIATION / " + result.Outcome + "\n" + result.Detail +
                "\nNo service or directory change was repeated.";
            AppendWorkflowOutput(output);
            CheckState state = result.Outcome is UpdateDataStoreReconciliationOutcome.Verified or
                UpdateDataStoreReconciliationOutcome.NotChanged or UpdateDataStoreReconciliationOutcome.NoPendingRecord
                ? CheckState.Clear : CheckState.Unknown;
            var came = Came(result.Outcome);
            RegisterLook(WorkflowKind.AvailableUpdates, $"Unfinished repair of the update database", came,
                [new WorkflowCheck("Database recovery reconciliation", state, result.Detail),
                 new WorkflowCheck("Change boundary", CheckState.Information,
                    "This reconciliation did not stop services, retain a directory, install updates or restart Windows.")],
                "Read-only Windows Update database recovery reconciliation. No service or directory change was repeated.");
            Report(Said(came, result.Detail));
            SetScanLight(result.Outcome is UpdateDataStoreReconciliationOutcome.Verified or
                UpdateDataStoreReconciliationOutcome.NotChanged or UpdateDataStoreReconciliationOutcome.NoPendingRecord
                ? "ready" : "incomplete", Said(came, result.Detail));
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or
            InvalidOperationException or NotSupportedException or OperationCanceledException or
            System.ComponentModel.Win32Exception or System.Security.SecurityException)
        {
            AppendWorkflowOutput("Recovery check unavailable: " + error.Message);
            SetScanLight("incomplete", Controls.LocalizedText.Get("Str_Ui_UnverifiedResult"));
        }
        finally
        {
            readCancellation = null;
            workflowOutputActive = false;
            SetCaptureBusy(false);
            RepairPanel.IsEnabled = true;
            RefreshUpdateStoreRecovery();
            ModeLabel.SetResourceReference(System.Windows.Controls.TextBlock.TextProperty, "Str_Mode_Ended");
            if (closeAfterOperation) Close();
        }
    }

    private async void OnRecoverUpdates(object sender, RoutedEventArgs e)
    {
        if (readCancellation is not null) return;
        using var stop = new CancellationTokenSource();
        readCancellation = stop;
        SetCaptureBusy(true);
        RepairPanel.IsEnabled = false;
        BeginWorkflowOutput(WorkflowKind.AvailableUpdates);
        ModeLabel.SetResourceReference(System.Windows.Controls.TextBlock.TextProperty, "Str_Mode_CheckingRecovery");
        AppendWorkflowOutput("Checking the recorded update and restart state. No installation or retry will run.");
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KillerBench", "Updates");
        string outcome = "Recovery outcome unavailable. Review retained records before another installation attempt.";
        bool reported = false;
        try
        {
            var recovery = await Task.Run(() => UpdateReconciliation.ResolveAsync(folder, new WindowsUpdateExecutionHost(), token: stop.Token));
            outcome = recovery.Detail;
            AppendWorkflowOutput(recovery.Detail);
            AppendWorkflowOutput("Recovery records: " + folder);
            var came = recovery.Resolved ? Confirmed : Unsure;
            RegisterLook(WorkflowKind.AvailableUpdates, UnfinishedUpdate, came,
                [new WorkflowCheck("Interrupted update recovery", recovery.Resolved ? CheckState.Clear : CheckState.Unknown, recovery.Detail),
                 new WorkflowCheck("Change boundary", CheckState.Information,
                    "This recovery check did not install, retry, remove, or change a Windows Update.")],
                "Read-only Windows Update recovery check. No installation or retry was requested.");
            reported = true;
            Report(Said(came, recovery.Detail));
            SetScanLight(recovery.Resolved ? "ready" : "incomplete", Said(came, recovery.Detail));
        }
        catch (OperationCanceledException)
        {
            outcome = "Update recovery check stopped. Verification is incomplete; review the pending record before another attempt.";
            AppendWorkflowOutput(outcome);
            SetScanLight("incomplete", Controls.LocalizedText.Format("Str_Ui_Stopped", Controls.LocalizedText.Get("Str_Update_CheckRecovery")));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException or System.ComponentModel.Win32Exception)
        {
            outcome = "Recovery check unavailable: " + error.Message;
            AppendWorkflowOutput(outcome);
            SetScanLight("incomplete", Controls.LocalizedText.Get("Str_Ui_UnverifiedResult"));
        }
        finally
        {
            readCancellation = null;
            workflowOutputActive = false;
            if (!reported)
                RegisterLook(WorkflowKind.AvailableUpdates, UnfinishedUpdate, CutShort,
                    [new WorkflowCheck("Interrupted update recovery", CheckState.Unknown, outcome),
                     new WorkflowCheck("Change boundary", CheckState.Information,
                        "This recovery check did not install, retry, remove, or change a Windows Update.")],
                    "Review retained update records in " + folder + " before another installation attempt.");
            SourcesList.IsEnabled = true;
            SearchBox.IsEnabled = true;
            SetCaptureBusy(false);
            RepairPanel.IsEnabled = true;
            ModeLabel.SetResourceReference(System.Windows.Controls.TextBlock.TextProperty, "Str_Mode_Ended");
            if (closeAfterOperation) Close();
        }
    }

    private async void OnInstallUpdates(object sender, RoutedEventArgs e)
    {
        if (readCancellation is not null) return;
        if (availableUpdateResult is null) { Report(Controls.LocalizedText.Format("Str_Ui_RunFirst", Controls.LocalizedText.Workflow(WorkflowKind.AvailableUpdates))); return; }
        if (UpdateInstallConsent.IsChecked != true)
        { Report(Controls.LocalizedText.Format("Str_Ui_ConfirmFirst", Controls.LocalizedText.Get("Str_Update_InstallConsent"))); return; }
        var selections = AvailableUpdateList.SelectedItems.Cast<AvailableUpdate>().Select(u => new UpdateSelection(Guid.Parse(u.Id), u.Revision)).ToArray();
        var options = new UpdateInstallOptions(UpdateAllowRestart.IsChecked == true, UpdateAllowFeatureUpgrade.IsChecked == true);
        var search = availableUpdateResult.Options;
        try
        {
            var plan = UpdatePlanning.Create(availableUpdateResult, selections, options);
            if (!plan.Eligible) { OnPreviewUpdates(sender, e); return; }
        }
        catch (ArgumentException error) { Report(error.Message); return; }
        using var stop = new CancellationTokenSource();
        readCancellation = stop;
        repairRunning = true;
        SetCaptureBusy(true);
        RepairPanel.IsEnabled = false;
        BeginWorkflowOutput(WorkflowKind.AvailableUpdates);
        ModeLabel.SetResourceReference(System.Windows.Controls.TextBlock.TextProperty, "Str_Mode_InProgress");
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KillerBench", "Updates");
        try
        {
            var progress = new Progress<string>(AppendWorkflowOutput);
            var result = await Task.Run(() => UpdateExecution.RunAsync(search, selections, options, folder, new WindowsUpdateExecutionHost(), progress, stop.Token));
            string summary = result.Format();
            AppendWorkflowOutput(summary);
            bool restartRequired = result.GetExitCode() == 4;
            bool verified = result.GetExitCode() == 0;
            var came = CameOut(result.Status, verified, restartRequired);
            Phrase next = restartRequired ? (Phrase)$"Restart Windows when it suits you. Then check the interrupted update here before you install anything else."
                : verified ? (Phrase)$"See whether the computer works as it should with these updates before you install more."
                : (Phrase)$"Look at Windows Update and at the saved record before you try to install again.";
            var action = new WorkflowAction(WindowsUpdates, came,
                result.Status + ". " + result.Outcomes.Count(outcome => outcome.Installed) + " of " + result.SelectedCount + " selected update(s) verified installed.",
                next, verified, restartRequired);
            WorkflowCheck[] checks = [.. result.Outcomes.Select(outcome => new WorkflowCheck(
                "Update " + outcome.Selection.Id + " revision " + outcome.Selection.Revision,
                outcome.Installed ? CheckState.Information : CheckState.Unknown, outcome.Detail)),
                new WorkflowCheck("Installation boundary", CheckState.Information,
                    "Only the explicitly selected updates were requested. No automatic restart was requested.")];
            RegisterLook(WorkflowKind.AvailableUpdates, WindowsUpdates, came, checks, result.JournalPath, action);
            Report(SaidWithRecord(() => Controls.LocalizedText.Of(came), result.JournalPath));
            SetScanLight(result.GetExitCode() == 0 ? "ready" : "incomplete", came);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or
            InvalidOperationException or NotSupportedException or OperationCanceledException or ArgumentException or
            System.ComponentModel.Win32Exception or System.Security.SecurityException)
        {
            string detail = "Update operation not completed: " + error.Message;
            AppendWorkflowOutput(detail);
            RegisterLook(WorkflowKind.AvailableUpdates, WindowsUpdates, Unsure,
                [new WorkflowCheck("Interrupted update installation", CheckState.Unknown, detail),
                 new WorkflowCheck("Change boundary", CheckState.Information,
                    "The exact installation outcome could not be established. No automatic retry was requested.")], folder,
                new WorkflowAction(WindowsUpdates, Unsure, detail, LookAtTheUpdate, false));
            SetScanLight("incomplete", Controls.LocalizedText.Get("Str_Ui_UnverifiedResult"));
        }
        finally
        {
            availableUpdateResult = null;
            ApplyUpdateFilter();
            readCancellation = null;
            workflowOutputActive = false;
            repairRunning = false;
            SourcesList.IsEnabled = true;
            SearchBox.IsEnabled = true;
            SetCaptureBusy(false);
            RepairPanel.IsEnabled = true;
            UpdateInstallConsent.IsChecked = false;
            ModeLabel.SetResourceReference(System.Windows.Controls.TextBlock.TextProperty, "Str_Mode_Ended");
            if (closeAfterOperation) Close();
        }
    }

    private void OnPreviewUpdates(object sender, RoutedEventArgs e)
    {
        if (readCancellation is not null) return;
        if (availableUpdateResult is null) { Report(Controls.LocalizedText.Format("Str_Ui_RunFirst", Controls.LocalizedText.Workflow(WorkflowKind.AvailableUpdates))); return; }
        try
        {
            var selected = AvailableUpdateList.SelectedItems.Cast<AvailableUpdate>().Select(u => new UpdateSelection(Guid.Parse(u.Id), u.Revision)).ToArray();
            var plan = UpdatePlanning.Create(availableUpdateResult, selected,
                new(UpdateAllowRestart.IsChecked == true, UpdateAllowFeatureUpgrade.IsChecked == true));
            BeginWorkflowOutput(WorkflowKind.AvailableUpdates);
            AppendWorkflowOutput(plan.Format());
            var checks = plan.Updates.Select(item => new WorkflowCheck("Update: " + item.Update.Title,
                item.Eligible ? CheckState.Information : CheckState.Attention,
                item.Eligible ? "Planning checks passed for this exact update identity and revision. Execution will search again before any installation." : string.Join(" ", item.Blockers)))
                .Append(new WorkflowCheck("Installation boundary", CheckState.Information,
                    "This is a preview only. No update was downloaded or installed, no license was accepted, and no restart was scheduled."))
                .ToArray();
            Phrase status = plan.Eligible ? (Phrase)$"These updates can be installed. Nothing was installed yet" : (Phrase)$"At least one of these updates can't be installed like this";
            RegisterLook(WorkflowKind.AvailableUpdates, WindowsUpdates, status, checks, "Read-only Windows Update plan. No execution journal was written.");
            Report(status);
        }
        catch (ArgumentException error) { Report(error.Message); }
    }

    private void OnPreviewThirdPartyUpdate(object sender, RoutedEventArgs e)
    {
        if (readCancellation is not null) return;
        if (thirdPartyUpdateResult is null || !TrySelectedThirdPartyUpdate(out var selection) || selection is null)
        { Report(Controls.LocalizedText.Get("Str_Update_ThirdPartyPrompt") + " " + Controls.LocalizedText.Format("Str_Ui_SelectOne", Controls.LocalizedText.Get("Str_Update_TargetVersion"))); return; }
        try
        {
            var plan = ThirdPartyUpdatePlanning.Create(thirdPartyUpdateResult, selection);
            BeginWorkflowOutput(WorkflowKind.AvailableUpdates);
            AppendWorkflowOutput(plan.Format());
            var checks = new[]
            {
                new WorkflowCheck("Selected application", plan.Eligible ? CheckState.Information : CheckState.Attention,
                    "Package: " + plan.Selection.Id + ". Source: " + plan.Selection.Source + ". Target version: " + plan.Selection.TargetVersion + "."),
                new WorkflowCheck("Planning result", plan.Eligible ? CheckState.Information : CheckState.Attention,
                    plan.Eligible ? "Fresh discovery found the exact package and target version." : string.Join(" ", plan.Blockers)),
                new WorkflowCheck("Installation boundary", CheckState.Information,
                    "This is a preview only. No application update was downloaded or installed, and no restart was scheduled.")
            };
            Phrase status = plan.Eligible ? (Phrase)$"This app can be updated. Nothing was installed yet" : (Phrase)$"This app can't be updated like this";
            RegisterLook(WorkflowKind.AvailableUpdates, AppUpdate, status, checks, "Read-only third-party application update plan. No execution journal was written.");
            Report(status);
        }
        catch (ArgumentException error) { Report(error.Message); }
    }

    private async void OnInstallThirdPartyUpdate(object sender, RoutedEventArgs e)
    {
        if (readCancellation is not null) return;
        if (thirdPartyUpdateResult is null || !TrySelectedThirdPartyUpdate(out var selection) || selection is null)
        { Report(Controls.LocalizedText.Get("Str_Update_ThirdPartyPrompt") + " " + Controls.LocalizedText.Format("Str_Ui_SelectOne", Controls.LocalizedText.Get("Str_Update_TargetVersion"))); return; }
        if (ThirdPartyUpdateAgreements.IsChecked != true)
        { Report(Controls.LocalizedText.Format("Str_Ui_ConfirmFirst", Controls.LocalizedText.Get("Str_Update_AcceptAgreements"))); return; }
        try
        {
            if (!ThirdPartyUpdatePlanning.Create(thirdPartyUpdateResult, selection).Eligible)
            { OnPreviewThirdPartyUpdate(sender, e); return; }
        }
        catch (ArgumentException error) { Report(error.Message); return; }
        using var stop = new CancellationTokenSource();
        readCancellation = stop;
        repairRunning = true;
        SetCaptureBusy(true);
        RepairPanel.IsEnabled = false;
        BeginWorkflowOutput(WorkflowKind.AvailableUpdates);
        ModeLabel.SetResourceReference(System.Windows.Controls.TextBlock.TextProperty, "Str_Mode_InProgress");
        try
        {
            var progress = new Progress<string>(AppendWorkflowOutput);
            var result = await Task.Run(() => ThirdPartyUpdateExecution.RunAsync(selection, true, ThirdPartyUpdateFolder(),
                new WindowsThirdPartyUpdateExecutionHost(), progress, stop.Token));
            AppendWorkflowOutput(result.Format());
            bool verified = result.GetExitCode() == 0;
            string detail = result.Outcome?.Detail ?? result.Status;
            var came = CameOut(result.Status, verified);
            Phrase next = verified ? (Phrase)$"Try the app. Restart Windows only if the maker of the app asks for it." : (Phrase)$"Look at the app and at the saved record before you try to update it again.";
            RegisterLook(WorkflowKind.AvailableUpdates, AppUpdate, came,
                [new WorkflowCheck("Selected application", verified ? CheckState.Information : CheckState.Unknown,
                    "Package: " + selection.Id + ". Source: " + selection.Source + ". Target version: " + selection.TargetVersion + "."),
                 new WorkflowCheck("Update result", verified ? CheckState.Information : CheckState.Unknown, detail),
                 new WorkflowCheck("Restart boundary", CheckState.Information,
                    "KillerBench did not request an automatic reboot.")], result.JournalPath, new WorkflowAction(AppUpdate, came, detail, next, verified));
            Report(SaidWithRecord(() => Controls.LocalizedText.Of(came), result.JournalPath));
            SetScanLight(result.GetExitCode() == 0 ? "ready" : "incomplete", came);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or
            InvalidOperationException or NotSupportedException or OperationCanceledException or ArgumentException or
            System.ComponentModel.Win32Exception or System.Security.SecurityException)
        {
            string detail = "Application update not completed: " + error.Message;
            AppendWorkflowOutput(detail);
            RegisterLook(WorkflowKind.AvailableUpdates, AppUpdate, Unsure,
                [new WorkflowCheck("Interrupted application update", CheckState.Unknown, detail),
                 new WorkflowCheck("Change boundary", CheckState.Information,
                    "The exact update outcome could not be established. No automatic retry was requested.")], ThirdPartyUpdateFolder(),
                new WorkflowAction(AppUpdate, Unsure, detail, LookAtTheUpdate, false));
            SetScanLight("incomplete", Controls.LocalizedText.Get("Str_Ui_UnverifiedResult") + " " + Controls.LocalizedText.Get("Str_Update_CheckInterruptedAppTip"));
        }
        finally
        {
            SetThirdPartyUpdateResult(null);
            readCancellation = null;
            workflowOutputActive = false;
            repairRunning = false;
            SourcesList.IsEnabled = true;
            SearchBox.IsEnabled = true;
            SetCaptureBusy(false);
            RepairPanel.IsEnabled = true;
            ModeLabel.SetResourceReference(System.Windows.Controls.TextBlock.TextProperty, "Str_Mode_Ended");
            if (closeAfterOperation) Close();
        }
    }

    private async void OnRecoverThirdPartyUpdate(object sender, RoutedEventArgs e)
    {
        if (readCancellation is not null) return;
        using var stop = new CancellationTokenSource();
        readCancellation = stop;
        SetCaptureBusy(true);
        RepairPanel.IsEnabled = false;
        BeginWorkflowOutput(WorkflowKind.AvailableUpdates);
        ModeLabel.SetResourceReference(System.Windows.Controls.TextBlock.TextProperty, "Str_Mode_CheckingRecovery");
        AppendWorkflowOutput("Checking the exact installed version. No application update or retry will run.");
        try
        {
            var result = await Task.Run(() => ThirdPartyUpdateExecution.ReconcileAsync(ThirdPartyUpdateFolder(),
                new WindowsThirdPartyUpdateExecutionHost(), stop.Token));
            string output = "THIRD-PARTY APPLICATION UPDATE RECOVERY / " + result.Outcome + "\n" + result.Detail +
                "\nPending record: " + result.PendingPath + "\nNo update or retry was requested.";
            AppendWorkflowOutput(output);
            var state = result.Outcome is ThirdPartyUpdateRecoveryOutcome.Verified or ThirdPartyUpdateRecoveryOutcome.NoPendingRecord
                ? CheckState.Clear : CheckState.Unknown;
            var came = Came(result.Outcome);
            RegisterLook(WorkflowKind.AvailableUpdates, $"Unfinished app update", came,
                [new WorkflowCheck("Recovery result", state, result.Detail),
                 new WorkflowCheck("Change boundary", CheckState.Information,
                    "This recovery check did not install, retry, remove, or change an application update.")],
                "Read-only third-party update recovery check. No retry journal was written.");
            Report(Said(came, result.Detail));
            SetScanLight(result.Outcome is ThirdPartyUpdateRecoveryOutcome.Verified or ThirdPartyUpdateRecoveryOutcome.NoPendingRecord
                ? "ready" : "incomplete", Said(came, result.Detail));
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or
            InvalidOperationException or NotSupportedException or OperationCanceledException or
            System.ComponentModel.Win32Exception or System.Security.SecurityException)
        {
            AppendWorkflowOutput("Application update recovery unavailable: " + error.Message);
            SetScanLight("incomplete", Controls.LocalizedText.Get("Str_Ui_UnverifiedResult"));
        }
        finally
        {
            readCancellation = null;
            workflowOutputActive = false;
            SourcesList.IsEnabled = true;
            SearchBox.IsEnabled = true;
            SetCaptureBusy(false);
            RepairPanel.IsEnabled = true;
            ModeLabel.SetResourceReference(System.Windows.Controls.TextBlock.TextProperty, "Str_Mode_Ended");
            if (closeAfterOperation) Close();
        }
    }
}
