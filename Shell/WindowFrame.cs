using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using KillerBench.Controls;
using KillerBench.Services;
using KillerFamily.Accessibility;
using KillerFamily.Windowing;

namespace KillerBench.Shell;

// The window's own frame on Windows: its edge and corners, snapping, the work area, and a key that Windows keeps to itself.
// Linux/MainWindow.Linux.cs has the Linux half.
public partial class MainWindow
{
    private void InitializeWindowFrame()
    {
        SourceInitialized += (_, _) => { RefreshWindowEdge(force: true); DwmChrome.SetThemeBorder(this); };
        LocationChanged += (_, _) => RefreshWindowEdge();
        SizeChanged += (_, _) => RefreshWindowEdge();
        // Windows 11 snap layouts flyout on the maximize button. Attached after WindowChrome's
        // hook, so it answers WM_NCHITTEST first.
        SourceInitialized += (_, _) => SnapLayouts.Attach(this, MaximizeButton);
        // Before the first show: a default size larger than this monitor's work area is shrunk
        // to fit and the window moved onto it.
        SourceInitialized += (_, _) => WorkAreaFit.Fit(this);
    }

    private void ApplyThemeBorder() => DwmChrome.SetThemeBorder(this);

    // Last (maximized, snapped, fills screen) applied, so the per-pixel moves of a drag cost a compare.
    private (bool, bool, bool)? windowEdgeState;
    // Edged by the family rule (kit DwmChrome.ShowsClientEdge), as in KillerScan and KillerShell: the
    // window's 1px edge while it floats and on a half or quarter snap, and none when it fills the
    // screen. Windows 11 draws no outline of its own around this window (seen on a real screen), so
    // this is the only line. Under a Windows contrast theme a floating window has another one,
    // WindowFrameThickness, and stays without this. The corners are always square. A snap leaves
    // WindowState at Normal, so this also runs on every move and resize.
    private void RefreshWindowEdge(bool force = false)
    {
        bool maximized = WindowState == WindowState.Maximized;
        bool snapped = DwmChrome.IsSnapped(this, out bool fillsScreen);
        if (!force && windowEdgeState == (maximized, snapped, fillsScreen)) return;
        windowEdgeState = (maximized, snapped, fillsScreen);
        bool nativeCorners = DwmChrome.SetRoundedCorners(this,
            !maximized && !snapped && ThemeManager.Current != Theme.SE98);
        if (DwmChrome.ShowsClientEdge(maximized, snapped, fillsScreen, floatingEdge: !nativeCorners || !HighContrastResources.GetIsActive(this)))
            WindowEdgeBorder.SetResourceReference(Border.BorderBrushProperty, "AppBorderBrush");
        else WindowEdgeBorder.BorderBrush = Brushes.Transparent;
    }

    // A contrast theme that Windows turns on or off while the window is open.
    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == HighContrastResources.IsActiveProperty && windowEdgeState is not null) RefreshWindowEdge(force: true);
    }

    private bool zeroKeyDown;

    /// <summary>Windows keeps Ctrl+Shift+0 for switching the input language and takes its key-down,
    /// so only the key-up arrives. The missing press is raised then, and goes where a press would.</summary>
    private void InitializeSizeResetKey()
    {
        AddHandler(Keyboard.PreviewKeyDownEvent, new KeyEventHandler((_, e) => zeroKeyDown |= e.Key == Key.D0), handledEventsToo: true);
        AddHandler(Keyboard.PreviewKeyUpEvent, new KeyEventHandler((_, e) =>
        {
            if (e.Key != Key.D0) return;
            if (!zeroKeyDown && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
                (e.OriginalSource as IInputElement ?? this).RaiseEvent(
                    new KeyEventArgs(e.KeyboardDevice, e.InputSource, e.Timestamp, Key.D0) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            zeroKeyDown = false;
        }), handledEventsToo: true);
    }
}
