using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KillerBench.Controls;
using KillerBench.Engine.Workflows;
using KillerBench.Services;
using KillerBench.Shell;
using static BenchWindow;

/// <summary>The window with animations on. Every other check runs with them off. A busy computer can go seconds without drawing a picture, and a
/// fade of 150 ms is over by then. So what moves takes a thousand times as long here, and the clock of the animations is put forward to the
/// middle of the way, and once that was seen, to its end. Nothing depends on how fast the computer is.</summary>
internal static class AnimationChecks
{
    internal static int Run()
    {
        Anim.Enabled = true;
        Anim.Speed = 0.001;
        using var desk = new FakeDesk();
        var closed = false;
        var opening = new List<double>();
        void Opening(object? sender, EventArgs e)
        {
            if (Application.Current?.Windows.OfType<MainWindow>().FirstOrDefault() is { } window) opening.Add(Named<Grid>(window, "RootGrid").Opacity);
        }
        CompositionTarget.Rendering += Opening;
        try
        {
            return BenchWindow.Run(desk, window =>
            {
                Until(() => opening.Count > 0);
                // The clock began with this program, before the window's fade.
                Forward(TimeSpan.Zero, Anim.FadeMs, 0.5);
                Until(() => opening.Any(opacity => opacity > 0.3));
                Forward(TimeSpan.Zero, Anim.FadeMs, 1);
                Until(() => Named<Grid>(window, "RootGrid").Opacity == 1);
                CompositionTarget.Rendering -= Opening;
                Expect(opening.Count > 0 && opening[0] < 0.5, "The window isn't there in full before it fades in. It began at " + string.Join(", ", opening.Take(5)));
                Expect(opening.Any(opacity => opacity is > 0 and < 1), "The window fades in.");
                Expect(Named<Grid>(window, "RootGrid").Opacity == 1, "The window is there in full after it faded in.");
                Log(window);
                Tabs(window);
                // The next two wait for their end by a clock of their own, and nothing is missed when they are quick.
                Anim.Speed = 1;
                Look(window);
                window.Closed += (_, _) => closed = true;
                window.Close();
                Expect(!closed, "The window fades before it closes.");
                Until(() => closed);
                Expect(closed, "The window closes after it faded.");
            }, "With animations on, the window, the activity log and a new look move and end where they belong.");
        }
        finally { Anim.Enabled = false; Anim.Speed = 1; }
    }

    // Something that never gets there ends the wait, and the check that follows says what is wrong.
    private static void Until(Func<bool> there)
    {
        for (var waited = System.Diagnostics.Stopwatch.StartNew(); !there() && waited.Elapsed < TimeSpan.FromSeconds(30);) Pump(20);
    }

    // An animation counts its time from the first picture that is drawn with it.
    private static void Drawn()
    {
        int pictures = 0;
        void Count(object? sender, EventArgs e) => pictures++;
        CompositionTarget.Rendering += Count;
        Until(() => pictures >= 2);
        CompositionTarget.Rendering -= Count;
    }

    private const System.Reflection.BindingFlags Own = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;

    // The clock that all of WPF's animations go by. WPF keeps it to itself.
    private static object Clock()
    {
        var context = typeof(Visual).Assembly.GetType("System.Windows.Media.MediaContext", throwOnError: true)!;
        return context.GetProperty("TimeManager", Own)!.GetValue(context.GetProperty("CurrentMediaContext", Own)!.GetValue(null))!;
    }

    private static TimeSpan Now() => (TimeSpan)Clock().GetType().GetProperty("CurrentTime", Own)!.GetValue(Clock())!;

    /// <summary>Puts the clock forward to a part of the way through a motion that began at this time or a little later. It stops short of the end, because
    /// WPF says that an animation is over only when the time runs across its end by itself.</summary>
    private static void Forward(TimeSpan began, double ms, double part)
    {
        var to = began + Anim.Length(ms * part).TimeSpan - TimeSpan.FromMilliseconds(200);
        if (to > Now()) Clock().GetType().GetMethod("Seek", Own)!.Invoke(Clock(), [(int)to.TotalMilliseconds, System.Windows.Media.Animation.TimeSeekOrigin.BeginTime]);
    }

    private static void Log(MainWindow window)
    {
        var log = Named<Border>(window, "ActivityPanel");
        var button = Named<Button>(window, "ActivityButton");
        var (history, rail) = (Named<FrameworkElement>(window, "SidebarHistory"), Named<FrameworkElement>(window, "SidebarRail"));
        // The fourth turn clicks twice, so the second click comes while the log is still on its way out.
        foreach (var (clicks, open) in new[] { (1, true), (1, false), (1, true), (2, true), (1, false) })
        {
            var heights = new List<double>();
            double over = double.MinValue;
            var clicked = TimeSpan.Zero;
            void Note(object? sender, EventArgs e)
            {
                over = Math.Max(over, history.TranslatePoint(new Point(0, history.ActualHeight), window).Y - rail.TranslatePoint(new Point(), window).Y);
                if (log.Visibility == Visibility.Visible) heights.Add(log.ActualHeight);
            }
            CompositionTarget.Rendering += Note;
            string turn = "The log after " + clicks + " clicks, " + (open ? "open: " : "closed: ");
            for (int i = 0; i < clicks; i++)
            {
                if (i > 0) Expect(log.Visibility == Visibility.Visible && button.Tag is null, turn + "it is still on its way out at the next click.");
                bool showed = log.Visibility == Visibility.Visible;
                clicked = Now();
                Click(button);
                Drawn();
                Forward(clicked, Anim.FoldMs, 0.5);
                // On its way, or already where it goes, which is wrong and found below.
                Until(() => log.ActualHeight is > 0 and < 124 || (showed ? log.Visibility != Visibility.Visible : log.ActualHeight == 124));
            }
            if (open && clicks == 1) Draw(window, "log-moving");
            // The picture that shows it on its way is seen by Note, a moment after its height has changed.
            Until(() => heights.Any(height => height is > 0 and < 124) || (open ? log.ActualHeight == 124 : log.Visibility != Visibility.Visible));
            Forward(clicked, Anim.FoldMs, 1);
            Until(() => open ? log.ActualHeight == 124 && !log.ClipToBounds : log.Visibility != Visibility.Visible);
            CompositionTarget.Rendering -= Note;
            Expect(heights.Any(height => height is > 0 and < 124), turn + "it moves. Heights " + string.Join(", ", heights.Select(height => height.ToString("0"))));
            Expect(over <= 0, turn + "History's tab stays clear of the app buttons. It reached " + over + " into them.");
            Expect(log.Visibility == (open ? Visibility.Visible : Visibility.Collapsed), turn + "it is " + log.Visibility);
            if (open) Expect(log.ActualHeight == 124 && !log.ClipToBounds, turn + "its height is " + log.ActualHeight + ", clipped " + log.ClipToBounds);
            if (open) Draw(window, "log-open");
        }
    }

    // A tab that opens fades in. One that closes fades out where it stands, and then the others slide over from where they were.
    private static void Tabs(MainWindow window)
    {
        double slow = Anim.Speed;
        Anim.Speed = 1;
        Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 1;
        var tabs = Named<ListBox>(window, "CheckTabs");
        foreach (var kind in new[] { WorkflowKind.WindowsUpdate, WorkflowKind.Network, WorkflowKind.Printing }) { Invoke(window, "OpenCheck", kind); Pump(300); }
        Until(Still);

        Anim.Speed = slow;
        var stood = Lefts();
        var asked = Now();
        Invoke(window, "OpenCheck", WorkflowKind.BitLocker);
        Drawn();
        FromWhereTheyStood("opens");
        // The new tab waits unseen until its page is laid out, so its fade begins after the others began to slide.
        Until(() => Tab(tabs, 4).HasAnimatedProperties);
        var began = Now();
        Forward(began, Anim.FadeMs, 0.5);
        Until(() => Tab(tabs, 4).Opacity > 0.3);
        Expect(Tab(tabs, 4).Opacity < 1, "A new tab fades in.");
        // One after the other, because each motion has to run across its own end by itself.
        Forward(asked, Anim.RoomMs, 1);
        Until(() => Enumerable.Range(0, 4).All(index => Rests(Tab(tabs, index))));
        Forward(began, Anim.FadeMs, 1);
        Until(Still);
        Expect(Still(), "A new tab is there in full after it faded in.");
        double width = Tab(tabs, 1).ActualWidth;
        SideBySide("opened");

        // A check that starts while its tab fades out keeps the tab, as its tab can't be closed while it runs.
        var closing = tabs.Items[1];
        Anim.Speed = 1;
        Invoke(window, "OnCheckTabClose", new Border { DataContext = closing }, new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        var lockedBy = Named<ComboBox>(window, "MainWorkflow");
        lockedBy.IsEnabled = false;
        Pump(400);
        Until(Still);
        Expect(tabs.Items.Contains(closing) && Still(), "A tab comes back in full when a check starts while it fades out.");
        lockedBy.IsEnabled = true;
        if (!tabs.Items.Contains(closing)) closing = tabs.Items[1];

        stood = Lefts();
        Anim.Speed = 1;
        Invoke(window, "OnCheckTabClose", new Border { DataContext = closing }, new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Expect(tabs.Items.Contains(closing), "A closed tab is still there while it fades out.");
        // The fade's length is set by now. What slides after it is slow.
        Anim.Speed = slow;
        asked = Now();
        Until(() => !tabs.Items.Contains(closing));
        Expect(!tabs.Items.Contains(closing), "A closed tab is gone after it faded out.");
        Drawn();
        FromWhereTheyStood("closes");
        Expect(!Still(), "The other tabs slide over.");
        Forward(asked, Anim.RoomMs, 1);
        Until(Still);
        Expect(Still(), "The other tabs come to rest.");
        SideBySide("closed");

        Dictionary<object, double> Lefts() => Enumerable.Range(0, tabs.Items.Count).ToDictionary(index => tabs.Items[index], index => Place(window, Tab(tabs, index)).Left);
        void FromWhereTheyStood(string when)
        {
            var now = Lefts().Where(tab => stood.ContainsKey(tab.Key)).Select(tab => (Was: stood[tab.Key], Is: tab.Value)).ToArray();
            Expect(now.All(tab => Math.Abs(tab.Is - tab.Was) < 12), $"When a tab {when}, the others slide from where they were. They stood at " + string.Join(", ", now.Select(tab => tab.Was.ToString("0"))) + " and start at " + string.Join(", ", now.Select(tab => tab.Is.ToString("0"))));
        }
        void SideBySide(string when)
        {
            var places = Enumerable.Range(0, tabs.Items.Count).Select(index => Place(window, Tab(tabs, index))).ToArray();
            Expect(places.Zip(places.Skip(1), (left, right) => right.Left - left.Right).All(gap => Math.Abs(gap) < 1.5), $"The tabs stand side by side once one has {when}: " + string.Join(", ", places.Select(place => $"{place.Left:0} to {place.Right:0}")));
        }

        bool Still() => Enumerable.Range(0, tabs.Items.Count).All(index => tabs.ItemContainerGenerator.ContainerFromIndex(index) is ListBoxItem tab && Rests(tab));
        static bool Rests(ListBoxItem tab) => tab.Opacity == 1 && (tab.RenderTransform?.Value ?? Matrix.Identity).IsIdentity;
    }

    private static Rect Place(MainWindow window, FrameworkElement part) => part.TransformToAncestor(window).TransformBounds(new Rect(0, 0, part.ActualWidth, part.ActualHeight));

    private static ListBoxItem Tab(ListBox tabs, int index) => tabs.ItemContainerGenerator.ContainerFromIndex(index) as ListBoxItem ?? throw new InvalidOperationException("There is no tab " + index + ".");

    private static void Look(MainWindow window)
    {
        var page = (FrameworkElement)window.Content;
        var layer = AdornerLayer.GetAdornerLayer(page) ?? throw new InvalidOperationException("FAILED: nothing can lie over the page, so a new look can't fade in.");
        int Pictures() => layer.GetAdorners(page)?.Length ?? 0;
        int before = Pictures();
        Fades("the Light theme", () => Invoke(window, "OnThemeSelected", new RadioButton { Tag = nameof(Theme.Light) }, new RoutedEventArgs()));
        Expect(ThemeManager.Current == Theme.Light, "The theme is " + ThemeManager.Current);
        Fades("the blue accent", () => Invoke(window, "OnAccentSelected", new KillerBench.Controls.CutFace { Tag = Accent.Blue },
            new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent }));
        Expect(ThemeManager.AccentChoiceFor(Theme.Light) == Accent.Blue, "The accent is " + ThemeManager.AccentChoiceFor(Theme.Light));
        Draw(window, "look-new");

        void Fades(string what, Action pick)
        {
            pick();
            Expect(Pictures() == before + 1, "The old look fades into " + what + ".");
            Until(() => Pictures() == before);
            Expect(Pictures() == before, "Nothing of the old look is left over " + what + ".");
        }
    }

    private static void Draw(MainWindow window, string name)
    {
        if (Environment.GetEnvironmentVariable("KILLERBENCH_SCREENSHOT_OUTPUT") is not { Length: > 0 } folder) return;
        var picture = new RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        picture.Render(window);
        var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } };
        using var file = File.Create(Path.Combine(folder, "anim-" + name + ".png"));
        png.Save(file);
    }
}
