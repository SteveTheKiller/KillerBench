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
            tab.IsRunning = false;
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
            Invoke(window, "SetAppScale", 2.5);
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
        void All(string look, string color)
        {
            Pump(100);
            var shown = In(window, color);
            Same(page + ", what isn't in " + color + " in " + look, "", string.Join(" | ", lighter.Except(shown)));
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
            foreach (var other in Enum.GetValues<Theme>().Where(one => one != Theme.TrashPolka)) { ThemeManager.Apply(other); All(other.ToString(), Own()); }
        }
        finally { ThemeManager.ApplyAccent(Theme.TrashPolka, accent); ThemeManager.Apply(theme); Pump(50); }
    }

    // The app's name in the title bar is a run of its own inside a text, so it isn't in here.
    private static string[] In(MainWindow window, string color)
    {
        bool Is(Brush? brush) => brush is SolidColorBrush solid && solid.Color.ToString() == color;
        return [.. Find<UIElement>(window).Where(one => one.IsVisible).Select(one => one switch
        {
            Glyph { Text.Length: > 0 } icon when Is(icon.Foreground) => "icon " + ((int)icon.Text[0]).ToString("X4"),
            TextBlock { Text.Length: > 0 } text when Is(text.Foreground) => (text.Name == "TabTitle" ? "tab " : "") + text.Text +
                (text.Name is "CategoryText" or "SidebarHomeText" or "SidebarHistoryText" ? " in the sidebar" : ""),
            AreaIllustration glyph when Is(glyph.Stroke) => "glyph " + glyph.Id,
            _ => ""
        }).Where(one => one.Length > 0).Distinct()];
    }
}
