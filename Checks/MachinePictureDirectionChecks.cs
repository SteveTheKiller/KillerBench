using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using KillerBench.Controls;
using KillerBench.Services;

/// <summary>
/// The PC picture on Home in a right-to-left language. The machine stands the other way around, with the tower on the left,
/// but what is written on it still reads, the shield's check mark and the refresh arrow turn the way they always do, and
/// the reliability line runs from left to right. A click where a part is drawn opens that part's area. The ring beside it
/// writes its number the way the language does, before and after a scan.
/// </summary>
internal static class MachinePictureDirectionChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private const int Width = 740, Height = 430;   // the size the picture is designed at
    private const int Fine = 3;   // pixels to a unit, so letters that land between two pixels still compare

    private static readonly Color Paper = Color.FromRgb(0xF1, 0xF1, 0xEE), Ink = Color.FromRgb(0x22, 0x22, 0x22), Lid = Color.FromRgb(0xC9, 0xC8, 0xC1),
        Silver = Color.FromRgb(0xBD, 0xBD, 0xB6), Chip = Color.FromRgb(0x15, 0x15, 0x14), Metal = Color.FromRgb(0x3E, 0x3D, 0x38),
        Blue = Color.FromRgb(0x2A, 0x6F, 0xD6), Orange = Color.FromRgb(0xD6, 0x5A, 0x2A);

    // Where each mark is in the left-to-right picture, with the color it is drawn in and the color under it.
    private static readonly (string Name, Int32Rect Place, Color Mark, Color Under)[] Marks =
    [
        ("the Windows Update title", new(30, 62, 190, 22), Ink, Paper),
        ("the Reliability title", new(30, 184, 190, 22), Ink, Paper),
        ("the Setup title", new(246, 184, 120, 22), Ink, Paper),
        ("the CPU label", new(470, 60, 70, 26), Ink, Lid),
        ("the TPM label", new(640, 164, 60, 26), Silver, Chip),
        ("the SSD label", new(662, 268, 58, 26), Silver, Metal),
        ("the PSU label", new(560, 398, 60, 18), Silver, Metal),
        ("the shield's check mark", new(387, 248, 24, 18), Colors.White, Blue),
        ("the refresh arrow", new(34, 90, 50, 50), Blue, Paper),
        ("the reliability line", new(32, 208, 190, 54), Orange, Paper),
    ];

    // The middle of each part as it is drawn in the left-to-right picture.
    private static readonly (string Id, Point Middle)[] Parts =
    [
        ("Privacy", new(218, 19)), ("Updates", new(127, 96)), ("Apps", new(329, 96)), ("Diagnostics", new(127, 214)),
        ("Onboarding", new(306, 214)), ("Security", new(399, 256)), ("Maintenance", new(677, 73)), ("Storage", new(527, 180)),
        ("BitLocker", new(670, 177)), ("Network", new(507, 282)), ("Devices", new(608, 282)), ("Repair", new(590, 381)),
    ];

    /// <summary>With KILLERBENCH_SCREENSHOT_OUTPUT set it also draws the picture both ways, and Home in English, Arabic
    /// and Hebrew at 100% and 125%, and after a scan.</summary>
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
        if (output is not null) Directory.CreateDirectory(output);
        var window = new KillerBench.Shell.MainWindow
        {
            ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual,
            Left = SystemParameters.VirtualScreenLeft + 8, Top = SystemParameters.VirtualScreenTop + 8, Width = 1100, Height = 760
        };
        try
        {
            window.Show();
            Settle(window);
            int clicks = 0;
            foreach (var (locale, code) in new[] { (Locale.EnUS, "en"), (Locale.Ar, "ar"), (Locale.HeIL, "he") })
            {
                LocaleManager.Apply(locale);
                Call(window, "RefreshLanguage");   // as a pick in the language menu does
                Settle(window);
                if ((window.FlowDirection == FlowDirection.RightToLeft) != (locale != Locale.EnUS))
                    throw new Exception(code + " does not turn the window to its reading side.");
                foreach (double factor in new[] { 1d, 1.25 })
                {
                    Call(window, "ApplyAppScale", factor);
                    Home(window);
                    if (output is not null) Capture(window, Path.Combine(output, $"home-{code}-{factor * 100:0}.png"));
                    foreach (var (id, middle) in Parts) { Click(window, id, middle, $"{code} at {factor:P0}"); clicks++; }
                }
            }
            Marked(output);
            Ring(window, output);
            Console.WriteLine($"PASS: {Marks.Length} marks on the PC picture read the right way in right-to-left languages, and {clicks} clicks on its parts open the part's own area.");
        }
        finally { window.Close(); application.Shutdown(); }
        return 0;
    }

    // Hebrew writes the percent sign to the right of the number, as English does. Arabic writes it to the left.
    private static void Ring(Window window, string? output)
    {
        var wrong = new List<string>();
        void Read(string percent, string arabic, string name)
        {
            foreach (var (locale, code, expected) in new[] { (Locale.EnUS, "en", percent), (Locale.HeIL, "he", percent), (Locale.Ar, "ar", arabic) })
            {
                LocaleManager.Apply(locale);
                Call(window, "RefreshLanguage");
                Home(window);
                if (output is not null) Capture(window, Path.Combine(output, $"ring-{name}-{code}.png"));
                string shown = RightToLeftTextChecks.Shown((TextBlock)window.FindName("OverviewPercent"));
                if (shown != expected) wrong.Add($"{code}, {name}: it reads \"{shown}\" instead of \"{expected}\"");
            }
        }
        Call(window, "ApplyAppScale", 1d);
        Read("0%", "%0", "before-scan");
        WorkflowCheck[] checks = [new("Check 1", CheckState.Clear, "Fine"), new("Check 2", CheckState.Clear, "Fine"),
            new("Check 3", CheckState.Clear, "Fine"), new("Check 4", CheckState.Unknown, "Could not be read")];
        Call(window, "RegisterWorkflowResult", new WorkflowResult(WorkflowKind.Storage, DemoWorkflow.MachineName, DateTimeOffset.UtcNow, "Incomplete", checks, [], "ring.json"), null, true);
        Read("75%", "%75", "after-scan");
        if (wrong.Count > 0) throw new Exception("The ring on Home is written the wrong way: " + string.Join("; ", wrong) + ".");
        Console.WriteLine("The ring on Home reads 0% and then 75% in English and Hebrew, and %0 and %75 in Arabic.");
    }

    /// <summary>One picture turned from left to right, to right to left, and back, as a language change does.</summary>
    internal static void Marked(string? output)
    {
        var turning = new Border { Child = new MachineMapPanel() };
        var host = new Border { FlowDirection = FlowDirection.LeftToRight, Width = Width, Height = Height, Child = turning };
        byte[] Drawn(FlowDirection direction, string name)
        {
            turning.FlowDirection = direction;
            host.Measure(new Size(Width, Height));
            host.Arrange(new Rect(0, 0, Width, Height));
            host.UpdateLayout();
            var bitmap = new RenderTargetBitmap(Width * Fine, Height * Fine, 96 * Fine, 96 * Fine, PixelFormats.Pbgra32);
            bitmap.Render(host);
            if (output is not null) Save(bitmap, Path.Combine(output, name + ".png"));
            var pixels = new byte[Width * Fine * Height * Fine * 4];
            bitmap.CopyPixels(pixels, Width * Fine * 4, 0);
            return pixels;
        }
        byte[] left = Drawn(FlowDirection.LeftToRight, "machine-ltr"), right = Drawn(FlowDirection.RightToLeft, "machine-rtl"),
            again = Drawn(FlowDirection.LeftToRight, "machine-ltr-again");
        if (!left.AsSpan().SequenceEqual(again)) throw new Exception("The PC picture is not the same again after a right-to-left language.");
        var wrong = new List<string>();
        foreach (var (name, place, mark, under) in Marks)
        {
            double[,] expected = Shape(left, place, mark, under), mirrored = Mirror(expected);
            double[,] shown = Shape(right, new Int32Rect(Width - place.X - place.Width, place.Y, place.Width, place.Height), mark, under);
            double same = Difference(shown, expected), flipped = Difference(shown, mirrored), apart = Difference(expected, mirrored);
            if (apart < .02) throw new Exception($"{name} looks the same mirrored, so this check cannot tell. Difference {apart:0.###}.");
            Console.WriteLine($"{name}: {same:0.###} from the left-to-right picture, {flipped:0.###} from its mirror image, which are {apart:0.###} apart.");
            if (same > apart / 4) wrong.Add(name);
        }
        if (wrong.Count > 0) throw new Exception("Mirrored on the PC picture in a right-to-left language: " + string.Join(", ", wrong) + ".");
    }

    // How much of each pixel the mark covers, cut down to the mark itself.
    private static double[,] Shape(byte[] pixels, Int32Rect place, Color mark, Color under)
    {
        double[] axis = [mark.B - under.B, mark.G - under.G, mark.R - under.R];
        double length = axis.Sum(part => part * part);
        int height = place.Height * Fine, width = place.Width * Fine;
        var cover = new double[height, width];
        int top = height, bottom = -1, left = width, right = -1;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int at = ((place.Y * Fine + y) * Width * Fine + place.X * Fine + x) * 4;
                double along = ((pixels[at] - under.B) * axis[0] + (pixels[at + 1] - under.G) * axis[1] + (pixels[at + 2] - under.R) * axis[2]) / length;
                cover[y, x] = Math.Clamp(along, 0, 1);
                if (cover[y, x] < .3) continue;
                top = Math.Min(top, y); bottom = Math.Max(bottom, y); left = Math.Min(left, x); right = Math.Max(right, x);
            }
        if (bottom < 0) throw new Exception($"Nothing is drawn at {place} on the PC picture.");
        var shape = new double[bottom - top + 1, right - left + 1];
        for (int y = 0; y < shape.GetLength(0); y++) for (int x = 0; x < shape.GetLength(1); x++) shape[y, x] = cover[top + y, left + x];
        return shape;
    }

    private static double[,] Mirror(double[,] shape)
    {
        int height = shape.GetLength(0), width = shape.GetLength(1);
        var mirrored = new double[height, width];
        for (int y = 0; y < height; y++) for (int x = 0; x < width; x++) mirrored[y, x] = shape[y, width - 1 - x];
        return mirrored;
    }

    // The mean difference where the two fit best, within one unit of the picture.
    private static double Difference(double[,] first, double[,] second)
    {
        int height = Math.Max(first.GetLength(0), second.GetLength(0)), width = Math.Max(first.GetLength(1), second.GetLength(1));
        double best = double.MaxValue;
        for (int down = -Fine; down <= Fine; down++)
            for (int across = -Fine; across <= Fine; across++)
            {
                double sum = 0;
                for (int y = -Fine; y < height + Fine; y++)
                    for (int x = -Fine; x < width + Fine; x++) sum += Math.Abs(At(first, y, x) - At(second, y + down, x + across));
                best = Math.Min(best, sum / (width * height));
            }
        return best;
    }

    private static double At(double[,] shape, int y, int x) =>
        y >= 0 && x >= 0 && y < shape.GetLength(0) && x < shape.GetLength(1) ? shape[y, x] : 0;

    // Presses the mouse where the part is drawn, worked out from the picture's place on screen and not from the part's own button.
    private static void Click(Window window, string id, Point middle, string view)
    {
        Home(window);
        var map = (ListBox)window.FindName("SystemAreas");
        var picture = Descendants(map).OfType<MachineMapPanel>().Single();
        double scale = picture.TowerRect.Width / 300, across = picture.TowerRect.X + (middle.X - 438) * scale, down = picture.TowerRect.Y + (middle.Y - 4) * scale;
        Point start = picture.PointToScreen(new Point()), end = picture.PointToScreen(new Point(picture.ActualWidth, picture.ActualHeight));
        double unit = Math.Abs(end.X - start.X) / picture.ActualWidth, left = Math.Min(start.X, end.X), right = Math.Max(start.X, end.X);
        var drawn = new Point(window.FlowDirection == FlowDirection.RightToLeft ? right - across * unit : left + across * unit, start.Y + down * unit);
        var content = (FrameworkElement)window.Content;
        var hit = content.InputHitTest(content.PointFromScreen(drawn)) as DependencyObject ?? throw new Exception($"Nothing takes a click on {id} in {view}.");
        var part = ItemsControl.ContainerFromElement(map, hit) as ListBoxItem ?? throw new Exception($"A click on {id} in {view} misses the picture's parts.");
        string Of(string property) => (string)part.DataContext.GetType().GetProperty(property)!.GetValue(part.DataContext)!;
        if (Of("Id") != id) throw new Exception($"A click on {id} in {view} lands on {Of("Id")}.");
        ((UIElement)hit).RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.MouseDownEvent });
        Settle(window);
        var title = (TextBlock)window.FindName("AreaTitle");
        if (!title.IsVisible || title.Text != Of("Title")) throw new Exception($"A click on {id} in {view} opens \"{title.Text}\" instead of \"{Of("Title")}\".");
    }

    private static void Home(Window window)
    {
        ((ListBox)window.FindName("SystemAreas")).SelectedItem = null;
        var navigation = (ListBox)window.FindName("WorkspaceNavigation");
        navigation.SelectedItem = null;
        navigation.SelectedItem = navigation.Items.OfType<ListBoxItem>().Single(item => Equals(item.Tag, "Overview"));
        // Land the slide the page comes in with, so the picture is measured where it ends up.
        foreach (var sliding in new[] { (FrameworkElement)window.FindName("ContentPane"), (FrameworkElement)((Border)window.FindName("TerminalPanel")).Child })
            sliding.RenderTransform = Transform.Identity;
        Settle(window);
        if (!((UIElement)window.FindName("OverviewPage")).IsVisible) throw new Exception("Home does not open.");
    }

    // WPF draws a right-to-left window in its own unmirrored frame, so it is flipped back to what is on screen.
    private static void Capture(Window window, string path)
    {
        var content = (FrameworkElement)window.Content;
        var bounds = new Rect(0, 0, content.ActualWidth, content.ActualHeight);
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawRectangle(window.Background, null, bounds);
            if (content.FlowDirection == FlowDirection.RightToLeft) context.PushTransform(new MatrixTransform(-1, 0, 0, 1, bounds.Width, 0));
            context.DrawRectangle(new VisualBrush(content) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, bounds);
        }
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(bounds.Width), (int)Math.Ceiling(bounds.Height), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        Save(bitmap, path);
    }

    private static void Save(BitmapSource bitmap, string path)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            yield return child;
            foreach (var below in Descendants(child)) yield return below;
        }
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
}
