using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using KillerBench.Controls;
using KillerBench.Services;

internal static class FilePickerListingChecks
{
    public static int Run()
    {
        var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/KillerBench;component/Themes/Dark.xaml", UriKind.Relative) });
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/KillerBench;component/Controls/Controls.xaml", UriKind.Relative) });
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/KillerBench;component/Strings/en-US.xaml", UriKind.Relative) });
        ThemeManager.GetSetting = _ => null;
        ThemeManager.SetSetting = (_, _) => { };
        ThemeManager.Apply(Theme.Dark);
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        string root = Path.Combine(Path.GetTempPath(), "KillerBenchPickerNoWindow-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var picker = new FileDialog();
        int pulses = 0;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(10) };
        timer.Tick += (_, _) => pulses++;
        try
        {
            NoPresentation(picker);
            picker.DirectoryListingReader = (_, _, token) =>
            {
                entered.Set(); release.Wait(TimeSpan.FromSeconds(5));
                return new PickerListingResult([new PickerEntry("old.txt", Path.Combine(root, "old.txt"), false, 1, DateTime.MinValue)], true, true);
            };
            timer.Start();
            var old = picker.NavigateDirectoryAsync(root);
            Pump(() => entered.IsSet && pulses > 0);
            if (old.IsCompleted || !picker.IsDirectoryListingBusy || ((Button)picker.FindName("AcceptButton")).IsEnabled)
                throw new Exception("S008 slow listing blocked the dispatcher or allowed premature acceptance.");
            picker.DirectoryListingReader = (_, _, _) => new PickerListingResult(
                Enumerable.Range(0, 513).Select(index => new PickerEntry(index + ".txt", Path.Combine(root, index + ".txt"), false, index, DateTime.MinValue)).ToArray(), true, true);
            var current = picker.NavigateDirectoryAsync(root);
            Pump(() => current.IsCompleted);
            current.GetAwaiter().GetResult();
            release.Set(); Pump(() => old.IsCompleted);
            if (!picker.IsDirectoryListingAvailable || !picker.IsDirectoryListingComplete || picker.Entries.Count != 513 || picker.Entries.Any(row => row.Name == "old.txt"))
                throw new Exception("S008 current navigation did not replace a canceled generation.");
            NoPresentation(picker);
            using var closeEntered = new ManualResetEventSlim();
            using var closeRelease = new ManualResetEventSlim();
            picker.DirectoryListingReader = (_, _, _) => { closeEntered.Set(); closeRelease.Wait(TimeSpan.FromSeconds(5)); return new PickerListingResult([], true, true); };
            var closing = picker.NavigateDirectoryAsync(root);
            Pump(() => closeEntered.IsSet);
            picker.Close(); closeRelease.Set(); Pump(() => closing.IsCompleted);
            if (picker.IsDirectoryListingBusy || picker.Entries.Count != 0) throw new Exception("S008 closed dialog received stale publication.");
            NoPresentation(picker);
            var hung = FileDialog.OnStaWorker(() => { Thread.Sleep(Timeout.Infinite); return 0; }, TimeSpan.FromMilliseconds(50));
            Pump(() => hung.IsCompleted);
            if (hung.Exception?.InnerException is not TimeoutException) throw new Exception("A hung picker probe was not abandoned at its timeout.");
            Console.WriteLine("PASS S008: real picker public navigation stays responsive, rejects stale and closed publications, and completes 513 rows without showing a window.");
            var failures = new[] { PictureShowsThumbnail(root), OnlineOnlyPictureIsNotRead(root), PhotoStandsUpright(root), PicturesAreSharp(root), KillerIconsUntilTurnedOff(root), LongNamesFitTheirRows(app, root), IconNamesFitTheirTiles(root), FilePickerNameChecks.Run(), CutOffTitleReadsItsOwnWay(), RightToLeftTextChecks.Run() }.OfType<string>().ToArray();
            if (failures.Length > 0) throw new Exception(string.Join(Environment.NewLine, failures));
            Console.WriteLine("PASS: a picture shows its thumbnail, sharp and the right way up, without downloading an online-only one, files and folders have the Killer icons until they are turned off, long names fit their rows and icon tiles in both directions, and a cut-off title reads its own way.");
        }
        finally { timer.Stop(); release.Set(); if (!picker.IsDirectoryListingBusy) picker.Close(); Directory.Delete(root, true); }
        return 0;
    }

    private static string? PictureShowsThumbnail(string root)
    {
        string file = Path.Combine(root, "red.png");
        SaveRedSquare(file);
        if (Shown(file) is not { } icon) return "The picture has no icon.";
        return Pixel(icon, icon.PixelWidth / 2, icon.PixelHeight / 2) is [0, 0, 255, 255] ? null : "A picture must show its own thumbnail, not the file type's icon.";
    }

    // Opening a file that OneDrive keeps online downloads it.
    private static string? OnlineOnlyPictureIsNotRead(string root)
    {
        string file = Path.Combine(root, "online.png");
        SaveRedSquare(file);
        File.SetAttributes(file, File.GetAttributes(file) | FileAttributes.Offline);
        if (ShellIcons.Thumbnail(file, 96) is not null) return "An online-only picture must not be read, since that downloads it.";
        // OneDrive marks its files with the two recall attributes, which ordinary code cannot set. The last two are a plain and a pinned file.
        foreach (var (bits, online) in new[] { (0x40000, true), (0x400000, true), (0x20, false), (0x80000, false) })
            if (ShellIcons.IsOnlineOnly((FileAttributes)bits) != online) return $"A picture with attribute 0x{bits:X} must {(online ? "" : "not ")}count as online-only.";
        // Downloading it leaves its time and size as they were.
        File.SetAttributes(file, FileAttributes.Normal);
        return ShellIcons.Thumbnail(file, 96) is not null ? null : "An online-only picture must get its thumbnail once it is downloaded.";
    }

    // A phone stores a portrait photo on its side, red half left, with a tag that says to turn it clockwise.
    private static string? PhotoStandsUpright(string root)
    {
        string file = Path.Combine(root, "portrait.jpg");
        SavePhoto(file, 6);
        if (Shown(file) is not { } icon) return "The portrait photo has no icon.";
        if (icon.PixelWidth >= icon.PixelHeight) return $"A portrait photo must stand upright, not lie {icon.PixelWidth} by {icon.PixelHeight}.";
        byte[] top = Pixel(icon, icon.PixelWidth / 2, icon.PixelHeight / 8), bottom = Pixel(icon, icon.PixelWidth / 2, icon.PixelHeight * 7 / 8);
        return top[2] > 200 && top[0] < 60 && bottom[0] > 200 && bottom[2] < 60 ? null : "A portrait photo must be turned clockwise, not the other way.";
    }

    // 32 units are 96 pixels at 300% scaling. A picture smaller than that keeps its size: made larger, it is only soft.
    private static string? PicturesAreSharp(string root)
    {
        string large = Path.Combine(root, "large.jpg"), small = Path.Combine(root, "small.png");
        SavePhoto(large, 1);
        SaveRedSquare(small);
        var (wide, own) = (Shown(large)?.PixelWidth, Shown(small)?.PixelWidth);
        return (wide, own) == (96, 64) ? null : $"The picker must show a 400 pixel photo 96 wide and a 64 pixel picture 64 wide, not {wide} and {own}.";
    }

    // A picture that is missing from the app would show as Windows' own icon, without an error.
    private static string? KillerIconsUntilTurnedOff(string root)
    {
        (string Path, bool IsFolder, string Icon)[] shown = [(root, true, "folder_icon"), (Path.Combine(root, "report.html"), false, "html_document_icon"), (Path.Combine(root, "drivers.zip"), false, "archive_document_icon")];
        string? Icon((string Path, bool IsFolder, string) one, bool large) =>
            (large ? ShellIcons.Large(one.Path, one.IsFolder) : ShellIcons.Small(one.Path, one.IsFolder)) is { } icon ? PixelArt.NameOf(icon) ?? "Windows' own" : "nothing";
        try
        {
            foreach (var theme in new[] { Theme.Dark, Theme.SE98 })
            {
                ThemeManager.Apply(theme);
                foreach (bool on in new[] { true, false, true })
                {
                    KillerIcons.Set(on);
                    foreach (var one in shown)
                        foreach (bool large in new[] { false, true })
                        {
                            string expected = !on ? "Windows' own" : theme == Theme.SE98 ? "98/" + one.Icon : one.Icon;
                            if (Icon(one, large) is var icon && icon != expected) return $"With the Killer icons {(on ? "on" : "off")} in {theme}, {Path.GetFileName(one.Path)} must show {expected}, not {icon}.";
                        }
                }
            }
            return null;
        }
        finally { KillerIcons.Set(true); ThemeManager.Apply(Theme.Dark); }
    }

    /// <summary>The icon the picker's row shows for a picture, once the row has loaded it.</summary>
    private static BitmapSource? Shown(string file)
    {
        bool prior = PickerEntry.ShowThumbnails;
        try
        {
            PickerEntry.ShowThumbnails = true;
            bool settled = false;
            var entry = new PickerEntry(Path.GetFileName(file), file, false, new FileInfo(file).Length, File.GetLastWriteTime(file));
            entry.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(PickerEntry.IconLarge)) settled = true; };
            _ = entry.IconLarge;
            Pump(() => settled);
            return entry.IconLarge as BitmapSource;
        }
        finally { PickerEntry.ShowThumbnails = prior; }
    }

    private static byte[] Pixel(BitmapSource image, int x, int y)
    {
        var pixel = new byte[4];
        new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0).CopyPixels(new Int32Rect(x, y, 1, 1), pixel, 4, 0);
        return pixel;
    }

    private static void SaveRedSquare(string file)
    {
        var red = Enumerable.Repeat(new byte[] { 0, 0, 255, 255 }, 64 * 64).SelectMany(pixel => pixel).ToArray();
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(64, 64, 96, 96, PixelFormats.Bgra32, null, red, 64 * 4)));
        using var output = File.Create(file);
        encoder.Save(output);
    }

    /// <summary>A 400 by 200 photo as stored, its left half red and its right half blue, with a camera's orientation tag.</summary>
    private static void SavePhoto(string file, ushort orientation)
    {
        const int width = 400, height = 200;
        var pixels = new byte[width * height * 3];
        for (int i = 0; i < width * height; i++) pixels[i * 3 + (i % width < width / 2 ? 2 : 0)] = 255;
        var tags = new BitmapMetadata("jpg");
        tags.SetQuery("/app1/ifd/{ushort=274}", orientation);
        var encoder = new JpegBitmapEncoder { QualityLevel = 100 };
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr24, null, pixels, width * 3), null, tags, null));
        using var output = File.Create(file);
        encoder.Save(output);
    }

    private static string? LongNamesFitTheirRows(Application app, string root)
    {
        string name = string.Concat(Enumerable.Repeat("Quarterly diagnostic evidence ", 8)) + ".txt";
        foreach (string key in new[] { "RowTemplate", "DetailsTemplate" })
            foreach (var direction in new[] { FlowDirection.LeftToRight, FlowDirection.RightToLeft })
            {
                var row = (FrameworkElement)((DataTemplate)app.FindResource(key)).LoadContent();
                row.DataContext = new PickerEntry(name, Path.Combine(root, name), false, 1, DateTime.MinValue);
                var host = new Border { Width = 640, Height = 40, FlowDirection = direction, Child = row };
                Arrange(host, 640, 40);
                var text = Descendants(row).OfType<TextBlock>().First(block => block.Text.Contains("Quarterly", StringComparison.Ordinal));
                var area = (FrameworkElement)VisualTreeHelper.GetParent(text);
                // A panel that overflows reports its overflowing size, so the room is the width it was given.
                double room = double.IsNaN(area.Width) ? LayoutInformation.GetLayoutSlot(area).Width : area.Width;
                if (text.ActualWidth > room)
                    return $"{key}, {direction}: a long name must fit the {room:0} its row gives it, not draw {text.ActualWidth:0} wide and be cut off.";
            }
        return null;
    }

    // The real dialog's icon view, laid out without a window. A tile's name may use the room inside its row's
    // padding and no more, a name that needs two lines gets two, and a tile ends under its own name.
    private static string? IconNamesFitTheirTiles(string root)
    {
        const double inset = 10;   // PickerRow's padding and margin at each side
        string[] names = ["CBS.log", "Error code.png", "Quarterly diagnostic evidence from the second attempt.txt", "Quarterlydiagnosticevidencefromthesecondattempt.txt"];
        var faults = new List<string>();
        var picker = new FileDialog();
        try
        {
            picker.DirectoryListingReader = (_, _, _) => new PickerListingResult(
                names.Select(name => new PickerEntry(name, Path.Combine(root, name), false, 1, DateTime.MinValue)).ToArray(), true, true);
            var listing = picker.NavigateDirectoryAsync(root);
            Pump(() => listing.IsCompleted);
            ((Button)picker.FindName("ViewIconsBtn")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            var list = (ListBox)picker.FindName("FileList");
            list.ItemsSource = picker.Entries;   // the dialog does this as it opens
            var content = (FrameworkElement)picker.Content;
            foreach (var direction in new[] { FlowDirection.LeftToRight, FlowDirection.RightToLeft })
            {
                content.FlowDirection = direction;
                Arrange(content, 720, 520);
                var tiles = Descendants(list).OfType<ListBoxItem>().ToArray();
                if (tiles.Length != names.Length) return $"The icon view laid out {tiles.Length} of {names.Length} tiles.";
                double line = Caption(tiles.Single(tile => ((PickerEntry)tile.DataContext).Name == "CBS.log")).ActualHeight;
                foreach (var tile in tiles)
                {
                    string name = ((PickerEntry)tile.DataContext).Name;
                    var text = Caption(tile);
                    Rect drawn = text.TransformToAncestor(tile).TransformBounds(new Rect(text.RenderSize));
                    if (drawn.Left < inset - 0.5 || drawn.Right > tile.ActualWidth - inset + 0.5)
                        faults.Add($"{direction}: \"{name}\" draws from {drawn.Left:0.#} to {drawn.Right:0.#} in a {tile.ActualWidth:0} wide tile and is cut off.");
                    if (name != "CBS.log" && text.ActualHeight < line * 1.9)
                        faults.Add($"{direction}: \"{name}\" must use two lines, not {text.ActualHeight / line:0.#}.");
                    if (Math.Abs(tile.ActualHeight - drawn.Bottom - 6) > 1)
                        faults.Add($"{direction}: the tile of \"{name}\" must end under its name, not {tile.ActualHeight - drawn.Bottom:0.#} below it.");
                }
            }
            return faults.Count == 0 ? null : "Icon view:\n" + string.Join("\n", faults);
        }
        finally { picker.Close(); }

        static TextBlock Caption(ListBoxItem tile) => Descendants(tile).OfType<TextBlock>().Single();
    }

    private static string? CutOffTitleReadsItsOwnWay()
    {
        foreach (var (title, expected) in new[]
        {
            ("A long English title that cannot fit in this space", FlowDirection.LeftToRight),
            ("\u0639\u0646\u0648\u0627\u0646 \u0637\u0648\u064A\u0644 \u0644\u0627 \u064A\u062A\u0633\u0639 \u0644\u0647 \u0647\u0630\u0627 \u0627\u0644\u0645\u0643\u0627\u0646", FlowDirection.RightToLeft),
            ("Short", FlowDirection.RightToLeft)
        })
        {
            var text = new TextBlock { Text = title, HorizontalAlignment = HorizontalAlignment.Left };
            var clip = new Border { Width = 80, ClipToBounds = true, Child = new Canvas { Children = { text } } };
            TabTitleScroll.SetHoverSource(clip, clip);
            var window = new Grid { FlowDirection = FlowDirection.RightToLeft, Children = { clip } };
            Arrange(window, 200, 30);
            if (clip.FlowDirection != expected) return $"\"{title}\" must read {expected} in a right-to-left window, not {clip.FlowDirection}.";
            // A new title in the same place follows its own text: the space stays as wide, only the title changes.
            text.Text = "A renamed English title that cannot fit in this space";
            Arrange(window, 200, 30);
            if (clip.FlowDirection != FlowDirection.LeftToRight) return $"\"{title}\", renamed to a long English title, must read LeftToRight, not {clip.FlowDirection}.";
            text.Text = "Short";
            Arrange(window, 200, 30);
            if (clip.FlowDirection != FlowDirection.RightToLeft) return $"\"{title}\", renamed to a short title, must follow its window, not read {clip.FlowDirection}.";
        }
        return null;
    }

    private static void Arrange(UIElement element, double width, double height)
    {
        element.Measure(new Size(width, height));
        element.Arrange(new Rect(0, 0, width, height));
        element.UpdateLayout();
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        yield return parent;
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
            foreach (var child in Descendants(VisualTreeHelper.GetChild(parent, index))) yield return child;
    }

    private static void NoPresentation(Window window)
    {
        if (window.IsVisible || PresentationSource.FromVisual(window) is not null)
            throw new Exception("No-window picker check attached a presentation source.");
    }

    private static void Pump(Func<bool> complete)
    {
        var timeout = Stopwatch.StartNew();
        while (!complete())
        {
            if (timeout.Elapsed > TimeSpan.FromSeconds(8)) throw new TimeoutException("Picker fixture did not finish.");
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
            Thread.Sleep(1);
        }
    }
}
