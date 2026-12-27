// The window's own Linux half: how it starts, its frame, and the keys. Shell has what both windows share.
using System.Windows.Input;
using Avalonia.VisualTree;
using KillerBench.Controls;
using KillerBench.Services;
using KillerFamily.Compat;
using KillerFamily.Controls;

namespace KillerBench.Shell;

public partial class MainWindow : Window
{
    private CancellationTokenSource? readCancellation;

    public MainWindow()
    {
        InitializeComponent();
        HookEvents();
        InitializeRailMenus();   // Shell/FamilyMenus.cs
        InitializeCommands();
        FooterLink.AddClickHandler(ThemeStatus, VersionLabel_Click);
        // Raw output stays left to right in every language, as on Windows.
        EvidenceBox.FlowDirection = FlowDirection.LeftToRight;
        EvidenceBox.FontFamily = ActivityLog.FontFamily = new FontFamily("Consolas");   // Startup.Fonts has what stands in for it
        new KillerFamily.Accessibility.OverlayFocus(this).Track(ShortcutsOverlay, AboutOverlay, WhatsNewOverlay);
        _about = new Features.About.AboutController(this);
        TitlebarIcon.Source = AppIcon.Main;
        InitializeShell();
        InitializeNavigation();
        InitializeCheckTabs();
        InitializeWorkspace();
        InitializeWorkspaceToolbar();
        InitializeTitleSearch();
        WorkspaceNavigation.SelectedIndex = 0;
        ActivityPanel.Visibility = Visibility.Collapsed;
        SetOutputOpen(false);
        // As high as the Windows window opens. That one measures Home first, and here Home has no machine to measure before it is shown.
        Height = 793;
        Report(() => LocalizedText.Get("Str_Welcome_Status"));
        LocaleManager.LocaleChanged += RefreshLanguage;
        Closed += (_, _) => { LocaleManager.LocaleChanged -= RefreshLanguage; readCancellation?.Cancel(); };
        // After the first paint, as on Windows: what is new in this version, and then whether there is a newer one.
        Loaded += (_, _) =>
        {
            Anim.FadeIn(RootGrid);
            Dispatcher.BeginInvoke(new Action(ShowWhatsNewAfterUpdate), System.Windows.Threading.DispatcherPriority.Background);
            Dispatcher.BeginInvoke(new Action(CheckForUpdatesOnStartup), System.Windows.Threading.DispatcherPriority.Background);
        };
    }

    // ---- The frame. The window manager draws none, so the window does. ----

    private void InitializeWindowFrame()
    {
        WindowDecorations = Avalonia.Controls.WindowDecorations.None;
        WindowShadow.Give(this);
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.Antialias);   // gray smoothing, as the Windows app draws
        using (var icon = Avalonia.Platform.AssetLoader.Open(new Uri("avares://KillerBench/Assets/AppIcon.ico"))) Icon = new WindowIcon(icon);
        CaptionBar.Background ??= Brushes.Transparent;   // so its empty parts take the pointer
        InitializeSystemMenu();
        // The edges size the window, as wide as in MainWindow.xaml, whose own line for it isn't translated.
        System.Windows.Shell.WindowChrome.SetWindowChrome(this, new System.Windows.Shell.WindowChrome { ResizeBorderThickness = new Thickness(6) });
        SourceInitialized += (_, _) =>
        {
            var letGo = HoldOpeningSize(() => (Screens.ScreenFromWindow(this) ?? Screens.Primary) is { } screen ? screen.WorkingArea.ToRect(screen.Scaling).Size : null);
            Avalonia.Threading.DispatcherTimer.RunOnce(letGo, TimeSpan.FromSeconds(2));
            KillerFamily.Windowing.WorkAreaFit.Fit(this);
        };
    }

    /// <summary>Keeps the window that just opened inside its screen until the returned action lets go. Once isn't enough on Wayland: the screen is
    /// known only a moment after the window, and GNOME may answer the first size after that, which brings it back.</summary>
    internal Action HoldOpeningSize(Func<Size?> room)
    {
        Fit();
        Screens.Changed += OnScreens;
        PropertyChanged += OnSize;
        return () => { Screens.Changed -= OnScreens; PropertyChanged -= OnSize; };

        void OnScreens(object? sender, EventArgs e) => Fit();
        // Not in the middle of the desktop's own change, which sets one side after the other.
        void OnSize(object? sender, AvaloniaPropertyChangedEventArgs e) { if (e.Property == ClientSizeProperty) Avalonia.Threading.Dispatcher.UIThread.Post(Fit); }
        void Fit()
        {
            if (WindowState != WindowState.Normal || room() is not { } screen) return;
            Width = OpeningLength(Width, MinWidth, screen.Width);
            Height = OpeningLength(Height, MinHeight, screen.Height);
        }
    }

    /// <summary>A side of the window as it opens keeps a tenth of the screen free, as WorkAreaFit does it on Windows. A Wayland desktop doesn't say
    /// how much of the screen its own bar takes, so without that room the window's foot could be below the screen.</summary>
    internal static double OpeningLength(double wanted, double least, double screen) => Math.Min(wanted, Math.Max(least, screen * 0.9));

    /// <summary>What moves the footer's bar. XAML can't name a transform here.</summary>
    private TranslateTransform ScanProgressSlide
    {
        get
        {
            if (ScanProgressFill.RenderTransform is TranslateTransform slide) return slide;
            ScanProgressFill.RenderTransform = slide = new();
            return slide;
        }
    }

    private void ApplyThemeBorder() { }

    private void RefreshWindowEdge(bool force = false)
    {
        // A window that fills the screen has no edge to show.
        if (WindowState == WindowState.Maximized) WindowEdgeBorder.BorderBrush = Brushes.Transparent;
        else WindowEdgeBorder.SetResourceReference(Border.BorderBrushProperty, "AppBorderBrush");
        ResizeGrip.IsHitTestVisible = WindowState == WindowState.Normal;   // the dots stay, as on Windows, and can't be pulled then
    }

    // ---- What the Windows window has and this one doesn't. ----

    private static double ConsoleSize => 14;
    private static DateTimeOffset ActivityTime => DateTimeOffset.Now;

    // ---- Keys ----

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        // The What's new card is modal: Esc closes it and the app's shortcuts wait behind it.
        if (WhatsNewOwnsKey(e)) return;
        if (e.Key == Key.Escape && TitleSearchPopup.IsOpen) { CloseTitleSearch(); OverviewButton.Focus(); e.Handled = true; return; }
        if (HandleShellKey(e)) return;
        if (HandleZoomKey(e.Key, Keyboard.Modifiers)) { e.Handled = true; return; }
        if (e.Key == Key.G && Keyboard.Modifiers == (ModifierKeys.Alt | ModifierKeys.Shift)) { ToggleFilmGrain(); e.Handled = true; return; }
        if (e.Key == Key.Escape && readCancellation is not null) { OnCancel(this, e); e.Handled = true; }
    }

    private void OnCancel(object sender, RoutedEventArgs e)
    {
        readCancellation?.Cancel();
        Report(() => LocalizedText.Get("Str_Ui_StopRequested"));
        CancelButton.IsEnabled = false;
    }

    // Text that code sets does not follow the language by itself, so a change sets it again.
    private void RefreshLanguage()
    {
        RefreshFooterLanguage();
        ReflowCaption();
        RefreshMap();
        RefreshCheckTabTitles();
        ShowCurrentArea();
        RefreshSessionHistory();
        BuildOpenRepairs();
        if (CheckTabs.SelectedItem is CheckTab open) BuildCheckPage(open);
        RefreshWorkflowReportLanguage();
        RefreshWorkspaceToolbarLanguage();
        CloseTitleSearch();   // the next search is in the new language
    }
}
