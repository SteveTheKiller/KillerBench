using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using KillerBench.Services;

/// <summary>
/// The theme and language pickers open in the page beside the sidebar: eight pixels in from its edge, with their foot
/// eight pixels above the foot of what stands beside the sidebar's buttons, which is the page, the output that swaps in
/// over it, or the activity log under either. A picker taller than that rises, and stops eight pixels inside the
/// window's top. In a right-to-left window the same place is measured from the other side.
/// </summary>
internal static class RailMenuGeometryChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly string[] Pickers = ["ThemeButton", "LangButton"];

    /// <summary>Its own window, in English and then in Arabic. With KILLERBENCH_SCREENSHOT_OUTPUT set it also draws both
    /// pickers open, at 100% and 125%, in each language.</summary>
    internal static int Run()
    {
        IsolatedDesktop.Verify();
        var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(application.Dispatcher));
        foreach (string resource in new[] { "Themes/Dark.xaml", "Controls/Controls.xaml", "Themes/Instrument.xaml", "Strings/en-US.xaml" })
            application.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/KillerBench;component/" + resource, UriKind.Relative) });
        ThemeManager.GetSetting = _ => null;
        ThemeManager.SetSetting = (_, _) => { };
        ThemeManager.Initialize();
        ThemeManager.Apply(Theme.Dark);
        LayoutDirection.Install();
        string? output = Environment.GetEnvironmentVariable("KILLERBENCH_SCREENSHOT_OUTPUT");
        var window = new KillerBench.Shell.MainWindow
        {
            ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual,
            Left = SystemParameters.VirtualScreenLeft + 8, Top = SystemParameters.VirtualScreenTop + 8, Width = 1100, Height = 760
        };
        try
        {
            window.Show();
            Settle(window);
            foreach (var (locale, code) in new[] { (Locale.EnUS, "en"), (Locale.Ar, "ar") })
            {
                LocaleManager.Apply(locale);
                Call(window, "RefreshLanguage");   // as a pick in the language menu does
                Settle(window);
                if ((window.FlowDirection == FlowDirection.RightToLeft) != (locale == Locale.Ar))
                    throw new Exception(code + " does not turn the window to its reading side.");
                if (output is not null) Draw(window, code, output);
                Run(window);
            }
        }
        finally { window.Close(); application.Shutdown(); }
        return 0;
    }

    /// <summary>A window that is already open, whatever its page and language.</summary>
    internal static void Run(KillerBench.Shell.MainWindow window)
    {
        double originalLeft = window.Left, originalTop = window.Top;
        bool outputOpen = Shown(window, "TerminalPanel"), logOpen = Shown(window, "ActivityPanel");
        int selected = 0;
        try
        {
            foreach (double factor in new[] { .7, 1d, 1.25, 1.5, 2.5 })
            {
                Call(window, "ApplyAppScale", factor);
                foreach (bool screenEdge in new[] { false, true })
                {
                    window.Left = screenEdge ? SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - window.ActualWidth - 8
                        : SystemParameters.VirtualScreenLeft + 8;
                    // A desktop of several monitors isn't a rectangle, so the last one at this height can end before the desktop does.
                    if (screenEdge) window.Left = WorkArea(new WindowInteropHelper(window).Handle).Right / VisualTreeHelper.GetDpi(window).DpiScaleX - window.ActualWidth - 8;
                    foreach (var (output, log, view) in new[] { (false, false, "the page"), (true, false, "the output"), (false, true, "the page over the log"), (true, true, "the output over the log") })
                    {
                        Show(window, output, log);
                        Inset(window, $"{view} at {factor:P0}");
                        foreach (string name in Pickers)
                        {
                            var menu = Open(window, name);
                            try { Place(window, menu, $"{name} over {view} at {factor:P0}"); selected++; }
                            finally { menu.IsOpen = false; }
                        }
                    }
                }
            }
            Console.WriteLine($"PASS: {selected} rendered bottom-rail menu scale cases and independent misplaced-menu controls, {window.FlowDirection}.");
        }
        finally
        {
            Call(window, "ApplyAppScale", 1d);
            Show(window, outputOpen, logOpen);
            window.Left = originalLeft;
            window.Top = originalTop;
        }
    }

    private static void Place(Window window, ContextMenu menu, string name)
    {
        bool mirrored = window.FlowDirection == FlowDirection.RightToLeft;
        var card = Card(menu);
        double pixel = VisualTreeHelper.GetDpi(window).DpiScaleX;
        Rect visible = OnScreen(card), side = OnScreen((FrameworkElement)window.FindName("LeftPanel"));
        // The place is worked out from what is on screen beside the sidebar, never from the element the app hands to FlyoutPlacement.
        Rect page = Beside(window);
        Rect work = WorkArea(((HwndSource)PresentationSource.FromVisual(menu)).Handle);
        double menuScale = visible.Width / card.ActualWidth;
        // Windows keeps the popup, its shadow's room included, on the monitor. The room is wider on neither side.
        double lowest = work.Left + card.Margin.Left * menuScale, highest = work.Right - visible.Width - card.Margin.Right * menuScale;
        double expectedLeft = Math.Clamp(mirrored ? page.Right - 8 * pixel - visible.Width : page.Left + 8 * pixel, lowest, Math.Max(lowest, highest));
        // The foot sits in the corner, and a menu taller than the page rises past its top, stopping 8px inside the window's top.
        double windowTop = OnScreen((FrameworkElement)window.Content).Top + 8 * pixel;
        double expectedTop = Math.Clamp(Math.Max(windowTop, page.Bottom - 8 * pixel - visible.Height), work.Top + card.Margin.Top * menuScale,
            Math.Max(work.Top + card.Margin.Top * menuScale, work.Bottom - visible.Height - card.Margin.Bottom * menuScale));
        // Compare rendered coordinates independently of the placement callback.
        bool InCorner(Rect bounds) => Math.Abs(bounds.Left - expectedLeft) <= 2 && Math.Abs(bounds.Top - expectedTop) <= 2;
        if (!menu.IsOpen || menu.Placement != PlacementMode.Custom) throw new Exception(name + " does not open with the family placement.");
        if (!InCorner(visible))
        {
            Rect covered = Rect.Intersect(visible, side);
            throw new Exception($"{name} missed the page's corner beside the sidebar{(covered.IsEmpty || covered.Width <= 2 ? "" : $" and covers {covered.Width:0} pixels of the sidebar")}: " +
                $"card {visible}; expected left {expectedLeft:0.#}, top {expectedTop:0.#}; page {page}; sidebar {side}.");
        }
        var misplaced = visible;
        misplaced.Offset(20 * pixel, 0);
        if (InCorner(misplaced)) throw new Exception("Misplaced rail menu passed the geometry detector.");
        if (visible.Left < work.Left - 2 || visible.Right > work.Right + 2 || visible.Top < work.Top - 2 || visible.Bottom > work.Bottom + 2)
            throw new Exception($"{name} escaped its screen work area: {visible}; screen {work}.");
    }

    // The page keeps eight pixels to the window's far side, with the sidebar at full width and with icons only.
    private static void Inset(Window window, string view)
    {
        double pixel = VisualTreeHelper.GetDpi(window).DpiScaleX;
        Rect room = OnScreen((FrameworkElement)window.FindName("ZoomViewport")), page = Beside(window);
        double inset = (window.FlowDirection == FlowDirection.RightToLeft ? page.Left - room.Left : room.Right - page.Right) / pixel;
        if (Math.Abs(inset - 8) > 1.51) throw new Exception($"{view} ends {inset:0.#} pixels from the window's far side instead of 8.");
    }

    // The one page or output that is showing, with the activity log under it while that is open.
    private static Rect Beside(Window window)
    {
        Rect page = Rect.Empty;
        foreach (string name in new[] { "OverviewPage", "HistoryPage", "ToolCard", "TerminalPanel", "ActivityPanel" })
            if (window.FindName(name) is FrameworkElement { IsVisible: true, ActualWidth: > 0 } shown) page.Union(OnScreen(shown));
        return page.IsEmpty ? throw new Exception("No page is showing beside the sidebar.") : page;
    }

    private static Rect OnScreen(FrameworkElement element) =>
        new(element.PointToScreen(new Point()), element.PointToScreen(new Point(element.ActualWidth, element.ActualHeight)));

    private static FrameworkElement Card(ContextMenu menu) => (FrameworkElement)VisualTreeHelper.GetChild(VisualTreeHelper.GetChild(menu, 0), 0);

    private static ContextMenu Open(Window window, string name)
    {
        var button = (Button)window.FindName(name);
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        button.ContextMenu!.UpdateLayout();
        return button.ContextMenu;
    }

    private static bool Shown(Window window, string name) => ((FrameworkElement)window.FindName(name)).Visibility == Visibility.Visible;

    private static void Show(Window window, bool output, bool log)
    {
        if (Shown(window, "TerminalPanel") != output) Call(window, "SetOutputOpen", output);
        if (Shown(window, "ActivityPanel") != log) Call(window, "OnToggleActivity", window, new RoutedEventArgs());
        // Land the slide the output and the page come in with, so both are measured where they end up.
        foreach (var sliding in new[] { (FrameworkElement)window.FindName("ContentPane"), (FrameworkElement)((Border)window.FindName("TerminalPanel")).Child })
            sliding.RenderTransform = Transform.Identity;
        Settle(window);
    }

    private static void Draw(Window window, string code, string output)
    {
        Directory.CreateDirectory(output);
        foreach (double factor in new[] { 1d, 1.25 })
        {
            Call(window, "ApplyAppScale", factor);
            Show(window, output: false, log: false);
            foreach (string name in Pickers)
            {
                var menu = Open(window, name);
                try { Capture(window, menu, Path.Combine(output, $"picker-{(name == "ThemeButton" ? "theme" : "language")}-{code}-{factor * 100:0}.png")); }
                finally { menu.IsOpen = false; }
            }
        }
        Call(window, "ApplyAppScale", 1d);
    }

    // The window and the open picker, a window of its own, each drawn at the place it has on screen. WPF draws a
    // right-to-left window in its own unmirrored frame, so those are flipped back.
    private static void Capture(Window window, ContextMenu menu, string path)
    {
        menu.BeginAnimation(UIElement.OpacityProperty, null);
        menu.Opacity = 1;
        Settle(window);
        var content = (FrameworkElement)window.Content;
        double pixel = VisualTreeHelper.GetDpi(window).DpiScaleX;
        Rect frame = OnScreen(content);
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawRectangle(window.Background, null, new Rect(0, 0, content.ActualWidth, content.ActualHeight));
            foreach (var element in new[] { content, (FrameworkElement)VisualTreeHelper.GetChild(menu, 0) })
            {
                Rect at = OnScreen(element);
                at = new Rect((at.X - frame.X) / pixel, (at.Y - frame.Y) / pixel, at.Width / pixel, at.Height / pixel);
                bool flip = element.FlowDirection == FlowDirection.RightToLeft;
                if (flip) context.PushTransform(new MatrixTransform(-1, 0, 0, 1, 2 * at.X + at.Width, 0));
                context.DrawRectangle(new VisualBrush(element) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, at);
                if (flip) context.Pop();
            }
        }
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(content.ActualWidth), (int)Math.Ceiling(content.ActualHeight), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }

    private static void Call(Window window, string name, params object?[] args) =>
        (typeof(KillerBench.Shell.MainWindow).GetMethod(name, Private) ?? throw new InvalidOperationException("Missing " + name)).Invoke(window, args);

    private static void Settle(Window window)
    {
        for (int pass = 0; pass < 3; pass++)
        {
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            window.UpdateLayout();
        }
    }

    // Of the monitor a window is on, or the nearest one, in pixels.
    private static Rect WorkArea(nint window)
    {
        var info = new MonitorInformation { Size = Marshal.SizeOf<MonitorInformation>() };
        if (!GetMonitorInfo(MonitorFromWindow(window, 2), ref info)) throw new Exception("Cannot measure the flyout work area.");
        return new Rect(info.Work.Left, info.Work.Top, info.Work.Right - info.Work.Left, info.Work.Bottom - info.Work.Top);
    }

    [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct MonitorInformation { public int Size; public NativeRect Monitor, Work; public uint Flags; }
    [DllImport("user32.dll")] private static extern nint MonitorFromWindow(nint window, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Auto)] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInformation information);
}
