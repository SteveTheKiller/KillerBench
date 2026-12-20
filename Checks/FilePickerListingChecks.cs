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
            var failures = new[] { PictureShowsThumbnail(root), LongNamesFitTheirRows(app, root), IconNamesFitTheirTiles(root), CutOffNamesEndInTheirDots(app, root), CutOffTitleReadsItsOwnWay() }.OfType<string>().ToArray();
            if (failures.Length > 0) throw new Exception(string.Join(Environment.NewLine, failures));
            Console.WriteLine("PASS: a picture shows its thumbnail, long names fit their rows and icon tiles in both directions, and a cut-off title reads its own way.");
        }
        finally { timer.Stop(); release.Set(); if (!picker.IsDirectoryListingBusy) picker.Close(); Directory.Delete(root, true); }
        return 0;
    }

    private static string? PictureShowsThumbnail(string root)
    {
        string file = Path.Combine(root, "red.png");
        var red = Enumerable.Repeat(new byte[] { 0, 0, 255, 255 }, 64 * 64).SelectMany(pixel => pixel).ToArray();
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(64, 64, 96, 96, PixelFormats.Bgra32, null, red, 64 * 4)));
        using (var output = File.Create(file)) encoder.Save(output);
        bool prior = PickerEntry.ShowThumbnails;
        try
        {
            PickerEntry.ShowThumbnails = true;
            bool settled = false;
            var entry = new PickerEntry("red.png", file, false, new FileInfo(file).Length, File.GetLastWriteTime(file));
            entry.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(PickerEntry.IconLarge)) settled = true; };
            _ = entry.IconLarge;
            Pump(() => settled);
            if (entry.IconLarge is not BitmapSource icon) return "The picture has no icon.";
            var center = new byte[4];
            new FormatConvertedBitmap(icon, PixelFormats.Bgra32, null, 0)
                .CopyPixels(new Int32Rect(icon.PixelWidth / 2, icon.PixelHeight / 2, 1, 1), center, 4, 0);
            return center is [0, 0, 255, 255] ? null : "A picture must show its own thumbnail, not the file type's icon.";
        }
        finally { PickerEntry.ShowThumbnails = prior; }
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

    // A cut-off name ends in its dots on the side its own text ends, whatever way the window reads, and it starts
    // at the same edge of its row as the names around it.
    private static string? CutOffNamesEndInTheirDots(Application app, string root)
    {
        const string english = "Quarterly diagnostic evidence from the second attempt of the second machine in the lab",
            arabic = "\u062A\u0642\u0631\u064A\u0631 \u0627\u0644\u062A\u0634\u062E\u064A\u0635 \u0627\u0644\u0637\u0648\u064A\u0644 \u062C\u062F\u0627 \u0644\u0644\u062C\u0647\u0627\u0632 \u0627\u0644\u062B\u0627\u0646\u064A \u0641\u064A \u0627\u0644\u0645\u062E\u062A\u0628\u0631";
        var faults = new List<string>();
        foreach (string key in new[] { "RowTemplate", "IconTemplate", "DetailsTemplate" })
            foreach (string name in new[] { english, arabic, "Report " + arabic, arabic + ".pdf" })
            foreach (var window in new[] { FlowDirection.LeftToRight, FlowDirection.RightToLeft })
            {
                var row = (FrameworkElement)((DataTemplate)app.FindResource(key)).LoadContent();
                row.DataContext = new PickerEntry(name, Path.Combine(root, "name"), false, 1, DateTime.MinValue);
                double width = key == "DetailsTemplate" ? 400 : key == "IconTemplate" ? 76 : 210;
                // The outer border reads left to right, so its coordinates are the ones on the screen.
                var screen = new Border { FlowDirection = FlowDirection.LeftToRight, Child = new Border { FlowDirection = window, Child = row } };
                Arrange(screen, width, 90);
                var text = Descendants(row).OfType<TextBlock>().First(block => block.Text.Contains(name, StringComparison.Ordinal));
                var runs = new List<(Rect Place, string Text)>();
                Collect(VisualTreeHelper.GetDrawing(text), Matrix.Identity);
                var toScreen = text.TransformToAncestor(screen);
                var last = runs.Select(run => (Place: toScreen.TransformBounds(run.Place), run.Text)).ToArray();
                double bottom = last.Max(run => run.Place.Bottom);
                last = last.Where(run => run.Place.Bottom > bottom - 6).ToArray();
                string what = $"{key}, {window} window, {(name == english ? "English" : name == arabic ? "Arabic" : "mixed")} name";
                var dots = last.Where(run => run.Text.Trim().Length > 0 && run.Text.Trim().All(c => c is '.' or '\u2026')).ToArray();
                var words = last.Where(run => run.Text.Any(char.IsLetter)).ToArray();
                if (dots.Length != 1 || words.Length == 0) { faults.Add($"{what}: expected a cut-off line with its dots, found {string.Join(" | ", last.Select(run => run.Text))}."); continue; }
                bool dotsRight = dots[0].Place.Left > words.Max(run => run.Place.Left);
                // A name that mixes both ways ends where its window does, because its parts would change places.
                if (dotsRight != (name == english || (name != arabic && window == FlowDirection.LeftToRight))) faults.Add($"{what}: the dots are on the {(dotsRight ? "right" : "left")}.");
                if (key != "IconTemplate")
                {
                    double start = window == FlowDirection.LeftToRight ? last.Min(run => run.Place.Left) - 24 : width - 24 - last.Max(run => run.Place.Right);
                    if (Math.Abs(start) > 3) faults.Add($"{what}: the name starts {start:0.#} from its edge.");
                }

                void Collect(Drawing? drawing, Matrix matrix)
                {
                    if (drawing is DrawingGroup group)
                    {
                        if (group.Transform is { } transform) matrix = transform.Value * matrix;
                        foreach (var child in group.Children) Collect(child, matrix);
                    }
                    else if (drawing is GlyphRunDrawing glyphs)
                        runs.Add((Rect.Transform(glyphs.Bounds, matrix), string.Concat(glyphs.GlyphRun.Characters ?? [])));
                }
            }
        return faults.Count == 0 ? null : "Cut-off names:\n" + string.Join("\n", faults);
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
