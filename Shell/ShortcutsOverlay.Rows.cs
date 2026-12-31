using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using KillerBench.Services;

namespace KillerBench.Shell;

// APP-OWNED: KillerBench's rows for the kit's F1 overlay (Shell/ShortcutsOverlay.cs), and the command
// bindings that read their chords from the same table, so a tooltip, a menu gesture and the overlay
// can never disagree about a key.
public partial class MainWindow
{
    private static partial KsBinding[] KsAppRows() =>
    [
        new("Ctrl+1", "Str_Workspace_Overview", KsCat.Nav, "D1"),
        new("Ctrl+2", "Str_Workspace_Tools", KsCat.Nav, "D2"),
        new("Ctrl+3", "Str_Workspace_History", KsCat.Nav, "D3"),
        // Shell/CheckTabRow.cs answers the three for the tabs.
        new("Ctrl+Tab", "Str_KS_NextTab", KsCat.Nav, "Tab"),
        new("Ctrl+Shift+Tab", "Str_KS_PrevTab", KsCat.Nav, "Tab"),
        new("Ctrl+W", "Str_KS_CloseTab", KsCat.Nav, "W"),
        new("Ctrl+Shift+1", "Str_Toolbar_SmallIcons", KsCat.View, "D1"),
        new("Ctrl+Shift+3", "Str_Toolbar_TextNone", KsCat.View, "D3"),
        new("Ctrl+Shift+4", "Str_Toolbar_TextBeside", KsCat.View, "D4"),
        new("Ctrl+Shift+6", "Str_Toolbar_TextOnly", KsCat.View, "D6"),
        new("F2", "Str_Shortcuts_ToggleSources", KsCat.View, "F2"),
        new("F3", "Str_Shortcuts_ToggleActivity", KsCat.View, "F3"),
        new("Ctrl+Shift+Plus / Minus / 0", "Str_Shortcuts_AppZoom", KsCat.View, "Equals", "Minus", "D0"),
        // Mouse gestures from Controls/AltDrag.cs: list-only rows with no keycap of their own.
        new("Alt+drag", "Str_Shortcuts_MoveWindow", KsCat.View),
        new("Alt+right-drag", "Str_Shortcuts_ResizeWindow", KsCat.View),
        .. KsCaptureRows,
        new("Ctrl+E", "Str_ExportReport", KsCat.File, "E"),
        new("Ctrl+Shift+E", "Str_ExportActivityHint", KsCat.File, "E"),
        new("Ctrl+F", "Str_AutomationProperties_Name_Filter_evidence", KsCat.Nav, "F"),
        new("Ctrl+K", "Str_Search_All", KsCat.Nav, "K"),
        // App Settings (Shell/AppSettings.cs) joins the kit's F1 and F12 rows in the Help group.
        new("Ctrl+,", "Str_Settings_Title", KsCat.Help, "Comma"),
    ];

    // KillerBench's toolbar has four of the six looks, so it keeps its own Ctrl+Shift rows above
    // rather than the family 1-6 row, and its sidebar has one place and no F9. Shell/Rail.cs answers the rail's sizes.
    private static partial FamilyKeys FamilyKeysInApp() =>
        FamilyKeys.RailSize | FamilyKeys.ThemeMenu | FamilyKeys.LanguageMenu | FamilyKeys.ReleaseNotes | FamilyKeys.Quit;

    partial void ThemeMenuKey() => OnThemes(ThemeButton, new RoutedEventArgs());
    partial void LanguageMenuKey() => OnLanguages(LangButton, new RoutedEventArgs());
    partial void ReleaseNotesKey() => OpenReleaseNotes(this);

    /// <summary>Opens this version's page in the browser. A check puts something else here.</summary>
    internal static Action<MainWindow> OpenReleaseNotes { get; set; } = window => window._about.OpenReleaseNotes();

    private static string ShortcutKeys(string labelKey) =>
        KsAll.FirstOrDefault(binding => binding.LabelKey == labelKey).Keys ?? "";

    // These have no command of their own that writes their hint, so it is written again when the language changes.
    private void LabelRailButtons()
    {
        ThemeButton.ToolTip = KillerFamily.Layout.ShortcutHints.WithHint(Resource("Str_ToolTip_Choose_app_theme"), ShortcutKeys("Str_TT_Theme"));
        LangButton.ToolTip = KillerFamily.Layout.ShortcutHints.WithHint(Resource("Str_ToolTip_Language"), ShortcutKeys("Str_TT_Language"));
        AboutVersionBlock.ToolTip = KillerFamily.Layout.ShortcutHints.WithHint(Resource("Str_KS_ReleaseNotes"), ShortcutKeys("Str_KS_ReleaseNotes"));
        ShortcutButton.ToolTip = KillerFamily.Layout.ShortcutHints.WithHint(Resource("Str_KS_ThisList"), "F1");
        SettingsButton.ToolTip = KillerFamily.Layout.ShortcutHints.WithHint(Resource("Str_Settings_Title"), "Ctrl+,");
    }

    private void InitializeShortcuts()
    {
        LabelRailButtons();
        // Like the X in the title bar: a repair that runs is finished first.
        KillerFamily.Shell.QuitShortcut.Attach(this, Close);
        RoutedUICommand[] destinations = [WorkbenchCommands.Overview, WorkbenchCommands.Tools, WorkbenchCommands.History];
        for (int index = 0; index < destinations.Length; index++)
        {
            int target = index;
            if (WorkspaceNavigation.Items[index] is not ListBoxItem { Content: Button button } item) continue;
            BindAction(destinations[index], "Str_Workspace_" + item.Tag, button,
                (_, _) =>
                {
                    if (WorkspaceNavigation.SelectedIndex == target && target == 0) ShowAreaEvidence();
                    else WorkspaceNavigation.SelectedIndex = target;
                });
        }
        BindCaptureShortcuts();
        BindAction(WorkbenchCommands.ExportReport, "Str_ExportReport", ExportReportButton, OnExportReport);
        BindAction(WorkbenchCommands.ExportActivity, "Str_ExportActivityHint", ExportActivityButton, OnExportActivity);
        BindAction(WorkbenchCommands.FindEvidence, "Str_AutomationProperties_Name_Filter_evidence", SearchBox,
            (_, _) => { ShowRawOutput(); SearchBox.Focus(); SearchBox.SelectAll(); });
    }

    private void BindAction(RoutedUICommand command, string labelKey, FrameworkElement control, RoutedEventHandler execute)
    {
        BindShortcutCommand(command, labelKey, () => control.IsEnabled, execute);
        if (control is MenuItem menu) menu.InputGestureText = ShortcutKeys(labelKey);
        SetShortcutHint(control, labelKey);
    }

    private void BindShortcutCommand(RoutedUICommand command, string labelKey, Func<bool> canExecute, RoutedEventHandler execute)
    {
        if (new KeyGestureConverter().ConvertFromInvariantString(ShortcutKeys(labelKey)) is not KeyGesture gesture)
            throw new InvalidOperationException("The shortcut list has no key for " + labelKey + ".");
        InputBindings.Add(new KeyBinding(command, gesture));
        bool Available() => !App.ScreenshotMode && canExecute() &&
            AboutOverlay.Visibility != Visibility.Visible && ShortcutsOverlay.Visibility != Visibility.Visible &&
            WhatsNewOverlay.Visibility != Visibility.Visible;
        CommandBindings.Add(new CommandBinding(command, (_, e) => { if (Available()) execute(this, e); e.Handled = true; },
            (_, e) => { e.CanExecute = Available(); e.Handled = true; }));
    }

    private static void SetShortcutHint(FrameworkElement control, string labelKey) => control.ToolTip = CreateShortcutHint(labelKey);

    private static TextBlock CreateShortcutHint(string labelKey)
    {
        string tipKey = labelKey switch
        {
            "Str_ExportReport" => "Str_ExportContents",
            "Str_AutomationProperties_Name_Filter_evidence" => "Str_ToolTip_Filter_loaded_lines_Clear_to_show_all_lines",
            _ => labelKey
        };
        var tip = new TextBlock();
        var label = new System.Windows.Documents.Run();
        label.SetResourceReference(System.Windows.Documents.Run.TextProperty, tipKey);
        if (tip.Inlines is { } words)
        {
            words.Add(label);
            words.Add(new System.Windows.Documents.Run { Text = " (" + ShortcutKeys(labelKey) + ")" });
        }
        return tip;
    }

    // The rail's ? button and the demo captures open the overlay through the kit's toggle.
    private void OnShortcuts(object sender, RoutedEventArgs e) => ToggleShortcutsOverlay();

    private static string Resource(string key) => Application.Current.TryFindResource(key)?.ToString() ?? key;
}
