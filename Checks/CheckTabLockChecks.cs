using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using KillerBench.Controls;
using KillerBench.Engine.Workflows;
using KillerBench.Services;
using KillerBench.Shell;

/// <summary>
/// Runs the real main window on the isolated desktop: the check tabs stay locked and Stop stays reachable while
/// anything runs, the strip never loses its active tab, and Review area opens the area's own tab. It also covers the
/// portable link's signature check staying off the window's thread, the file dialog's edges and the What's new notes in
/// a right-to-left language, and the red confirm button under a Windows contrast theme.
/// </summary>
internal static class CheckTabLockChecks
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly List<string> Failures = [];

    internal static int Run()
    {
        IsolatedDesktop.Verify();
        var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(application.Dispatcher));
        foreach (string resource in new[] { "Themes/Black.xaml", "Controls/Controls.xaml", "Themes/Instrument.xaml", "Strings/en-US.xaml" })
            application.Resources.MergedDictionaries.Add(new ResourceDictionary
            { Source = new Uri("/KillerBench;component/" + resource, UriKind.Relative) });
        ThemeManager.Initialize();
        ThemeManager.SetSetting = (_, _) => { };
        ThemeManager.Apply(Theme.Dark);

        // The portable check is held open, as a blocked revocation server holds it.
        using var answer = new ManualResetEventSlim();
        var reader = typeof(MainWindow).GetProperty("ReadPortableCopy", Any);
        reader?.SetValue(null, new Func<bool>(() => { answer.Wait(TimeSpan.FromSeconds(30)); return true; }));
        var window = new MainWindow
        {
            ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual,
            Left = SystemParameters.VirtualScreenLeft - 3000, Top = SystemParameters.VirtualScreenTop, Width = 1100, Height = 800
        };
        try
        {
            window.Show();
            Pump(700);
            var badge = ((KillerFamily.Controls.FooterCorner)window.FindName("FooterCell")).PortableText;
            Expect(reader is not null, "The portable check can be held open by a check.");
            Expect(badge.Visibility != Visibility.Visible, "The window loads while the portable signature check is still waiting.");
            answer.Set();
            Pump(500);
            Expect(badge.Visibility == Visibility.Visible, "The PORTABLE link appears once the signature check answers.");

            Tabs(window);
            FileReview(window);
            Notes(window);
            DialogEdges();
            ContrastConfirm();
        }
        finally { answer.Set(); window.Close(); application.Shutdown(); }
        if (Failures.Count > 0) throw new InvalidOperationException("FAILED:" + Environment.NewLine + string.Join(Environment.NewLine, Failures));
        Console.WriteLine("PASS: check tabs lock during every run, keep an active tab and keep Stop reachable; portable, right-to-left and contrast behavior hold.");
        return 0;
    }

    private static void Tabs(MainWindow window)
    {
        var pages = (ListBox)window.FindName("WorkspaceNavigation");
        var tabs = (ListBox)window.FindName("CheckTabs");
        var stop = (Button)window.FindName("CancelButton");
        var areas = (ListBox)window.FindName("CategoryList");
        var homeAreas = (System.Windows.Controls.Primitives.Selector)window.FindName("SystemAreas");
        var list = (Panel)window.FindName("AreaMore");
        var picker = (ComboBox)window.FindName("MainWorkflow");
        pages.SelectedIndex = 1;
        Pump(300);

        tabs.SelectedIndex = 0;
        stop.IsEnabled = true;
        Expect(stop.Visibility == Visibility.Visible, "Stop shows on the area tab as soon as something is running.");
        stop.IsEnabled = false;
        Expect(stop.Visibility != Visibility.Visible, "Stop leaves the area tab when the run ends.");

        // The area's first check is the one a Home area already holds, so no change of check is raised.
        var area = areas.SelectedItem ?? areas.Items[0];
        areas.SelectedItem = area;
        var tools = ((System.Collections.IEnumerable)area.GetType().GetProperty("Tools")!.GetValue(area)!).Cast<WorkflowKind>()
            .Select(kind => WorkflowCatalog.All.Single(tool => tool.Kind == kind)).ToArray();
        Invoke(window, "OpenCheckTab", tools[0]);
        Pump(200);
        Expect(tabs.SelectedItem is CheckTab { IsArea: false }, "A check opens in its own tab.");
        var check = tabs.SelectedItem;
        tabs.SelectedItem = null;
        Pump(100);
        Expect(Equals(tabs.SelectedItem, check), "Ctrl+click on the active tab leaves it active.");

        Invoke(window, "OpenCheckTab", tools[1]);
        Pump(100);
        var second = tabs.SelectedItem;
        var close = (FrameworkElement)tabs.ItemContainerGenerator.ContainerFromItem(second);
        Find<Button>(close).Single(button => button.Name == "CheckTabClose").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Pump(100);
        Expect(!tabs.Items.Contains(second) && tabs.SelectedItem is CheckTab, "Closing the active tab does not bring it back.");

        Invoke(window, "OpenCheckTab", tools[0]);
        pages.SelectedIndex = 0;
        Pump(200);
        homeAreas.SelectedItem = area;
        Pump(200);
        Invoke(window, "OpenCheckTab", tools[0]);
        Invoke(window, "OnReviewArea", window, new RoutedEventArgs());
        Pump(200);
        Expect(tabs.SelectedItem is CheckTab { IsArea: true }, "Review area opens the area's own tab.");

        picker.IsEnabled = false;
        Expect(!list.IsEnabled, "The area's check buttons lock with the tabs.");
        picker.IsEnabled = true;
        Expect(list.IsEnabled, "The area's check buttons unlock with the tabs.");
    }

    private static void FileReview(MainWindow window)
    {
        var tabs = (ListBox)window.FindName("CheckTabs");
        ((TextBox)window.FindName("FileReviewFolder")).Text = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var run = (Task)Invoke(window, "RunFileReviewAsync", false)!;
        Expect(!run.IsCompleted, "The file review is still running when the tabs are read.");
        Expect(!tabs.IsEnabled, "Check tabs lock while a file review runs.");
        ((CancellationTokenSource?)typeof(MainWindow).GetField("readCancellation", Any)!.GetValue(window))?.Cancel();
        for (int i = 0; i < 100 && !run.IsCompleted; i++) Pump(100);
        Expect(run.IsCompleted && tabs.IsEnabled, "Check tabs unlock when the file review ends.");
    }

    private static void Notes(MainWindow window)
    {
        var before = window.FlowDirection;
        window.FlowDirection = FlowDirection.RightToLeft;
        try
        {
            string version = ReleaseNotes.Normalize(AppInfo.Version);
            Invoke(window, "ShowWhatsNew", ReleaseNotes.LoadEmbedded(typeof(MainWindow).Assembly, version)!);
            Pump(400);
            var list = (Panel)window.FindName("WhatsNewList");
            var headings = list.Children.OfType<TextBlock>().Where(text => text.FontSize < 11).ToArray();
            Expect(list.Children.OfType<Grid>().Any() && list.Children.OfType<Grid>().All(row => row.FlowDirection == FlowDirection.LeftToRight),
                "English release notes read left to right in a right-to-left language.");
            Expect(list.Children[0].GetValue(FrameworkElement.FlowDirectionProperty) is FlowDirection.LeftToRight, "The English summary reads left to right.");
            Expect(headings.Length > 0 && headings.All(text => text.FlowDirection == FlowDirection.RightToLeft), "Translated headings keep the window's direction.");
            if (Environment.GetEnvironmentVariable("KB_WHATSNEW_SHOTS") is { Length: > 0 } shots)
                WhatsNewCardChecks.Save(window, shots, "whatsnew-right-to-left");
            Invoke(window, "CloseWhatsNew");
            Pump(400);
        }
        finally { window.FlowDirection = before; }
    }

    private static void DialogEdges()
    {
        var current = ThemeManager.Current;
        try
        {
            foreach (var (theme, strength) in new[] { (Theme.Dark, 1.0), (Theme.Light, 0.4), (Theme.SE98, 0.0) })
            {
                ThemeManager.Apply(theme);
                var cue = new Border { Style = (Style)Application.Current.FindResource("ScrollBottomCue") };
                var host = new Grid { Children = { cue } };
                host.Measure(new Size(50, 50));
                Expect(cue.Opacity == strength, $"The scroll shadow's strength on {theme} is {strength}.");
            }
        }
        finally { ThemeManager.Apply(current); }
        var dialog = new FileDialog(FileDialogMode.Open)
        {
            ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual,
            Left = SystemParameters.VirtualScreenLeft - 3000, Top = SystemParameters.VirtualScreenTop, FlowDirection = FlowDirection.RightToLeft
        };
        try
        {
            dialog.Show();
            Pump(500);
            // The same conversion the mouse position goes through: a point on the left of the screen, measured on the window.
            Point left = dialog.PointFromScreen(new Point(dialog.PointToScreen(new Point(0, 0)).X + 3, dialog.PointToScreen(new Point(0, dialog.ActualHeight / 2)).Y));
            Expect(Equals(Invoke(dialog, "HitTestEdge", left), 10), "In a right-to-left language the file dialog's left edge resizes the left side.");
            Expect(Equals(Invoke(dialog, "HitTestEdge", new Point(dialog.ActualWidth - 3, dialog.ActualHeight / 2)), 11), "Its right edge resizes the right side.");
        }
        finally { dialog.Close(); }
        if (Environment.GetEnvironmentVariable("KB_WHATSNEW_SHOTS") is { Length: > 0 } shots)
        {
            SaveDialog(shots, "file-dialog-right-to-left", rightToLeft: true, height: 0);
            var theme = ThemeManager.Current;
            ThemeManager.Apply(Theme.Light);
            try { SaveDialog(shots, "file-dialog-light", rightToLeft: false, height: 330); }
            finally { ThemeManager.Apply(theme); }
        }
    }

    // The file dialog with its places and files listed: in Arabic, flipped as Windows flips the window on
    // screen, or in English at a height that makes the lists scroll.
    private static void SaveDialog(string shots, string name, bool rightToLeft, double height)
    {
        string folder = Directory.CreateTempSubdirectory("kb-dialog-").FullName;
        File.WriteAllText(Path.Combine(folder, "report (1).txt"), "one");
        File.WriteAllText(Path.Combine(folder, "تقرير (2).txt"), "two");
        for (int i = 1; i <= 40 && !rightToLeft; i++) File.WriteAllText(Path.Combine(folder, $"gypsy_jiggle_{i}.txt"), "three");
        var arabic = new ResourceDictionary { Source = new Uri("/KillerBench;component/Strings/ar.xaml", UriKind.Relative) };
        if (rightToLeft) Application.Current.Resources.MergedDictionaries.Add(arabic);
        var dialog = new FileDialog(FileDialogMode.Open)
        {
            ShowInTaskbar = false, InitialDirectory = folder, FlowDirection = rightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight
        };
        if (height > 0) { dialog.MinHeight = 0; dialog.Height = height; }
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            var root = (FrameworkElement)dialog.Content;
            var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(root);
            var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
            png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(new System.Windows.Media.Imaging.TransformedBitmap(bitmap, new ScaleTransform(rightToLeft ? -1 : 1, 1))));
            using (var file = File.Create(Path.Combine(shots, name + ".png"))) png.Save(file);
            dialog.Close();
        };
        try { timer.Start(); dialog.ShowDialog(null); }
        finally { timer.Stop(); Application.Current.Resources.MergedDictionaries.Remove(arabic); Directory.Delete(folder, true); }
    }

    private static void ContrastConfirm()
    {
        Button Painted(bool contrast)
        {
            var button = new Button { Resources = new ResourceDictionary() };
            KillerFamily.Accessibility.HighContrastResources.SetIsActive(button, contrast);
            typeof(ConfirmDialog).Assembly.GetType("KillerFamily.Theming.DangerButton", throwOnError: true)?.GetMethod("Paint", Any)?.Invoke(null, [button]);
            return button;
        }
        Expect(Painted(false).Resources.Count > 0, "A risky confirmation shows its button in red.");
        Expect(Painted(true).Resources.Count == 0, "A Windows contrast theme keeps its own button colors.");
    }

    private static void Expect(bool condition, string behavior) { if (!condition) Failures.Add(behavior); }

    private static object? Invoke(object target, string method, params object[] arguments) =>
        target.GetType().GetMethod(method, Any)!.Invoke(target, arguments);

    private static IEnumerable<T> Find<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) yield return match;
            foreach (var deeper in Find<T>(child)) yield return deeper;
        }
    }

    private static void Pump(int ms)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(ms) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }
}
