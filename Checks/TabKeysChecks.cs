using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using KillerBench.Engine.Workflows;
using KillerBench.Services;
using KillerBench.Shell;
using static BenchWindow;

/// <summary>Ctrl+Tab and Ctrl+Shift+Tab go around the open tabs, and Ctrl+W closes the open one. The area's own tab stays, a run keeps its tab,
/// and nothing happens where no tabs are to be seen or a card lies over them.</summary>
internal static class TabKeysChecks
{
    internal static int Run()
    {
        using var desk = new FakeDesk();
        return BenchWindow.Run(desk, window =>
        {
            const ModifierKeys Ctrl = ModifierKeys.Control, Back = ModifierKeys.Control | ModifierKeys.Shift;
            var tabs = Named<ListBox>(window, "CheckTabs");
            var pages = Named<ListBox>(window, "WorkspaceNavigation");
            bool Press(Key key, ModifierKeys held) { bool took = Invoke(window, "HandleTabKey", key, held) is true; Pump(400); return took; }
            void At(string after, int index, int count) => Same("after " + after, $"tab {index} of {count}", $"tab {tabs.SelectedIndex} of {tabs.Items.Count}");

            foreach (var kind in new[] { WorkflowKind.WindowsUpdate, WorkflowKind.Network, WorkflowKind.Printing }) { Invoke(window, "OpenCheck", kind); Pump(300); }
            pages.SelectedIndex = 1;
            Pump(300);
            tabs.SelectedIndex = 3;
            Pump(300);
            At("opening three checks", 3, 4);
            Expect(tabs.IsVisible, "The tabs are to be seen.");
            Expect(Press(Key.Tab, Ctrl), "Ctrl+Tab is taken.");
            At("Ctrl+Tab on the last tab", 0, 4);
            Press(Key.Tab, Ctrl); At("Ctrl+Tab", 1, 4);
            Press(Key.Tab, Back); At("Ctrl+Shift+Tab", 0, 4);
            Press(Key.Tab, Back); At("Ctrl+Shift+Tab on the first tab", 3, 4);
            Expect(!Press(Key.Tab, ModifierKeys.None) && !Press(Key.Tab, ModifierKeys.Shift) && !Press(Key.W, ModifierKeys.None) && !Press(Key.W, Back), "Tab and W do what they did without Ctrl.");
            At("keys that aren't for tabs", 3, 4);

            tabs.SetCurrentValue(UIElement.IsEnabledProperty, false);
            Expect(Press(Key.Tab, Ctrl) && Press(Key.W, Ctrl), "The keys are taken during a run too.");
            At("the keys during a run", 3, 4);
            tabs.SetCurrentValue(UIElement.IsEnabledProperty, true);

            var list = Named<UIElement>(window, "ShortcutsOverlay");
            list.Visibility = Visibility.Visible;
            Press(Key.W, Ctrl); Press(Key.Tab, Ctrl);
            At("the keys behind the shortcut list", 3, 4);
            list.Visibility = Visibility.Collapsed;

            int page = pages.SelectedIndex;
            pages.SelectedIndex = 0;
            Pump(300);
            int before = tabs.SelectedIndex;
            Press(Key.W, Ctrl); Press(Key.Tab, Ctrl);
            At("the keys on Home", before, 4);
            pages.SelectedIndex = page;
            Pump(300);
            tabs.SelectedIndex = 3;
            Pump(200);

            Press(Key.W, Ctrl); At("Ctrl+W on the last tab", 2, 3);
            tabs.SelectedIndex = 1; Pump(200);
            Press(Key.W, Ctrl); At("Ctrl+W on the one before it", 1, 2);
            Press(Key.W, Ctrl); At("Ctrl+W again", 0, 1);
            Expect(Press(Key.W, Ctrl) && window.IsVisible, "Ctrl+W on the area's own tab closes nothing.");
            Press(Key.Tab, Ctrl); At("both keys on the only tab", 0, 1);

            foreach (var (locale, words) in new[] { (Locale.De, "Tab schließen"), (Locale.EnUS, "Close tab") })
            {
                LocaleManager.Apply(locale);
                Pump(100);
                Same($"the X of a tab, {locale}", KillerFamily.Layout.ShortcutHints.WithHint(words, "Ctrl+W"), Tab(window) is { } open ? Text(open, "CloseHint") : null);
            }
            FamilyKeys(window);
        }, "Ctrl+Tab, Ctrl+Shift+Tab and Ctrl+W go around and close the tabs, and leave a run, the area's tab, Home and an open card alone. The family's keys for the menus, the release notes and quitting do what their buttons do.");
    }

    // The kit answers these keys and calls what the window has for them (Shell/ShortcutsOverlay.Rows.cs).
    private static void FamilyKeys(MainWindow window)
    {
        foreach (var (key, button, tip) in new[] { ("ThemeMenuKey", "ThemeButton", "Choose app theme"), ("LanguageMenuKey", "LangButton", "Language") })
        {
            var menu = Named<Button>(window, button).ContextMenu;
            Invoke(window, key); Pump(300);
            Expect(menu.IsOpen, key + " opens the menu of " + button + ".");
            Invoke(window, key); Pump(300);
            Expect(!menu.IsOpen, key + " closes it again.");
            Same(button, KillerFamily.Layout.ShortcutHints.WithHint(tip, key == "ThemeMenuKey" ? "Alt+Shift+K" : "Alt+Shift+J"), Named<Button>(window, button).ToolTip as string);
        }

        // A stand-in, because the real one opens the browser.
        int opened = 0;
        var browser = MainWindow.OpenReleaseNotes;
        MainWindow.OpenReleaseNotes = _ => opened++;
        try { Invoke(window, "ReleaseNotesKey"); } finally { MainWindow.OpenReleaseNotes = browser; }
        Same("the release notes", "1", opened.ToString());
        Same("the version in About", KillerFamily.Layout.ShortcutHints.WithHint("Release notes", "Shift+F12"), Named<TextBlock>(window, "AboutVersionBlock").ToolTip as string);

        int asked = 0;
        void Stay(object? sender, System.ComponentModel.CancelEventArgs e) { asked++; e.Cancel = true; }
        window.Closing += Stay;
        try
        {
            Same("keys that quit", "Control+Q", string.Join(", ", window.InputBindings.OfType<KeyBinding>().Where(binding => binding.Command == KillerFamily.Shell.QuitShortcut.Command).Select(binding => binding.Modifiers + "+" + binding.Key)));
            KillerFamily.Shell.QuitShortcut.Command.Execute(null, window);
            Pump(300);
        }
        finally { window.Closing -= Stay; }
        Same("times Ctrl+Q asks the window to close", "1", asked.ToString());
        Expect(window.IsVisible, "The window stays when it says no.");

        var rows = ((System.Collections.IEnumerable)typeof(MainWindow).GetProperty("KsAll", Any)!.GetValue(null)!).Cast<object>()
            .Select(row => (string)row.GetType().GetField("Keys")!.GetValue(row)!).ToArray();
        string[] shared = ["Alt+Shift+K", "Alt+Shift+J", "Ctrl+Q", "Shift+F12", "Ctrl+Tab", "Ctrl+Shift+Tab", "Ctrl+W"];
        Same("keys that the list doesn't have", "", string.Join(", ", shared.Except(rows)));
        Same("keys that the list has twice", "", string.Join(", ", rows.GroupBy(row => row).Where(row => row.Count() > 1).Select(row => row.Key)));
    }
}
