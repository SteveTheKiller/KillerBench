using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KillerBench.Engine;

internal static class DemoScreenshotChecks
{
    internal static int Run()
    {
        IsolatedDesktop.Verify();
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
        var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(
            new System.Windows.Threading.DispatcherSynchronizationContext(application.Dispatcher));
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        { Source = new Uri("/KillerBench;component/Themes/Dark.xaml", UriKind.Relative) });
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        { Source = new Uri("/KillerBench;component/Controls/Controls.xaml", UriKind.Relative) });
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        { Source = new Uri("/KillerBench;component/Themes/Instrument.xaml", UriKind.Relative) });
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        { Source = new Uri("/KillerBench;component/Strings/en-US.xaml", UriKind.Relative) });
        KillerFamily.Theming.AccentShadow.Initialize();   // as App.OnStartup does: Light Orange draws a rim around its accent text
        KillerBench.Controls.SharpEdges.Install();
        KillerBench.Services.ThemeManager.Initialize();
        KillerBench.Services.ThemeManager.Apply(KillerBench.Services.Theme.Dark);
        KillerBench.Services.ThemeManager.ApplyAccent(KillerBench.Services.Theme.Dark, KillerBench.Services.Accent.Yellow);

        KillerBench.Services.ThemeManager.GetSetting = _ => null;
        KillerBench.Services.ThemeManager.SetSetting = (_, _) => { };
        KillerBench.Services.FilmGrain.Initialize();   // as App.OnStartup does: 98SE's white areas get their grain here

        string output = Environment.GetEnvironmentVariable("KILLERBENCH_SCREENSHOT_OUTPUT") ??
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "bench-landing", "screenshots"));
        Directory.CreateDirectory(Path.Combine(output, "store"));
        RenderWorkspaceShots(output);

        typeof(KillerBench.App).GetProperty("DemoMode")!.SetValue(null, true);
        typeof(KillerBench.App).GetProperty("ScreenshotMode")!.SetValue(null, true);
        var dark = KillerBench.Services.Theme.Dark;
        var light = KillerBench.Services.Theme.Light;
        var black = KillerBench.Services.Theme.Black;
        var A = (KillerBench.Services.Accent a) => (KillerBench.Services.Accent?)a;
        var shots = new Shot[]
        {
            new("01.png", WorkflowKind.CommonProblems, dark, A(KillerBench.Services.Accent.Yellow), Width: 1600, Height: 1000),
            // Dark and Black carry the gallery, each shot with its own accent. Every other theme appears once at most.
            // A window is only as big as what it shows, and two of them have a right-click card open.
            new("02.png", WorkflowKind.WindowsUpdate, black, A(KillerBench.Services.Accent.Red), Width: 1120, Height: 674, PixelScale: 2),
            new("03.png", WorkflowKind.Network, light, A(KillerBench.Services.Accent.Orange), Grain: false, Width: 1080, Height: 658, PixelScale: 2),
            new("04.png", WorkflowKind.Printing, KillerBench.Services.Theme.SE98, null, Scale: 1.25, Width: 1200, Height: 786, PixelScale: 2, Card: "LeftPanel", CardX: 130, CardY: 262),
            new("05.png", WorkflowKind.CoreWindowsServices, dark, A(KillerBench.Services.Accent.Green), Scale: 1.1, Repair: true, Width: 1200, Height: 832, PixelScale: 2),
            new("06.png", WorkflowKind.CommonProblems, black, A(KillerBench.Services.Accent.Teal), Raw: true, Width: 1140, Height: 750, PixelScale: 2, Card: "SearchBox", CardX: 330, CardY: 14),
            new("07.png", WorkflowKind.Cleanup, black, A(KillerBench.Services.Accent.Purple), OutputHidden: true, Log: true, Width: 1040, Height: 750, PixelScale: 2),
            new("08.png", WorkflowKind.Depot, KillerBench.Services.Theme.Delirium, null, Width: 1060, Height: 690, PixelScale: 2),
            new("09.png", WorkflowKind.Storage, KillerBench.Services.Theme.Exposure, A(KillerBench.Services.Accent.Orange), Scale: 0.9, Width: 1000, Height: 604, PixelScale: 2),
            new("10.png", WorkflowKind.BitLocker, dark, A(KillerBench.Services.Accent.Orange), Width: 1140, Height: 674, PixelScale: 2),
            new("11.png", WorkflowKind.CommonProblems, dark, A(KillerBench.Services.Accent.Blue), Shortcuts: true, Width: 1280),
            new("12.png", WorkflowKind.Certificates, KillerBench.Services.Theme.Bruised, A(KillerBench.Services.Accent.Green), Scale: 1.2, Width: 1260, Height: 802, PixelScale: 2),
            new("13.png", WorkflowKind.CommonProblems, KillerBench.Services.Theme.TrashPolka, null, Width: 1600, Height: 1000),
            new("14.png", WorkflowKind.InstalledApps, black, A(KillerBench.Services.Accent.Green), Scale: 1.25, Width: 1300, Height: 834, PixelScale: 2),
            new("15.png", WorkflowKind.DeviceProblems, dark, A(KillerBench.Services.Accent.Magenta), Width: 1040, Height: 658, PixelScale: 2),
            new("16.png", WorkflowKind.Privacy, black, A(KillerBench.Services.Accent.Yellow), Scale: 1.1, Width: 1120, Height: 734, PixelScale: 2),
            // The Store's ten. It takes nothing smaller than 1366 by 768 pixels, and none of these repeats a picture of the site.
            new("store/01.png", WorkflowKind.CommonProblems, KillerBench.Services.Theme.Exposure, A(KillerBench.Services.Accent.Orange), Width: 1280, Height: 800, PixelScale: 2),
            new("store/02.png", WorkflowKind.Network, dark, A(KillerBench.Services.Accent.Teal), Width: 1120, Height: 658, PixelScale: 2),
            new("store/03.png", WorkflowKind.WindowsUpdate, light, A(KillerBench.Services.Accent.Blue), Width: 1100, Height: 674, PixelScale: 2),
            new("store/04.png", WorkflowKind.Storage, KillerBench.Services.Theme.TrashPolka, null, Width: 1060, Height: 658, PixelScale: 2),
            new("store/05.png", WorkflowKind.CoreWindowsServices, black, A(KillerBench.Services.Accent.Orange), Repair: true, Width: 1100, Height: 746, PixelScale: 2),
            new("store/06.png", WorkflowKind.InstalledApps, KillerBench.Services.Theme.SE98, null, Width: 1120, Height: 720, PixelScale: 2),
            new("store/07.png", WorkflowKind.Printing, KillerBench.Services.Theme.Bruised, A(KillerBench.Services.Accent.Red), Scale: 1.25, Width: 1260, Height: 798, PixelScale: 2),
            new("store/08.png", WorkflowKind.BitLocker, KillerBench.Services.Theme.Bruised, A(KillerBench.Services.Accent.Blue), Scale: 1.1, Width: 1180, Height: 752, PixelScale: 2),
            new("store/09.png", WorkflowKind.DeviceProblems, KillerBench.Services.Theme.Exposure, A(KillerBench.Services.Accent.Teal), Log: true, OutputHidden: true, Width: 1060, Height: 700, PixelScale: 2),
            new("store/10.png", WorkflowKind.CommonProblems, light, A(KillerBench.Services.Accent.Purple), Shortcuts: true, Width: 1280, PixelScale: 2),
            // The link preview shows this window's top.
            new("preview.png", WorkflowKind.CommonProblems, dark, A(KillerBench.Services.Accent.Yellow), Width: 1100, Height: 800, PixelScale: 2),
            new("overview-storage.png", WorkflowKind.Storage, dark, A(KillerBench.Services.Accent.Yellow), Width: 1600, Height: 1000, Area: 11),
            new("matrix-privacy.png", WorkflowKind.Privacy, KillerBench.Services.Theme.Bruised, A(KillerBench.Services.Accent.Blue), Scale: 1.25, OutputHidden: true, Height: 1000),
            new("matrix-maintenance.png", WorkflowKind.Cleanup, KillerBench.Services.Theme.Bruised, A(KillerBench.Services.Accent.Red), Scale: 1.5, Width: 1600, Height: 1000),
            new("matrix-devices.png", WorkflowKind.DeviceProblems, KillerBench.Services.Theme.Decay, null, Scale: 2, Width: 1920, Height: 1080),
            new("matrix-small.png", WorkflowKind.CommonProblems, dark, A(KillerBench.Services.Accent.Blue), Scale: .7, Width: 800, Height: 500),
            new("matrix-zoom250.png", WorkflowKind.InstalledApps, light, A(KillerBench.Services.Accent.Purple), Scale: 2.5, Width: 1920, Height: 1080)
        };
        foreach (var shot in shots) RenderShot(shot, output);
        KillerBench.Services.ThemeManager.Apply(dark);
        File.WriteAllText(Path.Combine(output, "capture-manifest.json"), System.Text.Json.JsonSerializer.Serialize(shots,
            new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        Require(cutHeadings.Count == 0, string.Join(Environment.NewLine, cutHeadings));
        Console.WriteLine("PASS: four workspace views, grouped search, three toolbar modes, sixteen gallery images, ten for the Store and five size, zoom and tool variants rendered without a cursor: " + output);
        application.Shutdown();
        return 0;
    }

    private sealed record Shot(string File, WorkflowKind Kind, KillerBench.Services.Theme Theme, KillerBench.Services.Accent? Accent,
        double Scale = 1, bool Grain = true, bool Raw = false, bool OutputHidden = false, bool Shortcuts = false, bool Repair = false, bool Log = false,
        double Width = 1440, double Height = 900, double PixelScale = 1, int? Area = null,
        string? Card = null, double CardX = 0, double CardY = 0);

    private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    private static void Call(object target, string name, params object?[] args) =>
        (target.GetType().GetMethod(name, Private) ?? throw new InvalidOperationException("Missing " + name)).Invoke(target, args);

    private static void RenderWorkspaceShots(string output)
    {
        var window = new KillerBench.Shell.MainWindow
        {
            WindowStartupLocation = WindowStartupLocation.Manual,
            ShowActivated = false,
            ShowInTaskbar = false,
            Left = SystemParameters.VirtualScreenLeft - 2000,
            Top = SystemParameters.VirtualScreenTop,
            Width = 800,
            Height = 500
        };
        try
        {
            window.Show();
            Call(window, "ApplyAppScale", 2.5);
            var navigation = (ListBox)window.FindName("WorkspaceNavigation");
            var destinations = navigation.Items.OfType<ListBoxItem>().ToDictionary(item => (string)item.Tag);
            Call(window, "ApplyAppScale", 1d);
            // The map fits its viewport now, so a short window is what makes the score column scroll.
            TitleTabsChecks.OnSmallScreen(window, 800, 320);
            navigation.SelectedItem = destinations["Overview"];
            Settle(window);
            var overview = (Border)window.FindName("OverviewPage");
            var viewer = window.FindName("OverviewScroll") as ScrollViewer;
            Require(viewer is not null, "Overview uses the shared pane-edge shadow viewer.");
            viewer!.ScrollToTop();
            Settle(window);
            // What scrolls fades out at the edge that has more behind it.
            var content = (UIElement)viewer.Template.FindName("PART_ScrollContentPresenter", viewer);
            bool[] Fades() => content.OpacityMask is LinearGradientBrush mask ? [mask.GradientStops[0].Color.A < 255, mask.GradientStops[^1].Color.A < 255] : [false, false];
            Require(viewer.ScrollableHeight > 0 && Fades() is [false, true], "Home fades out at its foot, where more of it lies, and not at its top.");
            viewer.ScrollToBottom();
            Settle(window);
            Require(Fades() is [true, false], "At its end Home fades out at the top only.");
            viewer.ScrollToTop();
            Settle(window);
            Call(window, "ApplyAppScale", 2.5);
            TitleTabsChecks.OnSmallScreen(window, 800, 500);
            navigation.SelectedItem = destinations["History"];
            Settle(window);
            var open = (Button)window.FindName("OpenSavedWorkflowButton");
            var viewport = (FrameworkElement)window.FindName("ZoomViewport");
            open.BringIntoView();
            Settle(window);
            var bounds = open.TransformToAncestor(viewport).TransformBounds(new Rect(open.RenderSize));
            Require(open.IsVisible && open.IsEnabled && bounds.Width > 0 && bounds.Height > 0 &&
                bounds.Left >= -1 && bounds.Top >= -1 &&
                bounds.Right <= viewport.ActualWidth + 1 && bounds.Bottom <= viewport.ActualHeight + 1,
                $"History's saved-workflow action fits inside the visible viewport at 250% and 800x500. Action {bounds}, viewport {viewport.RenderSize}.");

            window.Width = 1025;
            Call(window, "ApplyAppScale", 1d);
            Call(window, "FitInitialOverviewHeight");
            Settle(window);
            var grain = (CheckBox)window.FindName("FilmGrainCheck");
            var evidence = (FrameworkElement)window.FindName("TerminalPanel");
            navigation.SelectedItem = destinations["Overview"];
            Settle(window);
            Require(!evidence.IsVisible, "Overview opens on the map alone; details swap in only when an area is chosen.");
            Call(window, "ShowAreaEvidence");
            Settle(window);
            Require(evidence.IsVisible && !((FrameworkElement)window.FindName("OverviewPage")).IsVisible,
                "Choosing an area swaps its details in over the map instead of beside it.");
            // What can be clicked has no film grain. These cards open something, so the switch changes nothing on them.
            var areaCard = ((StackPanel)window.FindName("AreaSummaryMore")).Children.OfType<KillerBench.Controls.ColumnsPanel>().First().Children.OfType<Border>().First();
            foreach (FrameworkElement card in new FrameworkElement[] { areaCard })
            {
                grain.IsChecked = true;
                grain.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                Settle(window);
                byte[] on = CardPaddingPixels(card);
                grain.IsChecked = false;
                grain.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                Settle(window);
                byte[] off = CardPaddingPixels(card);
                Require(ChangedPixels(on, off) == 0, "A card that opens something is clean, with film grain on or off.");
            }
            grain.IsChecked = true;
            grain.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            Settle(window);
            byte[] evidenceOn = GrainPixels(evidence);
            grain.IsChecked = false;
            grain.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            Settle(window);
            byte[] evidenceOff = GrainPixels(evidence);
            Require(ChangedPixels(evidenceOn, evidenceOff) > 32, "The established evidence pane calibrates visible film grain.");
            Require(ChangedPixels(evidenceOff, GrainPixels(evidence)) == 0, "The unchanged grain-off pane is the absent texture control.");
            grain.IsChecked = true;
            grain.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            Settle(window);
            foreach (string destination in new[] { "Overview", "History" })
            {
                navigation.SelectedItem = destinations[destination];
                Settle(window);
                var pane = (FrameworkElement)window.FindName(destination + "Page");
                byte[] on = GrainPixels(pane);
                grain.IsChecked = false;
                grain.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                Settle(window);
                Require(ChangedPixels(on, GrainPixels(pane)) > 32, destination + " uses the same visible KillerUI grain and shared toggle as the evidence pane.");
                grain.IsChecked = true;
                grain.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                Settle(window);
            }
            navigation.SelectedItem = destinations["History"];
            Settle(window);
            VerifySharedPicker(window);
            Capture(window, Path.Combine(output, "workspace-history.png"), 1);
            navigation.SelectedItem = destinations["Overview"];
            Settle(window);
            Capture(window, Path.Combine(output, "workspace-overview.png"), 1);
            Call(window, "ShowAreaEvidence");
            Settle(window);
            Capture(window, Path.Combine(output, "workspace-area.png"), 1);
            ((Button)window.FindName("OutputBackButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Settle(window);
            Require(((FrameworkElement)window.FindName("OverviewPage")).IsVisible && !evidence.IsVisible, "Back swaps the map in again.");
            navigation.SelectedItem = destinations["Tools"];
            Settle(window);
            Capture(window, Path.Combine(output, "workspace-tools.png"), 1);
            navigation.SelectedItem = destinations["Overview"];
            var titleSearch = (TextBox)window.FindName("TitleSearchBox");
            titleSearch.Text = "network";
            var searchPopup = (System.Windows.Controls.Primitives.Popup)window.FindName("TitleSearchPopup");
            DateTime deadline = DateTime.UtcNow.AddSeconds(4);
            while (!searchPopup.IsOpen && DateTime.UtcNow < deadline)
                window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Require(searchPopup.IsOpen && ((ListBox)window.FindName("TitleSearchResults")).Items.Count > 0,
                "The actual grouped search flyout renders matching areas and tools.");
            Settle(window);
            Capture((FrameworkElement)VisualTreeHelper.GetParent(searchPopup.Child), Path.Combine(output, "search-results.png"), 1);
            searchPopup.IsOpen = false;
            titleSearch.Clear();
            var toolbar = (ContextMenu)window.FindName("ToolbarMenu");
            foreach (var (label, file) in new[] { ("Str_Toolbar_TextBeside", "toolbar-beside.png"), ("Str_Toolbar_TextNone", "toolbar-icons.png"), ("Str_Toolbar_TextOnly", "toolbar-text.png") })
            {
                KillerBench.Shell.MainWindow.FindCardTile(toolbar, label).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Settle(window);
                Capture(window, Path.Combine(output, file), 1);
            }
        }
        finally
        {
            window.Close();
        }
    }

    private static void VerifySharedPicker(Window owner)
    {
        string root = Path.Combine(Path.GetTempPath(), "kit-picker-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var picker = new KillerBench.Controls.FileDialog(KillerBench.Controls.FileDialogMode.Open)
            { Owner = owner, InitialDirectory = root, ShowInTaskbar = false };
        Exception? failure = null;
        int stage = 0;
        DateTime deadline = DateTime.UtcNow.AddSeconds(10);
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
        timer.Tick += (_, _) =>
        {
            try
            {
                if (DateTime.UtcNow > deadline) throw new TimeoutException("Shared picker readiness timed out at stage " + stage);
                if (!picker.IsVisible) return;
                if (stage == 0 && ((TextBox)picker.FindName("PathBox")).Text.TrimEnd('\\') != root.TrimEnd('\\')) return;
                if (stage == 1 && PresentationSource.FromVisual((TextBox)picker.FindName("NewFolderBox")) is null) return;
                if (stage == 0)
                {
                    var open = (Button)picker.FindName("NewFolderButton");
                    Require(open.IsVisible && open.ToolTip?.ToString()?.Contains("Ctrl+Shift+N", StringComparison.Ordinal) == true,
                        "The current KillerUI picker exposes its New folder action and shortcut.");
                    open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    stage = 1;
                    return;
                }
                // The box checks names on the picker's disk worker, so each answer is waited for on the timer.
                var input = (TextBox)picker.FindName("NewFolderBox");
                var error = (TextBlock)picker.FindName("NewFolderError");
                if (stage == 1) { Enter(input, "NUL"); stage = 2; return; }
                if (stage == 2)
                {
                    if (!error.IsVisible) return;
                    Require(Directory.GetDirectories(root).Length == 0,
                        "The shared picker rejects a Windows reserved name before creating anything.");
                    Enter(input, "Fixture folder");
                    stage = 3;
                    return;
                }
                if (!Directory.Exists(Path.Combine(root, "Fixture folder"))) return;
                timer.Stop();
                picker.Close();
            }
            catch (Exception error) { failure = error; timer.Stop(); picker.Close(); }
        };
        try
        {
            timer.Start();
            picker.ShowDialog(owner);
            if (failure is not null) throw new InvalidOperationException("Shared picker behavior check failed.", failure);
            Require(stage == 3 && Directory.Exists(Path.Combine(root, "Fixture folder")),
                "The shared picker rejects a reserved name and creates the valid fixture folder through its actual New folder controls.");
        }
        finally { timer.Stop(); if (picker.IsVisible) picker.Close(); }

        static void Enter(TextBox input, string name)
        {
            input.Text = name;
            input.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
                PresentationSource.FromVisual(input), 0, System.Windows.Input.Key.Enter) { RoutedEvent = System.Windows.Input.Keyboard.KeyDownEvent });
        }
    }

    private static byte[] GrainPixels(FrameworkElement pane)
    {
        var owner = Window.GetWindow(pane);
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(owner.ActualWidth),
            (int)Math.Ceiling(owner.ActualHeight), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(owner);
        // A blank strip inside the pane padding avoids labels, controls, edges and shadows.
        var pixels = new byte[8 * 64 * 4];
        Point origin = pane.TranslatePoint(new Point(8, 80), owner);
        bitmap.CopyPixels(new Int32Rect((int)origin.X, (int)origin.Y, 8, 64), pixels, 8 * 4, 0);
        return pixels;
    }

    private static int ChangedPixels(byte[] before, byte[] after)
    {
        int changed = 0;
        for (int index = 0; index < before.Length; index += 4)
            if (BitConverter.ToInt32(before, index) != BitConverter.ToInt32(after, index)) changed++;
        return changed;
    }

    private static byte[] CardPaddingPixels(FrameworkElement card)
    {
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(card.ActualWidth), (int)Math.Ceiling(card.ActualHeight),
            96, 96, PixelFormats.Pbgra32);
        bitmap.Render(card);
        var pixels = new byte[4 * 24 * 4];
        bitmap.CopyPixels(new Int32Rect(4, 12, 4, 24), pixels, 16, 0);
        return pixels;
    }

    private static readonly List<string> cutHeadings = [];

    private static void RenderShot(Shot shot, string output)
    {
        if (shot.Accent is { } accent) KillerBench.Services.ThemeManager.ApplyAccent(shot.Theme, accent);
        KillerBench.Services.ThemeManager.Apply(shot.Theme);
        var window = new KillerBench.Shell.MainWindow
        {
            WindowStartupLocation = WindowStartupLocation.Manual,
            ShowActivated = false,
            ShowInTaskbar = false,
            // WPF moves an open card back onto a monitor, so a window with one has to be on a monitor too.
            Left = shot.Card is null ? SystemParameters.VirtualScreenLeft - 2000 : 0,
            Top = shot.Card is null ? SystemParameters.VirtualScreenTop : 0,
            Width = shot.Width,
            Height = shot.Height,
            MaxWidth = shot.Width,
            MaxHeight = shot.Height
        };
        bool grainToggled = false;
        try
        {
            window.Show();
            window.Width = shot.Width;
            window.Height = shot.Height;
            Settle(window);
            var workflowPicker = (ComboBox)window.FindName("MainWorkflow");
            var raw = (TextBox)window.FindName("EvidenceBox");
            var report = (StackPanel)window.FindName("ReportContent");
            static IEnumerable<object> Logical(object node) =>
                node is DependencyObject parent ? LogicalTreeHelper.GetChildren(parent).Cast<object>().SelectMany(child => Logical(child).Prepend(child)) : [];
            Require(Logical(report).OfType<TextBlock>().Any(heading => heading.Text == "Full system scan report") &&
                window.FindName("ZoomViewport") is Grid { IsHitTestVisible: false } && !window.AllowDrop,
                "Screenshot launch opens a finished, read-only synthetic report");
            Require(window.FindName("TitleSearchBox") is TextBox { IsEnabled: true, Focusable: false },
                "The search box looks as it does while nothing runs, and takes no text");

            if (!shot.Grain) { Call(window, "ToggleFilmGrain"); grainToggled = true; }
            if (shot.Scale != 1) Call(window, "ApplyAppScale", shot.Scale);
            TitleTabsChecks.OnSmallScreen(window, shot.Width, shot.Height);   // The picture keeps its size at 250% too.
            bool overviewShot = shot.Kind == WorkflowKind.CommonProblems;
            var navigation = (ListBox)window.FindName("WorkspaceNavigation");
            string destination = overviewShot || shot.Area is not null ? "Overview" : "Tools";
            navigation.SelectedItem = navigation.Items.OfType<ListBoxItem>().Single(item => Equals(item.Tag, destination));
            Settle(window);

            workflowPicker.SelectedItem = WorkflowCatalog.All.Single(item => item.Kind == shot.Kind);
            var run = typeof(KillerBench.Shell.MainWindow).GetMethod("RunDemoWorkflowAsync", Private)
                ?? throw new InvalidOperationException("Missing demo workflow entry point.");
            var task = (Task?)run.Invoke(window, [shot.Kind, shot.Repair, true])
                ?? throw new InvalidOperationException("Demo workflow did not start.");
            Require(task.IsCompleted, "Screenshot fixture completes without live progress or providers");
            task.GetAwaiter().GetResult();
            Settle(window);
            RenderedTypographyChecks.VerifySubtitle(window);
            Require(raw.Text.Contains(DemoWorkflow.MachineName, StringComparison.Ordinal) &&
                !raw.Text.Contains(Environment.MachineName, StringComparison.OrdinalIgnoreCase) &&
                !raw.Text.Contains("Starting live checks", StringComparison.Ordinal),
                "Raw demo output contains only the fictional machine");
            Require(Logical(report).OfType<TextBlock>().Any(heading => heading.Text.EndsWith(" report", StringComparison.Ordinal)) &&
                !System.Text.RegularExpressions.Regex.IsMatch(raw.Text,
                    "demo|fabricated|synthetic|simulat", System.Text.RegularExpressions.RegexOptions.IgnoreCase) &&
                ((TextBlock)window.FindName("ModeLabel")).Text == "OPERATION ENDED",
                "Screenshot reports and status use normal product wording");
            if (overviewShot)
            {
                navigation.SelectedItem = navigation.Items.OfType<ListBoxItem>().Single(item => Equals(item.Tag, "Tools"));
                navigation.SelectedItem = navigation.Items.OfType<ListBoxItem>().Single(item => Equals(item.Tag, "Overview"));
                Settle(window);
                // One pane: Overview lands on the map, and the selected area's details swap in over it.
                Require(window.FindName("SystemAreas") is FrameworkElement { IsVisible: true } &&
                    window.FindName("AreaEvidencePanel") is FrameworkElement { IsVisible: false },
                    "Returning to Overview lands on the scored map.");
                Call(window, "ShowAreaEvidence");
                Settle(window);
                Require(window.FindName("AreaCoverageChart") is FrameworkElement { IsVisible: true } &&
                    window.FindName("AreaEvidencePanel") is FrameworkElement { IsVisible: true } &&
                    window.FindName("AreaFullReportButton") is FrameworkElement { IsVisible: true } &&
                    Logical(report).OfType<TextBlock>().Any(heading => heading.Text == "Full system scan report"),
                    "Returning to Overview shows scoped coverage and review cards with the full report available.");
                var areas = (ListBox)window.FindName("SystemAreas");
                var selectedArea = areas.ItemContainerGenerator.ContainerFromItem(areas.SelectedItem);
                areas.SelectedIndex = 11;
                Settle(window);
                areas.SelectedIndex = 0;
                Settle(window);
                var coverage = (Grid)window.FindName("AreaCoverageChart");
                // Five of the six demo checks ran; the unknown one is not counted as checked.
                Require(coverage.IsVisible && ((StackPanel)coverage.Children[0]).Children.OfType<TextBlock>().First().Text == "5" &&
                        ((TextBlock)window.FindName("AreaTitle")).Text == "Diagnostics",
                    "Returning from an unchecked area restores its scoped summary and five checks that ran.");
                Call(window, "OnOutputBack", window, new RoutedEventArgs());
                Settle(window);
                Require(window.FindName("SystemAreas") is FrameworkElement { IsVisible: true } && selectedArea is ListBoxItem { IsVisible: true } && HasDemoStatus(selectedArea),
                    "Back returns to the map, where the selected area visibly identifies the completed result as a demo.");
                if (shot.File == "01.png")
                {
                    // History opens the finished result in place: outcome, each check with its state, and the full views.
                    navigation.SelectedItem = navigation.Items.OfType<ListBoxItem>().Single(item => Equals(item.Tag, "History"));
                    Settle(window);
                    var history = (ListBox)window.FindName("SessionHistory");
                    var openRow = history.ItemContainerGenerator.ContainerFromItem(history.SelectedItem) as ListBoxItem;
                    Require(openRow?.Template.FindName("HistoryDetail", openRow) is FrameworkElement { IsVisible: true } &&
                            openRow.Template.FindName("HistoryFullReport", openRow) is FrameworkElement { IsVisible: true },
                        "History opens the finished result in place with its checks and report buttons.");
                    Capture(window, Path.Combine(output, "workspace-history-open.png"), shot.PixelScale);
                    navigation.SelectedItem = navigation.Items.OfType<ListBoxItem>().Single(item => Equals(item.Tag, "Overview"));
                    Settle(window);
                }
            }
            if (shot.Area is int area)
            {
                navigation.SelectedItem = navigation.Items.OfType<ListBoxItem>().Single(item => Equals(item.Tag, "Overview"));
                ((ListBox)window.FindName("SystemAreas")).SelectedIndex = area;
                Settle(window);
                Require(window.FindName("AreaMetricChart") is StackPanel { IsVisible: true, Children.Count: > 0 },
                    "The area shot shows measured metric bars.");
            }
            if (shot.Raw) Call(window, "ShowRawOutput");
            if (shot.OutputHidden) Call(window, "SetOutputOpen", false);
            if (shot.Log)
            {
                Call(window, "OnToggleActivity", window, new RoutedEventArgs());
                Settle(window);
                ((TextBox)window.FindName("ActivityLog")).ScrollToEnd();
            }
            if (shot.Shortcuts)
            {
                Call(window, "OnShortcuts", window, new RoutedEventArgs());
                // The overlay fades in on the animation clock, which a blocked capture thread never
                // ticks; land the fade so the still shows the card, not an empty frame.
                var overlay = (UIElement)window.FindName("ShortcutsOverlay");
                overlay.BeginAnimation(UIElement.OpacityProperty, null);
                overlay.Opacity = 1;
                Require(overlay.Visibility == Visibility.Visible, "The shortcuts shot shows the F1 overlay.");
            }
            // These two draw their artwork a moment after the window.
            if (shot.Theme is KillerBench.Services.Theme.Exposure or KillerBench.Services.Theme.TrashPolka) Wait(3000);
            Thread.Sleep(180);
            Settle(window);
            if (shot.Raw)
            {
                // A running check keeps its log at the end. The picture shows it from the first line.
                raw.ScrollToHome();
                Settle(window);
            }
            if (overviewShot && window.FindName("OverviewMapActions") is FrameworkElement { IsVisible: true } actions && window.FindName("OverviewScroll") is ScrollViewer page)
            {
                double end = actions.TransformToAncestor(page).TransformBounds(new Rect(actions.RenderSize)).Right;
                Require(end <= page.Padding.Left + page.ViewportWidth + 1, $"{shot.File}: Home's buttons are inside the page. They end at {end:0} of {page.Padding.Left + page.ViewportWidth:0}.");
            }
            // A heading with its stroke is whole or not there at all, also where the page fades out at its foot.
            foreach (var heading in FilePickerNameChecks.Descendants(window).OfType<TextBlock>().Where(text => text.IsVisible && KillerFamily.Theming.Marker.GetEnabled(text)))
            {
                DependencyObject? above = heading;
                while (above is not null and not ScrollViewer) above = VisualTreeHelper.GetParent(above);
                if (above is not ScrollViewer list || shot.Shortcuts || !char.IsDigit(Path.GetFileName(shot.File)[0])) continue;
                Rect at = heading.TransformToAncestor(window).TransformBounds(new Rect(heading.RenderSize));
                double foot = list.TransformToAncestor(window).TransformBounds(new Rect(list.RenderSize)).Bottom;
                if (at.Top - 8 * shot.Scale < foot && at.Bottom + 12 * shot.Scale > foot)
                    cutHeadings.Add($"{shot.File}: \"{heading.Text}\" is cut off at the foot. The window has to be {foot - at.Top + 8 * shot.Scale:0} lower or {at.Bottom + 12 * shot.Scale - foot:0} higher.");
            }
            Require(Math.Abs(window.ActualWidth - shot.Width) < 0.5 && Math.Abs(window.ActualHeight - shot.Height) < 0.5,
                "Screenshot window matches its requested size, was " + window.ActualWidth + "x" + window.ActualHeight);
            var categories = (FrameworkElement)window.FindName("LeftPanel");
            var overview = (FrameworkElement)window.FindName("OverviewPage");
            var tools = (FrameworkElement)window.FindName("ConsoleBank");
            var outputPane = (FrameworkElement)window.FindName("TerminalPanel");
            var details = (FrameworkElement)window.FindName("AreaEvidencePanel");
            // One pane beside the sidebar: the map, an area's swapped-in details, or a tool's controls or output, never two side by side.
            Require(categories.IsVisible && categories.ActualWidth > 0 &&
                    (shot.Area is not null ? details.IsVisible && !overview.IsVisible && !tools.IsVisible
                  : overviewShot && shot.Raw ? outputPane.IsVisible && !overview.IsVisible && !tools.IsVisible
                  : overviewShot ? overview.IsVisible && !outputPane.IsVisible && !tools.IsVisible
                  : !overview.IsVisible && (tools.IsVisible != outputPane.IsVisible)),
                "Screenshot shows the selected " + destination + " workspace.");
            var card = shot.Card is null ? null : OpenCard(window, shot.Card, new Point(shot.CardX, shot.CardY));
            Capture(window, Path.Combine(output, shot.File), shot.PixelScale, card);
            if (card is not null) card.IsOpen = false;
            Console.WriteLine(shot.File + ": " + shot.Width + "x" + shot.Height + ", zoom " + shot.Scale + ", pixel scale " + shot.PixelScale +
                (shot.Card is null ? "" : ", card open over " + shot.Card));
        }
        finally
        {
            if (grainToggled) Call(window, "ToggleFilmGrain");
            window.Close();
        }
    }

    /// <summary>Opens the card a right-click brings up at a point on the sidebar, or in the raw output's Find box after
    /// a word was typed there.</summary>
    private static ContextMenu OpenCard(KillerBench.Shell.MainWindow window, string name, Point at)
    {
        var over = (FrameworkElement)window.FindName(name);
        if (over is TextBox box)
        {
            box.SelectedText = "update";
            box.Select(box.Text.Length, 0);
            box.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, Environment.TickCount,
                System.Windows.Input.MouseButton.Right) { RoutedEvent = UIElement.PreviewMouseRightButtonDownEvent });
            // WPF raises this one as a menu is about to open and keeps its constructor to itself. It fills the card.
            box.RaiseEvent((ContextMenuEventArgs)Activator.CreateInstance(typeof(ContextMenuEventArgs), Private, null, [box, true], null)!);
        }
        var card = over.ContextMenu;
        card.ApplyTemplate();
        card.PlacementTarget = over;
        card.Placement = System.Windows.Controls.Primitives.PlacementMode.RelativePoint;
        // The style's own offsets take off the room the card keeps for its shadow.
        card.HorizontalOffset += at.X;
        card.VerticalOffset += at.Y;
        card.IsOpen = true;
        // The card and the popup around it both fade in, so the window runs until they have.
        Wait(900);
        Settle(window);
        for (DependencyObject? part = (DependencyObject)card.Template.FindName("MenuRoot", card); part is UIElement shown; part = VisualTreeHelper.GetParent(part))
            Require(shown.IsVisible && shown.Opacity == 1, "The card over " + name + " is fully open, not at " + shown.Opacity.ToString("0.##") + ".");
        return card;
    }

    private static bool HasDemoStatus(DependencyObject element)
    {
        if (element is TextBlock { IsVisible: true } text &&
            (text.Text.Contains("synthetic", StringComparison.OrdinalIgnoreCase) ||
             text.Text.Contains("demo", StringComparison.OrdinalIgnoreCase))) return true;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
            if (HasDemoStatus(VisualTreeHelper.GetChild(element, i))) return true;
        return false;
    }

    private static void Wait(int milliseconds)
    {
        var frame = new System.Windows.Threading.DispatcherFrame();
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        System.Windows.Threading.Dispatcher.PushFrame(frame);
    }

    private static void Settle(Window window)
    {
        for (int i = 0; i < 3; i++)
        {
            window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            window.UpdateLayout();
        }
    }

    private static void Capture(FrameworkElement visual, string path, double pixelScale, ContextMenu? card = null)
    {
        visual.UpdateLayout();
        var bitmap = Render(visual);
        if (card is not null)
        {
            // An open card is a window of its own, so it is drawn over this one at the place it has on screen.
            var popup = (FrameworkElement)(PresentationSource.FromVisual(card)?.RootVisual ?? throw new InvalidOperationException("The card is not open."));
            Point at = visual.PointFromScreen(popup.PointToScreen(new Point()));
            Require(at.X >= 0 && at.Y >= 0 && at.X + popup.ActualWidth <= visual.ActualWidth && at.Y + popup.ActualHeight <= visual.ActualHeight,
                $"The open card stays inside the picture: {at.X:0},{at.Y:0}, {popup.ActualWidth:0}x{popup.ActualHeight:0} in {visual.ActualWidth:0}x{visual.ActualHeight:0}.");
            var image = Render(popup);
            var over = new DrawingVisual();
            using (var draw = over.RenderOpen())
                draw.DrawImage(image, new Rect(Math.Round(at.X), Math.Round(at.Y), image.PixelWidth / pixelScale, image.PixelHeight / pixelScale));
            bitmap.Render(over);
        }
        RenderTargetBitmap Render(FrameworkElement source)
        {
            var target = new RenderTargetBitmap((int)Math.Ceiling(source.ActualWidth * pixelScale),
                (int)Math.Ceiling(source.ActualHeight * pixelScale), 96 * pixelScale, 96 * pixelScale, PixelFormats.Pbgra32);
            target.Render(source);
            return target;
        }
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
