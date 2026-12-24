using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace KillerBench.Shell;

public partial class MainWindow
{
    // The button starts what its tab shows. Everything else that starts a check names it and goes to StartMainWorkflowAsync.
    private async void OnMainGo(object sender, RoutedEventArgs e)
    {
        if (CheckTabs.SelectedItem is CheckTab { Problem: { } problem } tab) await RunProblemAsync(tab, problem);
        else if (CheckTabs.SelectedItem is CheckTab { Repair: { } repair } page) await RunRepairPageAsync(page, repair);
        else await StartMainWorkflowAsync(sender, e);
    }

    private async System.Threading.Tasks.Task StartMainWorkflowAsync(object sender, RoutedEventArgs e)
    {
        if (readCancellation is not null) return;
        if (MainWorkflow.SelectedItem is not WorkflowDefinition selected) return;
        var kind = selected.Kind;
        // A check started from Home, a report or search runs in its own tab, like one started there.
        OpenCheckTab(selected);
        OnWorkflows(sender, e);
        RepairChoice.SelectedItem = RepairChoice.Items.OfType<System.Windows.Controls.ComboBoxItem>()
            .Single(item => item.Tag is WorkflowKind workflow && workflow == kind);
        if (kind == WorkflowKind.Defender && DefenderScanChoice.SelectedIndex > 0)
        {
            SetDetailsOpen(false);
            await RunDefenderScanAsync(DefenderScanConsent.IsChecked == true);
            return;
        }
        bool focusedOperation = kind == WorkflowKind.Storage &&
            (StorageRepairReview.IsChecked == true || StorageOptimizationReview.IsChecked == true) ||
            kind == WorkflowKind.SystemRestore && SystemRestoreCreate.IsChecked == true ||
            kind == WorkflowKind.Orca && IsOrcaCacheRetentionSelected();
        RepairConsent.IsChecked = (Workflows.SupportsRepair(kind) || focusedOperation) && MainAutoRepair.IsChecked == true;
        SetDetailsOpen(false);
        // Consent given here covers this one run. A run refused during option checks never reaches the
        // run's own reset, so clear it here too, or a later Run would repair with options nobody approved.
        try { await RunWorkflowAsync(); }
        finally { RepairConsent.IsChecked = false; }
    }

    private void SetScanLight(string state, string detail)
    {
        ScanLight.BeginAnimation(OpacityProperty, null);
        ScanLight.Opacity = 1;
        string color = state switch { "running" => "#E0A317", "attention" => "#D0453A", "incomplete" => "#E0A317", _ => "#3FA95F" };
        ScanLight.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        ScanLight.Tag = state;
        ScanLight.ToolTip = detail;
        System.Windows.Automation.AutomationProperties.SetName(ScanLight, detail);
        if (state == "running" && SystemParameters.ClientAreaAnimation)
            ScanLight.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0.35, TimeSpan.FromMilliseconds(650)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
    }
}
