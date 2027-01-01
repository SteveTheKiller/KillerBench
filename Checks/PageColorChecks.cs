using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using KillerBench.Controls;
using KillerBench.Engine.Windows;
using KillerBench.Services;
using KillerBench.Shell;
using KillerFamily.Accessibility;
using static BenchWindow;

/// <summary>What stands on the pane in the accent's color: titles, the glyph beside one, headings, and words that mark something. Trash Polka's own
/// red is hard to read on its ink, so they are lighter there. Every other theme and accent keeps one color for all of it.</summary>
internal static class PageColorChecks
{
    private const string Red = "#FFD7263D", Lighter = "#FFFF5A63";

    internal static int Run()
    {
        using var desk = new FakeDesk { Elevated = true };
        return BenchWindow.Run(desk, window =>
        {
            var pages = Named<ListBox>(window, "WorkspaceNavigation");
            var mode = typeof(KillerBench.App).GetProperty("DemoMode") ?? throw new MissingMemberException("App.DemoMode");
            pages.SelectedIndex = 1;
            var areas = Named<ListBox>(window, "CategoryList");
            areas.SelectedIndex = 3;
            Look(window, "an area", "", "Devices", "glyph Devices");
            // The entry of the sidebar that was pressed has the keyboard until something on the page takes it.
            Keyed(window, areas.ItemContainerGenerator.ContainerFromIndex(3) as ListBoxItem);
            Look(window, "an area's entry in the sidebar", "", "Devices in the sidebar", "icon E772");
            Keyed(window, Named<Button>(window, "SidebarHistory"));
            Look(window, "History's entry in the sidebar", "", "History in the sidebar", "icon E81C");
            Keyboard.ClearFocus();
            Open(window, "foxit", "Turn off Foxit automatic updates");
            Look(window, "a repair", "", "Turn off Foxit automatic updates", "glyph Apps", "Here's what the fix will do", "How it goes", "More in Apps");
            Open(window, "full system scan", "Full system scan");
            var tab = Tab(window) ?? throw new InvalidOperationException("The check has no tab.");
            tab.IsRunning = true;
            Look(window, "a check that runs", "", "tab Full system scan", "Full system scan", "glyph Diagnostics");
            Named<ListBox>(window, "CheckTabs").IsEnabled = false;   // as during every run
            RunningIcon(window, true);
            Named<ListBox>(window, "CheckTabs").IsEnabled = true;
            tab.IsRunning = false;
            RunningIcon(window, false);
            Named<Expander>(window, "RecipeSelectionPanel").IsExpanded = true;
            Named<CheckBox>(window, "CustomizeRecipes").IsChecked = true;
            Look(window, "the list to choose checks from", "", "Full system scan", "Windows Update", "Network", "Storage");
            Named<Expander>(window, "RecipeSelectionPanel").IsExpanded = false;
            Open(window, "available updates", "Available updates");
            Unfold(window);
            Named<Border>(window, "UpdateStoreRecoveryPanel").Visibility = Visibility.Visible;
            Look(window, "the updates' settings", "", "Available updates", LocalizedText.Get("Str_Update_DatabaseRecovery"));
            Summary(window);
            Look(window, "an area opened from Home", "", "Diagnostics", "glyph Diagnostics", "Choose checks");
            Log(window);
            Look(window, "a log file", "", "Servicing source files reported missing");
            pages.SelectedIndex = 0;
            Invoke(window, "ShowHome");
            double wide = window.ActualWidth, high = window.ActualHeight;
            Invoke(window, "SetAppScale", 2.5);
            TitleTabsChecks.OnSmallScreen(window, wide, high);   // A bigger screen has room for the picture at 250%.
            Look(window, "Home as a list", "", "glyph Repair", "glyph Storage");
            Invoke(window, "SetAppScale", 1.0);

            mode.SetValue(null, true);
            try
            {
                pages.SelectedIndex = 0;
                Pump(100);
                Click(Named<Button>(window, "OverviewCheckButton"));
                Finish(window);
                ClickReport(window, "Technical details");
                Look(window, "a report", "", "Full system scan", "Full system scan report", "Next step");
                Named<Expander>(window, "SessionSourcesExpander").IsExpanded = true;
                Look(window, "a report's sources", "");
                Named<Expander>(window, "SessionSourcesExpander").IsExpanded = false;
                Invoke(window, "ShowRawOutput");
                Look(window, "raw output", "");
                Click(Named<Button>(window, "ReportViewButton"));
                Click(Named<Button>(window, "ActivityButton"));
                Pump(500);
                Look(window, "the activity log", "");
                Click(Named<Button>(window, "ActivityButton"));
                Pump(500);
                pages.SelectedIndex = 0;
                Look(window, "Home after a scan", "DEMO / SYNTHETIC DIAGNOSIS", "Things to review: 1");
                Summary(window);
                Look(window, "an area after a scan", "", "Diagnostics", "Review next", "1", "Attention");
                pages.SelectedIndex = 2;
                Look(window, "History", "", "History", "glyph History");
            }
            finally { mode.SetValue(null, false); }
        }, "Trash Polka's titles, headings and marks on the pane are the lighter red, and every other theme, accent and contrast theme keeps its own color for them.");
    }

    /// <summary>The icon on the open tab is drawn in the color of the tab's name while its check runs, and not otherwise.</summary>
    private static void RunningIcon(MainWindow window, bool runs)
    {
        var before = ThemeManager.Current;
        foreach (var theme in new[] { Theme.Dark, Theme.Bruised, Theme.Light })
        {
            if (!runs && theme == Theme.Light) continue;   // The name is as dark there as an icon at rest.
            ThemeManager.Apply(theme);
            Pump(200);
            var tabs = Named<ListBox>(window, "CheckTabs");
            var icon = Find<KillerFamily.Controls.CutIcon>((ListBoxItem)tabs.ItemContainerGenerator.ContainerFromItem(tabs.SelectedItem)).Single(one => one.Name == "TabPicture");
            Expect(icon.Drawn is not null, $"The tab has a Killer icon in {theme}.");
            var wanted = ((SolidColorBrush)window.FindResource("PageHeadingBrush")).Color;
            int wide = (int)Math.Ceiling(icon.ActualWidth), high = (int)Math.Ceiling(icon.ActualHeight);
            var drawing = new DrawingVisual();
            using (var dc = drawing.RenderOpen()) dc.DrawRectangle(new VisualBrush(icon) { Stretch = Stretch.None }, null, new Rect(0, 0, wide, high));
            var picture = new System.Windows.Media.Imaging.RenderTargetBitmap(wide, high, 96, 96, PixelFormats.Pbgra32);
            picture.Render(drawing);
            var pixels = new byte[wide * high * 4];
            picture.CopyPixels(pixels, wide * 4, 0);
            int inked = 0;
            for (int at = 0; at < pixels.Length; at += 4)
                if (pixels[at + 3] > 200 && Math.Abs(pixels[at] - wanted.B) + Math.Abs(pixels[at + 1] - wanted.G) + Math.Abs(pixels[at + 2] - wanted.R) < 40) inked++;
            Same($"{theme}: whether the icon of a tab whose check {(runs ? "runs" : "has stopped")} has the name's color", runs.ToString(), (inked > 20).ToString());
            if (Environment.GetEnvironmentVariable("TITLE_TABS_OUT") is { Length: > 0 } folder) TitleTabsChecks.Save(window, Path.Combine(folder, $"tab-{(runs ? "runs" : "rests")}-{theme}.png"));
        }
        ThemeManager.Apply(before);
        Pump(50);
    }

    private static void Summary(MainWindow window)
    {
        Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 0;
        Pump(100);
        var parts = Named<ListBox>(window, "SystemAreas");
        parts.SelectedItem = parts.Items.Cast<object>().Single(part => Text(part, "Id") == "Diagnostics");
        Invoke(window, "ShowAreaEvidence");
    }

    private static void Keyed(MainWindow window, Control? entry)
    {
        window.Activate();
        entry?.Focus();
        Pump(50);
        Expect(entry is { IsKeyboardFocusWithin: true }, "an entry of the sidebar takes the keyboard");
    }

    private static void Unfold(MainWindow window)
    {
        for (int i = 0; i < 3; i++)
            foreach (var more in Find<Expander>(window).Where(one => one is { IsVisible: true, IsExpanded: false }).ToArray()) { more.IsExpanded = true; Pump(20); }
    }

    private static void Log(MainWindow window)
    {
        string folder = Directory.CreateTempSubdirectory("page-colors-").FullName, file = Path.Combine(folder, "CBS.log");
        try
        {
            File.WriteAllText(file, "2026-09-01 10:00:00, Error CBS Failed to resolve package 0x800f081f\n");
            Named<TextBox>(window, "PathBox").Text = file;
            var open = Named<Button>(window, "OpenButton");
            Click(open);
            for (int i = 0; i < 200 && !open.IsEnabled; i++) Pump(20);
            Expect(open.IsEnabled, "a log file opens");
        }
        finally { Directory.Delete(folder, true); }
    }

    private static void Look(MainWindow window, string page, string still, params string[] lighter)
    {
        var (theme, accent) = (ThemeManager.Current, ThemeManager.AccentChoiceFor(Theme.TrashPolka));
        // Nothing in the accent's color to look for: only whether 98SE shows it well.
        if (lighter.Length == 0) { ThemeManager.Apply(Theme.SE98); Pump(200); Readable(window, page); ThemeManager.Apply(theme); Pump(50); return; }
        void All(string look, string color)
        {
            Pump(100);
            var shown = In(window, color);
            Same(page + ", what isn't in " + color + " in " + look, "", string.Join(" | ", lighter.Except(shown).Except(OnStroke(window))));
            if (color != Lighter) Same(page + ", what is the lighter red in " + look, "", string.Join(" | ", In(window, Lighter)));
        }
        string Own() => window.FindResource("PrimaryBrush") is SolidColorBrush own ? own.Color.ToString() : "nothing";
        try
        {
            ThemeManager.Apply(Theme.TrashPolka);
            foreach (var one in Enum.GetValues<Accent>().Where(one => one != Accent.Red)) { ThemeManager.ApplyAccent(Theme.TrashPolka, one); All("Trash Polka in " + one, Own()); }
            ThemeManager.ApplyAccent(Theme.TrashPolka, Accent.Red);
            All("Trash Polka", Lighter);
            Same(page + ", what is still Trash Polka's own red", still, string.Join(" | ", In(window, Red)));
            HighContrastResources.Refresh(true, Brushes.White, Brushes.Black, Brushes.Navy, Brushes.White);
            try { All("a contrast theme", Brushes.Navy.Color.ToString()); }
            finally { HighContrastResources.Refresh(false, Brushes.White, Brushes.Black, Brushes.Navy, Brushes.White); }
            foreach (var other in Enum.GetValues<Theme>().Where(one => one != Theme.TrashPolka)) { ThemeManager.Apply(other); All(other.ToString(), Own()); if (other == Theme.SE98) Readable(window, page); }
        }
        finally { ThemeManager.ApplyAccent(Theme.TrashPolka, accent); ThemeManager.Apply(theme); Pump(50); }
    }

    /// <summary>98SE's pages are gray with white lists, tables and cards on them, and every text can be read on what it stands on.</summary>
    private static void Readable(MainWindow window, string page)
    {
        var lost = Find<TextBlock>(Named<Grid>(window, "RootGrid")).Where(text => text.IsVisible && text.IsEnabled && text.Text.Any(char.IsLetterOrDigit) && text.Foreground is SolidColorBrush)
            .Select(text => (text.Text, Ink: ((SolidColorBrush)text.Foreground).Color, On: Behind(text)))
            // A count on a badge is a mark, which needs less than words do.
            .Where(text => text.On is { } on && KillerBench.Services.ColorContrast.Contrast(text.Ink, on) < (text.Text.All(char.IsDigit) ? 3 : 4.5))
            .Select(text => $"{text.Text} {text.Ink} on {text.On}").Distinct();
        Same(page + ", what can't be read in 98SE", "", string.Join(" | ", lost));
        // A scroll area inside another one is cut at the outer one's edge, and its scrollbar with it.
        var cut = Find<System.Windows.Controls.Primitives.ScrollBar>(window).Where(bar => bar.IsVisible && bar.Orientation == Orientation.Vertical).SelectMany(bar =>
            Above(bar).OfType<ScrollContentPresenter>().Where(area => bar.TranslatePoint(new Point(bar.ActualWidth, 0), area).X > area.ActualWidth + 0.5).Select(_ => (bar.TemplatedParent as FrameworkElement)?.Name));
        Same(page + ", scrollbars that are cut off", "", string.Join(" ", cut));
        string[] white = ["RecipeSelectionList", "DiagnosticAreaList", "ProfileSelection", "AvailableUpdateList", "ThirdPartyUpdateList", "ActivityLog"];
        foreach (var list in Find<Control>(window).Where(list => list.IsVisible && white.Contains(list.Name)))
            Same($"{page}, {list.Name} in 98SE", "#FFFFFFFF", (list.Background as SolidColorBrush)?.Color.ToString() ?? "no plain color");
        foreach (var table in Find<Grid>(window).Where(grid => grid.IsVisible && grid.Tag is "ResultsTable"))
            Same(page + ", the first row of a table in 98SE", "#FFFFFFFF", (table.Children.OfType<Border>().First(face => Grid.GetRow(face) == 1).Background as SolidColorBrush)?.Color.ToString() ?? "no plain color");
    }

    private static IEnumerable<DependencyObject> Above(DependencyObject one)
    {
        for (var up = VisualTreeHelper.GetParent(one); up is not null; up = VisualTreeHelper.GetParent(up)) yield return up;
    }

    // Null where a picture or a gradient is behind it.
    private static Color? Behind(DependencyObject text)
    {
        foreach (var up in Above(text))
        {
            // The title bar is a gradient, a button's face is the kit's own and has its own checks, and a selected row draws its color beside its words.
            if (up is System.Windows.Controls.Primitives.ButtonBase or ListBoxItem { IsSelected: true } or FrameworkElement { Name: "CaptionBar" }) return null;
            var row = up is Grid { Tag: "ResultsTable" } table && text is TextBlock cell ? table.Children.OfType<Border>().FirstOrDefault(face => Grid.GetRow(face) == Grid.GetRow(cell))?.Background : null;
            var brush = row ?? (up as Border)?.Background ?? (up as Panel)?.Background;
            if (brush is SolidColorBrush { Color.A: 255 } solid) return solid.Color;
            if (brush is not (null or SolidColorBrush)) return null;
        }
        return null;
    }

    // The app's name in the title bar is a run of its own inside a text, so it isn't in here.
    private static string[] In(MainWindow window, string color)
    {
        bool Is(Brush? brush) => brush is SolidColorBrush solid && solid.Color.ToString() == color;
        return [.. Find<UIElement>(window).Where(one => one.IsVisible).Select(one => one switch
        {
            Glyph { Text.Length: > 0 } icon when Is(icon.Foreground) => "icon " + ((int)icon.Text[0]).ToString("X4"),
            TextBlock { Text.Length: > 0 } text when Is(text.Foreground) => Called(text),
            AreaIllustration glyph when Is(glyph.Stroke) => "glyph " + glyph.Id,
            _ => ""
        }).Where(one => one.Length > 0).Distinct()];
    }

    private static string Called(TextBlock text) => text is Glyph ? "icon " + ((int)text.Text[0]).ToString("X4")
        : (text.Name == "TabTitle" ? "tab " : "") + text.Text + (Beside(text) ? " in the sidebar" : "");
    private static bool Beside(TextBlock text) => text.Name is "CategoryText" or "SidebarHomeText" or "SidebarHistoryText";

    // A heading, and the open tab's icon and name, stand on a stroke in the accent's color, with letters in the color that reads on it. 98SE draws no stroke,
    // and there the words have the color themselves. Under a contrast theme a heading loses its stroke when Windows says that contrast is on, which
    // it doesn't say here, so here the heading still has one.
    private static string[] OnStroke(MainWindow window) =>
        [.. Find<TextBlock>(window).Where(text => text.IsVisible && text.Text.Length > 0 && ReferenceEquals(text.Foreground, window.FindResource("TabMarkerTextBrush")) &&
            (SideTabFace.GetIsOpen(text) ? window.TryFindResource("CutPaper") is true : text.Background is DrawingBrush)).Select(Called).Distinct()];
}
