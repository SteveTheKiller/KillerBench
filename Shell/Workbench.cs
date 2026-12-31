using System.Globalization;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using KillerBench.Controls;
using KillerBench.Engine;
using KillerBench.Services;

namespace KillerBench.Shell;

public partial class MainWindow
{
    private readonly Queue<SessionActivityEntry> activity = new();
    private double appScale = 1;
    private void InitializeShell()
    {
        GrainTexture.Apply(this);
        InitializeShortcuts();
        InitializeWindowFrame();
        StateChanged += (_, _) =>
        {
            RefreshWindowEdge();
            MaximizeButton.Content = ((char)(WindowState == WindowState.Maximized ? 0xE923 : 0xE922)).ToString();
        };
        ThemeManager.ThemeChanged += RefreshTheme;
        Closed += (_, _) => ThemeManager.ThemeChanged -= RefreshTheme;
        InitializeSources();
        appScale = ReadNumber("AppScale", 1, 0.7, 2.5);
        ApplyAppScale(appScale);
        InitializePanels();
        InitializeSidebar();
        OutputScroll.SizeChanged += (_, _) => UpdateScaledWorkspaceWidths();
        ToolScroll.SizeChanged += (_, _) => UpdateScaledWorkspaceWidths();
        ShellReady();
        RefreshTheme();
    }

    /// <summary>The window is built. A setting that changes from here on was changed by a person.</summary>
    partial void ShellReady();

    private static double ReadNumber(string key, double fallback, double min, double max) =>
        double.TryParse(Preferences.Get(key), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && double.IsFinite(value)
            ? Math.Clamp(value, min, max) : fallback;

    private void RefreshTheme()
    {
        RefreshWindowEdge(force: true);
        ApplyThemeBorder();
    }
    private static string ThemeLabel(Theme theme) => theme == Services.Theme.SE98 ? "98SE" : theme.ToString();

    /// <summary>Says something in the footer. A screen reader speaks it, wherever the person is in the window.</summary>
    private void Report(string message)
    {
        ShowStatus(message);
        UIElementAutomationPeer.CreatePeerForElement(StatusLabel)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    private void ShowStatus(string message)
    {
        message = WithoutParameter(message);
        // The engine says it in English, and most of what it says about an option has a translation.
        string said = Controls.LocalizedText.Of(message);
        footerLine = () => Controls.LocalizedText.Of(message);
        StatusLabel.Text = said;
        activity.Enqueue(new(ActivityTime, said));
        while (activity.Count > 150) activity.Dequeue();
        ActivityLog.Text = string.Join("\n", activity.Select(entry => $"{entry.Time:HH:mm:ss}  {entry.Message}"));
        ActivityLog.ScrollToEnd();
    }

    // .NET adds the name of a parameter to what an option that can't be used says about itself. Only a developer can read that.
    private static string WithoutParameter(string message) =>
        message.EndsWith("')", StringComparison.Ordinal) && message.LastIndexOf(" (Parameter '", StringComparison.Ordinal) is > 0 and var end ? message[..end] : message;

    /// <summary>What is wrong with an option, in the window's language.</summary>
    private static string Mistake(Exception error) => Controls.LocalizedText.Of(WithoutParameter(error.Message));

    // How the footer's line and its light are said, for those that can be said again. The activity keeps what was said at the time.
    private Func<string>? footerLine, footerLight;

    private void Report(Func<string> line)
    {
        Report(line());
        footerLine = line;
    }

    /// <summary>What a check says while it works. That is for the raw output, which is English, so another language gets the name of the check instead.
    /// These lines come quickly, so a screen reader doesn't speak them. It speaks how the check ended.</summary>
    private void ReportWhileRunning(string line)
    {
        if (Services.EngineTexts.CanSay(line)) { ShowStatus(line); return; }
        string name = runningWorkflowName ?? "";
        string Running() => name + ": " + Controls.LocalizedText.Get("Str_Status_Running");
        if (StatusLabel.Text == Running()) return;
        ShowStatus(Running());
        footerLine = Running;
    }

    private void RefreshFooterLanguage()
    {
        if (footerLine is { } line) StatusLabel.Text = line();
        if (footerLight is { } light) NameScanLight(light());
    }

    private static void AnimateWidth(FrameworkElement panel, double target)
    {
        double start = panel.ActualWidth;
        panel.BeginAnimation(WidthProperty, null);
        panel.Width = target;
        if (!Anim.Enabled) return;
        panel.BeginAnimation(WidthProperty, new DoubleAnimation(start, target, Anim.Length(Anim.TileMs))
        { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop });
    }
    private void OnToggleSources(object sender, RoutedEventArgs e)
    {
        SetOutputOpen(TerminalPanel.Visibility != Visibility.Visible);
    }
    private void OnToggleActivity(object sender, RoutedEventArgs e)
    {
        bool open = !ActivityOpen;
        double from = ActivityPanel.Visibility == Visibility.Visible ? ActivityPanel.ActualHeight : 0;
        ActivityPanel.BeginAnimation(HeightProperty, null);
        ActivityPanel.Height = ActivityHeight;
        ActivityPanel.Visibility = open || Anim.Enabled ? Visibility.Visible : Visibility.Collapsed;
        activityLeaving = !open && Anim.Enabled;
        ActivityButton.Tag = open ? "on" : null;
        FitRailSpacer();
        ActivityPanel.ClipToBounds = Anim.Enabled;   // what doesn't fit yet stays inside while it moves
        if (!Anim.Enabled) return;
        var fold = new DoubleAnimation(from, open ? ActivityHeight : 0, Anim.Length(Anim.FoldMs)) { EasingFunction = Anim.FoldEase, FillBehavior = FillBehavior.Stop };
        fold.Completed += (_, _) =>
        {
            if (ActivityOpen != open) return;   // clicked again on the way
            ActivityPanel.ClipToBounds = false;
            if (!open) ActivityPanel.Visibility = Visibility.Collapsed;
            activityLeaving = false;
            FitRailSpacer();
        };
        ActivityPanel.BeginAnimation(HeightProperty, fold);
    }

    private const double ActivityHeight = 124;
    private bool activityLeaving;
    /// <summary>Whether the activity log is open, or on its way there. It can still be seen while it goes.</summary>
    private bool ActivityOpen => ActivityPanel.Visibility == Visibility.Visible && !activityLeaving;

    private void OnSearchKey(object sender, KeyEventArgs e)
    { if (e.Key == Key.Enter) { ShowEvidence(); e.Handled = true; } }
    private void OnCaptionDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && FindButtonAncestor(source)) return;
        if (e.ClickCount == 2) OnMaximize(sender, e);
        else if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }
    private static bool FindButtonAncestor(DependencyObject? item)
    {
        while (item is not null)
        {
            if (item is ButtonBase or TextBoxBase or Selector) return true;
            item = item is Visual ? VisualTreeHelper.GetParent(item) : LogicalTreeHelper.GetParent(item);
        }
        return false;
    }
    private void OnMinimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void OnMaximize(object sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void OnClose(object sender, RoutedEventArgs e) => Close();
    private void OnAppScale(object sender, MouseWheelEventArgs e)
    {
        SetAppScale(appScale + Math.Sign(e.Delta) * 0.02);
        e.Handled = true;
    }

    /// <summary>The family's whole-app zoom chord: Ctrl+Shift+Plus and Minus step by 5 percent, Ctrl+Shift+0 resets.</summary>
    private bool HandleZoomKey(Key key, ModifierKeys modifiers)
    {
        if (modifiers != (ModifierKeys.Control | ModifierKeys.Shift)) return false;
        double? target = key switch
        {
            Key.OemPlus or Key.Add => appScale + 0.05,
            Key.OemMinus or Key.Subtract => appScale - 0.05,
            Key.D0 or Key.NumPad0 => 1,
            _ => null
        };
        if (target is null) return false;
        SetAppScale(target.Value);
        return true;
    }

    private void SetAppScale(double scale)
    {
        ApplyAppScale(scale);
        Preferences.Set("AppScale", appScale.ToString(CultureInfo.InvariantCulture));
        StatusLabel.Text = Controls.LocalizedText.Get("Str_Shortcuts_AppZoom") + ": " + appScale.ToString("P0");
    }
    private void ApplyAppScale(double scale)
    {
        appScale = double.IsFinite(scale) ? Math.Clamp(Math.Round(scale, 3), 0.7, 2.5) : 1;
        ScaleHost.LayoutTransform = new ScaleTransform(appScale, appScale);
        OutputDivider.LayoutTransform = new ScaleTransform(1 / appScale, 1 / appScale);
        // Said here, so a dialog also gets the size that was saved the last time.
        KillerFamily.Windowing.DialogScale.SetAppSize(this, appScale);
        // 800 x 500 at 100%, as in MainWindow.xaml. A larger app keeps the same room, as far as the screen allows.
        KillerFamily.Windowing.WorkAreaFit.SetMinimum(this, 800 * Math.Max(1, appScale), 500 * Math.Max(1, appScale));
        // The title bar has the same size as the page, so there is another width for the search box.
        ReflowCaption();
        SizeFooter();
        // The sidebar scales with the content; below 900 effective pixels it drops to icons so the page keeps its width.
        RefreshSidebarWidth();
        SetOutputOpen(TerminalPanel.Visibility == Visibility.Visible);
        // Panes never scroll sideways at any zoom: content takes the viewport width and text wraps inside it.
        // A forced minimum content width wider than the viewport is what clipped text mid-word above 100%.
        ToolScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        OutputScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        UpdateScaledWorkspaceWidths();
        EvidenceBox.FontSize = ConsoleSize;
        EvidenceBox.TextWrapping = TextWrapping.Wrap;
        ScrollViewer.SetHorizontalScrollBarVisibility(EvidenceBox, ScrollBarVisibility.Disabled);
        ActivityLog.TextWrapping = TextWrapping.Wrap;
        TextOptions.SetTextFormattingMode(ScaleHost, appScale == 1 ? TextFormattingMode.Display : TextFormattingMode.Ideal);
        TextOptions.SetTextRenderingMode(ScaleHost, appScale == 1 ? TextRenderingMode.Auto : TextRenderingMode.Grayscale);
    }
    private void UpdateScaledWorkspaceWidths()
    {
        OutputWorkspace.Width = Math.Max(0, OutputScroll.ActualWidth - OutputWorkspace.Margin.Left - OutputWorkspace.Margin.Right);
        if (ToolScroll.Content is FrameworkElement content) content.Width = double.NaN;
    }
    private bool HandleShellKey(KeyEventArgs e)
    {
        // F1, F12, Esc on an open card, and the held-modifier layer preview are the kit's.
        if (HandleShortcutsKey(e) || HandleFamilyKey(e)) return true;
        if (HandleTabKey(e.Key, Keyboard.Modifiers)) return e.Handled = true;   // Shell/CheckTabRow.cs
        // Ctrl+, opens App Settings (Shell/AppSettings.cs), wherever focus is, a text box included.
        if (e.Key == Key.OemComma && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            ShowAppSettings();
            return true;
        }
        if (Keyboard.Modifiers != ModifierKeys.None) return false;
        switch (e.Key)
        {
            case Key.F2: OnToggleSources(this, e); break;
            case Key.F3: OnToggleActivity(this, e); break;
            default: return false;
        }
        e.Handled = true;
        return true;
    }

}
