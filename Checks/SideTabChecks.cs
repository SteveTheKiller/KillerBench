using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using KillerBench.Controls;
using KillerBench.Services;
using KillerFamily.Accessibility;

// The sidebar's tabs beyond their layout: titles that read in every theme and under a Windows contrast theme, the open
// tab told to a screen reader, and the page's picture kept whole across the join when the open tab moves.
internal static class SideTabChecks
{
    internal static void Run(Window window)
    {
        var failures = new List<string>();
        Titles(window, failures);
        Contrast(window, failures);
        ScreenReader(window, failures);
        Picture(window, failures);
        if (failures.Count > 0) throw new InvalidOperationException("Sidebar tabs: " + string.Join(" | ", failures));
        Console.WriteLine("PASS: sidebar tab titles read in every theme and under contrast themes, a screen reader hears the open tab, and Trash Polka's picture follows a tab that moves.");
    }

    // A closed tab's title is quieter than the open one's, and still has to read on whatever is behind it.
    private static void Titles(Window window, List<string> failures)
    {
        foreach (var theme in Enum.GetValues<Theme>())
        {
            ThemeManager.Apply(theme);
            var title = (SolidColorBrush)window.FindResource("SideTabTextBrush");
            foreach (var face in Colors(window.FindResource(theme == Theme.SE98 ? "TabInactiveBrush" : "BackgroundBrush")))
                if (ColorContrast.Contrast(title.Color, face) is < 4.5 and var contrast) failures.Add($"{theme} closed title {contrast:0.00}:1");
        }
    }

    private static void Contrast(Window window, List<string> failures)
    {
        foreach (var (name, behind, text) in new[] { ("light", Brushes.White, Brushes.Black), ("black", Brushes.Black, Brushes.White) })
            foreach (var theme in Enum.GetValues<Theme>())
            {
                ThemeManager.Apply(theme);
                HighContrastResources.Refresh(true, behind, text, Brushes.Navy, Brushes.White);
                try
                {
                    Settle(window);
                    foreach (var tab in Tabs(window).Where(tab => !SideTabFace.GetIsOpen(tab) && !tab.IsKeyboardFocusWithin))
                        if (tab.Foreground is not SolidColorBrush title || ColorContrast.Contrast(title.Color, behind.Color) < 4.5)
                        { failures.Add($"{theme} under a {name} contrast theme draws a closed title in {tab.Foreground}"); break; }
                    // The names of the checks' closed tabs take this one.
                    if (window.FindResource("CheckTabTextBrush") is not SolidColorBrush check || ColorContrast.Contrast(check.Color, behind.Color) < 4.5)
                        failures.Add($"{theme} under a {name} contrast theme draws the name of a closed check in {window.FindResource("CheckTabTextBrush")}");
                }
                finally { HighContrastResources.Refresh(false, behind, text, Brushes.Navy, Brushes.White); }
            }
        ThemeManager.Apply(Theme.Dark);
        Settle(window);
    }

    private static void ScreenReader(Window window, List<string> failures)
    {
        foreach (string page in new[] { "SidebarHome", "SidebarHistory", "Area" })
        {
            Open(window, page);
            var list = (ListBox)window.FindName("CategoryList");
            var peer = UIElementAutomationPeer.CreatePeerForElement(list);
            var selected = new[] { "SidebarHome", "SidebarHistory" }.Where(name => Selected(UIElementAutomationPeer.CreatePeerForElement((Button)window.FindName(name))))
                .Concat((peer.GetChildren() ?? []).Where(Selected).Select(child => "Area")).ToArray();
            if (!selected.SequenceEqual([page])) failures.Add($"with {page} open a screen reader hears [{string.Join(", ", selected)}] selected");
            int inList = ((ISelectionProvider)peer.GetPattern(PatternInterface.Selection)).GetSelection().Length;
            if (inList != (page == "Area" ? 1 : 0)) failures.Add($"with {page} open the area list reports {inList} selected");
        }
        // Choosing a tab through the screen reader opens its page, as a click does.
        ((ISelectionItemProvider)UIElementAutomationPeer.CreatePeerForElement((Button)window.FindName("SidebarHome")).GetPattern(PatternInterface.SelectionItem))?.Select();
        Settle(window);
        if (!SideTabFace.GetIsOpen((Button)window.FindName("SidebarHome"))) failures.Add("selecting Home through a screen reader did not open it");
        var areas = UIElementAutomationPeer.CreatePeerForElement((ListBox)window.FindName("CategoryList")).GetChildren();
        ((ISelectionItemProvider)areas[2].GetPattern(PatternInterface.SelectionItem)).Select();
        Settle(window);
        if (!SideTabFace.GetIsOpen(Area(window, 2))) failures.Add("selecting an area through a screen reader did not open it");
    }

    private static bool Selected(AutomationPeer peer) =>
        peer.GetPattern(PatternInterface.SelectionItem) is ISelectionItemProvider { IsSelected: true };

    // ThemeMotif repaints a part only when its place or size in the window has changed, so a tab whose brush is replaced
    // by a full repaint was showing the wrong stretch of the page's picture.
    private static void Picture(Window window, List<string> failures)
    {
        double height = window.Height, width = window.Width;
        ThemeManager.Apply(Theme.TrashPolka);
        Open(window, "SidebarHistory");
        Painted(window);
        window.Height = height + 90;
        Compare("History after the window grew");
        ((Button)window.FindName("ActivityButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Compare("History after the activity log opened");
        ((Button)window.FindName("ActivityButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        window.Height = 500;
        Open(window, "Area");
        Painted(window);
        var scroll = Descendants<ScrollViewer>((ListBox)window.FindName("CategoryList")).First();
        double before = scroll.VerticalOffset;
        scroll.ScrollToVerticalOffset(before > 20 ? before - 20 : before + 20);
        Settle(window);
        if (Math.Abs(scroll.VerticalOffset - before) < 1) failures.Add("the area list did not scroll, so its picture was not checked");
        Compare("an area tab after the list scrolled");
        window.Height = height;
        window.Width = width;
        ThemeManager.Apply(Theme.Dark);
        Open(window, "Area");

        void Compare(string when)
        {
            Settle(window);
            var ink = Ink(window).Select(part => (part, part.Background)).ToArray();
            if (ink.Length == 0 || ink.Any(entry => entry.Background is not DrawingBrush and not ImageBrush and not VisualBrush))
                failures.Add(when + ": the open tab has no picture to check");
            ThemeMotif.Retune();
            if (ink.Any(entry => !ReferenceEquals(entry.part.Background, entry.Background))) failures.Add(when + " kept the picture from its old place");
        }
    }

    private static void Painted(Window window)
    {
        Settle(window);
        ThemeMotif.FinishComposes();
        Settle(window);
        ThemeMotif.Retune();
        Settle(window);
    }

    private static Border[] Ink(Window window) => Descendants<SideTabFace>(Tabs(window).Single(SideTabFace.GetIsOpen))
        .SelectMany(Descendants<Border>).Where(part => ThemeMotif.GetPart(part) == MotifPart.Window && part.IsVisible).ToArray();

    private static void Open(Window window, string page)
    {
        if (page == "Area")
        {
            var navigation = (ListBox)window.FindName("WorkspaceNavigation");
            navigation.SelectedItem = navigation.Items.OfType<ListBoxItem>().Single(item => Equals(item.Tag, "Tools"));
        }
        else ((Button)window.FindName(page)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Settle(window);
    }

    private static IEnumerable<Control> Tabs(Window window)
    {
        yield return (Button)window.FindName("SidebarHome");
        for (int index = 0; index < ((ListBox)window.FindName("CategoryList")).Items.Count; index++) yield return Area(window, index);
        yield return (Button)window.FindName("SidebarHistory");
    }

    private static ListBoxItem Area(Window window, int index) =>
        (ListBoxItem)((ListBox)window.FindName("CategoryList")).ItemContainerGenerator.ContainerFromIndex(index);

    private static IEnumerable<Color> Colors(object brush) => brush switch
    {
        SolidColorBrush solid => [solid.Color],
        GradientBrush gradient => gradient.GradientStops.Select(stop => stop.Color),
        _ => throw new InvalidOperationException("The sidebar stands on a brush this check cannot read: " + brush)
    };

    private static IEnumerable<T> Descendants<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T match) yield return match;
            foreach (var descendant in Descendants<T>(child)) yield return descendant;
        }
    }

    private static void Settle(Window window)
    {
        window.UpdateLayout();
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        window.UpdateLayout();
    }
}
