using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace KillerBench.Shell;

// What the footer shows while something runs: the bar with its name, and the light with how the last run ended.
public partial class MainWindow
{
    private const double ScanSweepWidth = 48;
    private bool workflowOutputActiveValue;
    // Every live run passes through this flag, so the footer scan bar follows it on every page.
    private bool workflowOutputActive
    {
        get => workflowOutputActiveValue;
        set { workflowOutputActiveValue = value; SetScanProgress(value ? runningWorkflowName : null); MarkRunningCheckTab(value); }
    }
    private string? runningWorkflowName;
    private DoubleAnimation? scanProgressSweep;
    private bool scanFractionShown;

    private void SetScanProgress(string? name)
    {
        if (ScanProgress is null) return;
        if (name is null)
        {
            ScanProgress.Visibility = Visibility.Collapsed;
            ScanProgressSlide.BeginAnimation(TranslateTransform.XProperty, null);
            scanFractionShown = false;
            ScanProgressFill.Width = ScanSweepWidth;
            return;
        }
        ScanProgressLabel.Text = name;
        System.Windows.Automation.AutomationProperties.SetName(ScanProgress, name);
        ScanProgress.ToolTip = EvidenceTitle.Text;
        if (ScanProgress.Visibility == Visibility.Visible) return;
        ScanProgress.Visibility = Visibility.Visible;
        StartScanSweep();
    }

    // Until the engine reports a count the bar sweeps, since there is nothing true to fill it with.
    private void StartScanSweep()
    {
        scanFractionShown = false;
        ScanProgressFill.Width = ScanSweepWidth;
        // With the system's animations off the bar holds still in the middle instead of sweeping.
        if (!SystemParameters.ClientAreaAnimation) { ScanProgressSlide.X = 56; return; }
        scanProgressSweep ??= new(-48, 160, TimeSpan.FromSeconds(1.4)) { RepeatBehavior = RepeatBehavior.Forever };
        ScanProgressSlide.BeginAnimation(TranslateTransform.XProperty, scanProgressSweep);
    }

    /// <summary>The engine's position in the whole run, 0 to 1: the bar stops sweeping and fills to it.
    /// ShellProgress folds a run's phases (a full scan's areas, then its repair checks) into one fraction.</summary>
    private void SetScanFraction(double fraction)
    {
        if (ScanProgress is null || !workflowOutputActive) return;
        fraction = Math.Clamp(fraction, 0, 1);
        if (!scanFractionShown)
        {
            scanFractionShown = true;
            ScanProgressSlide.BeginAnimation(TranslateTransform.XProperty, null);
            ScanProgressSlide.X = 0;
        }
        double track = ScanProgressFill.Parent is FrameworkElement { ActualWidth: > 0 } bar ? bar.ActualWidth : 160;
        ScanProgressFill.Width = track * fraction;
        System.Windows.Automation.AutomationProperties.SetHelpText(ScanProgress, fraction.ToString("P0", CultureInfo.CurrentCulture));
    }

    // The footer bar takes you back to the run: Home for a part scan, the live output for anything else.
    private void ScanProgress_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Space)) return;
        e.Handled = true;
        ReturnToRun();
    }

    private void ScanProgress_Click(object sender, MouseButtonEventArgs e) => ReturnToRun();

    private void ReturnToRun()
    {
        if (!workflowOutputActive) return;
        if (homeScanPart is not null) { ShowHome(); return; }
        if (runningCheckTab is not null) CheckTabs.SelectedItem = runningCheckTab;
        SetOutputView();
    }

    private void SetScanLight(string state, string detail)
    {
        ScanLight.BeginAnimation(OpacityProperty, null);
        ScanLight.Opacity = 1;
        string color = state switch { "running" => "#E0A317", "attention" => "#D0453A", "incomplete" => "#E0A317", _ => "#3FA95F" };
        ScanLight.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        ScanLight.Tag = state;
        footerLight = () => Controls.LocalizedText.Of(detail);
        NameScanLight(footerLight());
        if (state == "running" && SystemParameters.ClientAreaAnimation)
            ScanLight.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0.35, TimeSpan.FromMilliseconds(650)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
    }

    private void SetScanLight(string state, Func<string> detail)
    {
        SetScanLight(state, detail());
        footerLight = detail;
    }

    private void NameScanLight(string detail)
    {
        ScanLight.ToolTip = detail;
        System.Windows.Automation.AutomationProperties.SetName(ScanLight, detail);
    }
}
