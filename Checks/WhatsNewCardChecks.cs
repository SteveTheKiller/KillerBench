using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using KillerBench.Services;
using KillerBench.Shell;

/// <summary>
/// The What's new card's header is the title bar, as in KillerPDF: one row of the title bar's height
/// with the title bar's icon and wordmark at the same size and in the same place, the box and Got it
/// small on the right and clear of the close button, and the notes pane dropped so the gap under the
/// icon matches the gap over it. The card has no 98SE caption band, so 98SE keeps the title bar's own
/// 16px icon and plain name. Runs the real main window off screen on the isolated desktop and opens
/// the card with this version's notes. KB_WHATSNEW_SHOTS names a folder for PNG renders of the card.
/// </summary>
internal static class WhatsNewCardChecks
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly List<string> Failures = [];

    internal static int Run()
    {
        IsolatedDesktop.Verify();
        var application = new Application();
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(application.Dispatcher));
        foreach (string resource in new[] { "Themes/Black.xaml", "Controls/Controls.xaml", "Themes/Instrument.xaml", "Strings/en-US.xaml" })
            application.Resources.MergedDictionaries.Add(new ResourceDictionary
            { Source = new Uri("/KillerBench;component/" + resource, UriKind.Relative) });
        ThemeManager.Initialize();
        // The four theme switches below stay out of the real appearance settings.
        ThemeManager.SetSetting = (_, _) => { };
        string? shots = Environment.GetEnvironmentVariable("KB_WHATSNEW_SHOTS");
        if (shots is { Length: > 0 }) Directory.CreateDirectory(shots); else shots = null;
        ThemeManager.Apply(Theme.Dark);
        var window = new MainWindow
        {
            ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual,
            Left = SystemParameters.VirtualScreenLeft - 3000, Top = SystemParameters.VirtualScreenTop,
            Width = 1100, Height = 800
        };
        try
        {
            window.Show();
            Pump(700);
            string version = ReleaseNotes.Normalize(AppInfo.Version);
            var notes = ReleaseNotes.LoadEmbedded(typeof(MainWindow).Assembly, version)
                ?? throw new InvalidOperationException("No embedded notes for " + version + ".");
            typeof(MainWindow).GetMethod("ShowWhatsNew", Any)!.Invoke(window, [notes]);
            Pump(900);

            foreach (var theme in new[] { Theme.Dark, Theme.Light, Theme.TrashPolka, Theme.SE98 })
            {
                // The theme picker's own step (FamilyMenus.cs OnThemeSelected): Apply, and nothing more.
                ThemeManager.Apply(theme);
                Pump(700);
                Check(window, theme);
                Save(window, shots, "whatsnew-" + theme.ToString().ToLowerInvariant());
            }
            ThemeManager.Apply(Theme.Dark);
        }
        finally { window.Close(); application.Shutdown(); }
        if (Failures.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, Failures));
        Console.WriteLine("PASS: the What's new header is the title bar on Dark, Light, Trash Polka and 98SE, with Got it clear of the close button.");
        return 0;
    }

    private static void Check(MainWindow window, Theme theme)
    {
        var header = (FrameworkElement)window.FindName("WhatsNewHeader");
        var logo = (Panel)window.FindName("WhatsNewLogo");
        var actions = (FrameworkElement)window.FindName("WhatsNewActions");
        var notes = (FrameworkElement)window.FindName("WhatsNewNotes");
        var gotIt = (FrameworkElement)window.FindName("WhatsNewGotIt");
        var check = (FrameworkElement)window.FindName("WhatsNewShowCheck");
        var close = ((Panel)header.Parent).Children.OfType<Button>().Single();
        double bar = window.TryFindResource("TitleBarHeight") is double b ? b : 29;
        string when = theme.ToString();
        bool flat = theme == Theme.SE98;
        if (Math.Abs(header.ActualHeight - bar) > 0.5) Failures.Add($"{when}: the header is {header.ActualHeight:0.#} tall, want the title bar's {bar:0.#}.");
        if (gotIt.ActualHeight > 24.5) Failures.Add($"{when}: Got it is {gotIt.ActualHeight:0.#} tall, want KillerPDF's small button.");
        Rect h = Bounds(header, window), n = Bounds(notes, window), a = Bounds(actions, window), g = Bounds(gotIt, window), x = Bounds(close, window);
        if (a.Right > h.Right + 0.5) Failures.Add($"{when}: the buttons run past the header.");
        if (a.IntersectsWith(x)) Failures.Add($"{when}: the choice and Got it run under the close button.");
        Console.WriteLine($"{when}: header {h.Height:0.#}, Got it {g.Width:0.#}x{g.Height:0.#}, box {check.ActualHeight:0.#}, notes start {n.Top - h.Bottom:0.#} under the header, Got it ends {x.Left - g.Right:0.#} before the close button.");
        var mark = (KillerBench.Controls.AppMark)window.FindName("WhatsNewMark");
        if (mark.HasPiece)
        {
            // The icon and the name in one piece, as large as in the title bar and in the same place.
            var theirs = (FrameworkElement)window.FindName("TitleMark");
            Rect m = Bounds(mark, window), o = Bounds(theirs, window), b2 = Bounds((FrameworkElement)window.FindName("CaptionBar"), window);
            if (!mark.IsVisible || logo.IsVisible) Failures.Add($"{when}: the header shows the letters beside the piece.");
            // 98SE's title bar has a plain icon and name instead, and the piece shows outside it.
            if (flat ? Math.Abs(mark.ActualWidth - KillerBench.Controls.AppMark.Art!.Whole.Width) > 1 : Math.Abs(m.Width - o.Width) > 0.5 || Math.Abs(m.Left - h.Left - (o.Left - b2.Left)) > 0.5) Failures.Add($"{when}: the card's piece is at {m}, the title bar's at {o}.");
            if (n.Top < h.Bottom) Failures.Add($"{when}: the notes start over the header's foot.");
            return;
        }
        if (!logo.IsVisible) { Failures.Add($"{when}: the header has no logo."); return; }

        // The card's icon and wordmark (98SE: its plain name) sit where the title bar's do, measured
        // from each row's left end and middle, at the same size. 98SE's title bar is taller than the card's.
        var title = (FrameworkElement)window.FindName("CaptionBar");
        var titleLogo = (Panel)window.FindName("LogoBar");
        int word = flat ? 2 : 1;
        Rect t = Bounds(title, window);
        foreach (var (mine, theirs, name) in new[]
        {
            ((FrameworkElement)logo.Children[0], (FrameworkElement)titleLogo.Children[0], "icon"),
            ((FrameworkElement)logo.Children[word], (FrameworkElement)titleLogo.Children[word], flat ? "name" : "wordmark"),
        })
        {
            if (mine.IsVisible != theirs.IsVisible || !mine.IsVisible) { Failures.Add($"{when}: the card's {name} is not shown as the title bar's is."); continue; }
            Rect mb = Bounds(mine, window), tb = Bounds(theirs, window);
            Vector d = (mb.TopLeft - h.TopLeft) - (tb.TopLeft - t.TopLeft) + new Vector(0, (t.Height - h.Height) / 2);
            // Half of an odd height is rounded.
            if (Math.Abs(d.X) > 0.5 || Math.Abs(d.Y) > (t.Height == h.Height ? 0.5 : 1)) Failures.Add($"{when}: the card's {name} sits {d.X:0.#},{d.Y:0.#} off the title bar's.");
            if (Math.Abs(mb.Width - tb.Width) > 0.5 || Math.Abs(mb.Height - tb.Height) > 0.5)
                Failures.Add($"{when}: the card's {name} is {mb.Width:0.#}x{mb.Height:0.#}, the title bar's {tb.Width:0.#}x{tb.Height:0.#}.");
        }
        if (flat && ((TextBlock)logo.Children[2]).Foreground is SolidColorBrush ink && ink.Color == Colors.White)
            Failures.Add("98SE: the card's plain name is white on the gray face.");

        // The gap under the icon down to the notes matches the gap over it.
        Rect icon = Bounds((FrameworkElement)logo.Children[0], window);
        double over = icon.Top - h.Top, under = n.Top - icon.Bottom;
        Console.WriteLine($"{when}: {over:0.#} over the icon, {under:0.#} under it to the notes.");
        if (Math.Abs(over - under) > 1) Failures.Add($"{when}: {over:0.#} over the icon and {under:0.#} under it to the notes.");
    }

    private static Rect Bounds(FrameworkElement element, Visual root) =>
        element.TransformToAncestor(root).TransformBounds(new Rect(element.RenderSize));

    internal static void Save(MainWindow window, string? folder, string name)
    {
        if (folder == null) return;
        // The card's own frame: the header's grid sits in the card Border, inside the card Grid.
        var card = (FrameworkElement)((FrameworkElement)((FrameworkElement)window.FindName("WhatsNewHeader")).Parent).Parent;
        var root = (FrameworkElement)window.Content;
        Rect r = Bounds(card, root);
        var bitmap = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(root);
        int left = (int)Math.Max(0, r.Left - 12), top = (int)Math.Max(0, r.Top - 12);
        int width = (int)Math.Min(r.Width + 24, root.ActualWidth - left), height = (int)Math.Min(r.Height + 24, root.ActualHeight - top);
        BitmapSource crop = new CroppedBitmap(bitmap, new Int32Rect(left, top, width, height));
        // A right-to-left window flips its content as it draws it, and a capture of the content alone misses that.
        if (window.FlowDirection == FlowDirection.RightToLeft) crop = new TransformedBitmap(crop, new ScaleTransform(-1, 1));
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(crop));
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        png.Save(file);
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
