using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using KillerBench.Services;

// Renders the main window in Arabic on an isolated desktop, chosen through the real language menu,
// so a person can look at the mirrored layout. Writes PNGs only to KILLERBENCH_SCREENSHOT_OUTPUT,
// which is required, so it never writes into the landing site. No provider or repair runs.
internal static class RightToLeftScreenshotChecks
{
    internal static int Run()
    {
        IsolatedDesktop.Verify();
        string output = Environment.GetEnvironmentVariable("KILLERBENCH_SCREENSHOT_OUTPUT")
            ?? throw new InvalidOperationException("Set KILLERBENCH_SCREENSHOT_OUTPUT to a scratch folder.");
        Directory.CreateDirectory(output);
        var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(application.Dispatcher));
        foreach (string resource in new[] { "Themes/Dark.xaml", "Controls/Controls.xaml", "Themes/Instrument.xaml", "Strings/en-US.xaml" })
            application.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/KillerBench;component/" + resource, UriKind.Relative) });
        ThemeManager.GetSetting = _ => null;
        ThemeManager.SetSetting = (_, _) => { };
        ThemeManager.Initialize();
        ThemeManager.Apply(Theme.Dark);
        LayoutDirection.Install();
        var window = new KillerBench.Shell.MainWindow
        {
            ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual,
            Left = SystemParameters.VirtualScreenLeft - 2000, Top = SystemParameters.VirtualScreenTop, Width = 1440, Height = 900
        };
        try
        {
            window.Show();
            Settle(window);
            var languageButton = (Button)window.FindName("LangButton");
            languageButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var menu = languageButton.ContextMenu;
            menu.Items.OfType<StackPanel>().Single().Children.OfType<StackPanel>().SelectMany(column => column.Children.OfType<RadioButton>())
                .Single(item => Equals(item.Tag, Locale.Ar)).IsChecked = true;
            menu.IsOpen = false;
            Settle(window);
            Require(window.FlowDirection == FlowDirection.RightToLeft, "Arabic turns the window right to left");

            var navigation = (ListBox)window.FindName("WorkspaceNavigation");
            var destinations = navigation.Items.OfType<ListBoxItem>().ToDictionary(item => (string)item.Tag);
            navigation.SelectedItem = destinations["Overview"];
            Settle(window);
            Capture(window, Path.Combine(output, "ar-overview.png"));

            navigation.SelectedItem = destinations["Tools"];
            KillerBench.Shell.MainWindow.FindCardTile(window.BuildSessionSourcesCard(), "Str_Session_LoadSample")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            ((ListBox)window.FindName("CategoryList")).SelectedIndex = 0;
            Settle(window);
            Capture(window, Path.Combine(output, "ar-tools.png"));

            // The language menu must open on the window's reading side, not hang off its right edge.
            languageButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Settle(window);
            menu = languageButton.ContextMenu;
            Require(menu.IsOpen, "The language button opens its menu in Arabic");
            var card = (FrameworkElement)menu.Items[0];
            Point a = card.PointToScreen(new Point()), b = card.PointToScreen(new Point(card.ActualWidth, card.ActualHeight));
            Point w0 = window.PointToScreen(new Point()), w1 = window.PointToScreen(new Point(window.ActualWidth, window.ActualHeight));
            double cardLeft = Math.Min(a.X, b.X), cardRight = Math.Max(a.X, b.X), windowLeft = Math.Min(w0.X, w1.X), windowRight = Math.Max(w0.X, w1.X);
            Console.WriteLine($"Arabic language menu spans x {cardLeft:0}..{cardRight:0} in a window spanning x {windowLeft:0}..{windowRight:0}");
            Require(menu.FlowDirection == FlowDirection.RightToLeft, "The language menu opens right to left");
            Require(cardLeft >= windowLeft && cardRight <= windowRight, "The language menu stays inside the window");
            CaptureElement(card, Path.Combine(output, "ar-language-menu.png"));

            // The family rule (2026-12-08): a pick leaves the menu open, and a pick across reading directions turns
            // the open menu with the window and moves it beside the rail's new side.
            foreach (var (locale, code, direction) in new[]
                { (Locale.FaIR, "fa-IR", FlowDirection.RightToLeft), (Locale.Fr, "fr-FR", FlowDirection.LeftToRight), (Locale.Ar, "ar", FlowDirection.RightToLeft) })
            {
                languageButton.ContextMenu.Items.OfType<StackPanel>().Single().Children.OfType<StackPanel>().SelectMany(column => column.Children.OfType<RadioButton>())
                    .Single(item => Equals(item.Tag, locale)).IsChecked = true;
                Settle(window);
                menu = languageButton.ContextMenu;
                Require(menu.IsOpen, code + ": the language menu stays open after the pick");
                Require(window.FlowDirection == direction && menu.FlowDirection == direction, code + ": the open language menu turns with the window");
                card = (FrameworkElement)menu.Items[0];
                double middle = card.PointToScreen(new Point(card.ActualWidth / 2, 0)).X - window.PointToScreen(new Point()).X;
                Require((middle < window.ActualWidth / 2) == (direction == FlowDirection.LeftToRight), code + ": the open language menu sits on the rail's side");
                CaptureElement(card, Path.Combine(output, code + "-language-menu-after-pick.png"));
            }
            menu.IsOpen = false;

            // Hindi and Indonesian read left to right; Hindi is drawn for a look at Devanagari's vowel marks.
            foreach (var (locale, code) in new[] { (Locale.HiIN, "hi-IN"), (Locale.IdID, "id-ID") })
            {
                languageButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                menu = languageButton.ContextMenu;
                menu.Items.OfType<StackPanel>().Single().Children.OfType<StackPanel>().SelectMany(column => column.Children.OfType<RadioButton>())
                    .Single(item => Equals(item.Tag, locale)).IsChecked = true;
                menu.IsOpen = false;
                navigation.SelectedItem = destinations["Overview"];
                Settle(window);
                Require(window.FlowDirection == FlowDirection.LeftToRight, code + " keeps the window left to right");
                Capture(window, Path.Combine(output, code + "-overview.png"));
                navigation.SelectedItem = destinations["Tools"];
                ((ListBox)window.FindName("CategoryList")).SelectedIndex = 0;
                Settle(window);
                Capture(window, Path.Combine(output, code + "-tools.png"));
            }
            Console.WriteLine("PASS: Arabic overview, tools and language menu rendered right to left; Hindi and Indonesian left to right: " + output);
            return 0;
        }
        finally { window.Close(); application.Shutdown(); }
    }

    private static void Settle(Window window)
    {
        for (int i = 0; i < 3; i++)
        {
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            window.UpdateLayout();
        }
    }

    // The window's own visual is drawn in its logical (unmirrored) frame; Windows mirrors it on screen.
    // A right-to-left window is flipped back here so the image shows what the screen shows.
    private static void Capture(Window window, string path)
    {
        var content = (FrameworkElement)window.Content;
        int width = (int)Math.Ceiling(content.ActualWidth), height = (int)Math.Ceiling(content.ActualHeight);
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            if (window.FlowDirection == FlowDirection.RightToLeft) context.PushTransform(new MatrixTransform(-1, 0, 0, 1, width, 0));
            // The rail has no fill of its own; it shows the window's background, which the content visual leaves out.
            context.DrawRectangle(window.Background, null, new Rect(0, 0, width, height));
            context.DrawRectangle(new VisualBrush(content) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top },
                null, new Rect(0, 0, width, height));
        }
        Save(visual, width, height, path);
    }

    private static void CaptureElement(FrameworkElement element, string path)
    {
        int width = (int)Math.Ceiling(element.ActualWidth), height = (int)Math.Ceiling(element.ActualHeight);
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            if (element.FlowDirection == FlowDirection.RightToLeft) context.PushTransform(new MatrixTransform(-1, 0, 0, 1, width, 0));
            context.DrawRectangle(new VisualBrush(element) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top },
                null, new Rect(0, 0, width, height));
        }
        Save(visual, width, height, path);
    }

    private static void Save(Visual visual, int width, int height, string path)
    {
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }

    private static void Require(bool condition, string message)
    { if (!condition) throw new InvalidOperationException(message); }
}
