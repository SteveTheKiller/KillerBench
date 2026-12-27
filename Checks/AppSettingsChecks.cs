using System.IO;
using System.Xml.Linq;

// App Settings replaces the About card's options. The About card keeps only the update button;
// the gear is the last rail button, right after Theme; Ctrl+, opens the dialog and is listed in
// the shortcut overlay's Help group; the dialog follows the family spacing (8px sides, 4px between
// side-by-side boxes) and is titled "KillerBench - App Settings"; every moved box still calls the
// handler that saves it; and every language has the three new strings. Source-level; opens no window.
internal static class AppSettingsChecks
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    internal static void Run()
    {
        var window = XDocument.Load(CheckSource.Find("Shell/MainWindow.xaml"));
        string Name(XElement e) => (string?)e.Attribute(X + "Name") ?? "";

        var about = window.Descendants().Single(e => Name(e) == "AboutOverlay");
        foreach (string moved in new[] { "AboutStartupUpdateCheck", "AboutShowShortcutsInMenus", "AboutWhatsNewCheck",
                     "AgentSafeRepairsCheck", "AgentDisruptiveRepairsCheck", "AgentRepairLockBlock" })
            if (window.Descendants().Any(e => Name(e) == moved))
                throw new InvalidDataException("MainWindow.xaml still declares " + moved + "; it moved to App Settings.");
        if (!about.Descendants().Any(e => Name(e) == "AboutUpdateButton"))
            throw new InvalidDataException("The About card lost its update button.");
        if (about.Descendants().Any(e => e.Name.LocalName == "CheckBox"))
            throw new InvalidDataException("The About card still holds a checkbox; settings belong in App Settings.");

        // The button that ends a dialog is filled with the accent, and one that removes something is red.
        string? Style(XElement e) => (string?)e.Attribute("Style");
        if (Style(window.Descendants().Single(e => Name(e) == "WhatsNewGotIt")) != "{StaticResource PrimaryButton}")
            throw new InvalidDataException("Got it on the What's New card isn't filled with the accent.");
        if (Style(XDocument.Load(CheckSource.Find("Controls/AppSettingsDialog.xaml")).Descendants().Single(e => Name(e) == "SettingsFooter").Elements().Single()) != "{StaticResource PrimaryButton}")
            throw new InvalidDataException("Close in App Settings isn't filled with the accent.");
        foreach (var (file, red) in new[] { ("App.Installation.cs", "confirm.Destructive();"), ("Shell/MaceView.cs", "confirmation.DefaultToCancel();") })
            if (!File.ReadAllText(CheckSource.Find(file)).Contains(red))
                throw new InvalidDataException(file + " asks before it removes something, and its button isn't red.");

        var theme = window.Descendants().Single(e => Name(e) == "ThemeButton");
        var gear = theme.ElementsAfterSelf().FirstOrDefault();
        if (gear is null || Name(gear) != "SettingsButton" || gear.Parent != theme.Parent
            || gear.ElementsAfterSelf().Any()
            || (string?)gear.Attribute("Content") != ""
            || (string?)gear.Attribute("Style") != (string?)theme.Attribute("Style")
            || (string?)gear.Attribute("Click") != "SettingsButton_Click")
            throw new InvalidDataException("The App Settings gear (E713) is not the last rail button right after Theme.");

        string workbench = File.ReadAllText(CheckSource.Find("Shell/Workbench.cs"));
        if (!workbench.Contains("e.Key == Key.OemComma && Keyboard.Modifiers == ModifierKeys.Control")
            || !workbench.Contains("ShowAppSettings();"))
            throw new InvalidDataException("Workbench.cs does not open App Settings on Ctrl+,.");
        // The row lives in the app's own table; the kit's family table stays as KillerUI ships it.
        string rows = File.ReadAllText(CheckSource.Find("Shell/ShortcutsOverlay.Rows.cs"));
        if (!rows.Contains("new(\"Ctrl+,\", \"Str_Settings_Title\", KsCat.Help, \"Comma\")"))
            throw new InvalidDataException("The shortcut overlay does not list Ctrl+, in its Help group.");
        if (File.ReadAllText(CheckSource.Find("Shell/ShortcutsOverlay.cs")).Contains("Str_Settings_Title"))
            throw new InvalidDataException("The Ctrl+, row belongs in Shell/ShortcutsOverlay.Rows.cs, not the kit's table.");
        if (!rows.Contains("SettingsButton.ToolTip = KillerFamily.Layout.ShortcutHints.WithHint(Resource(\"Str_Settings_Title\"), \"Ctrl+,\");"))
            throw new InvalidDataException("The gear's tooltip does not carry the Ctrl+, hint.");

        string settings = File.ReadAllText(CheckSource.Find("Shell/AppSettings.cs"));
        foreach (string wiring in new[]
        {
            "dialog.StartupUpdateCheckBox.Click += AboutStartupUpdateCheck_Click;",
            "dialog.WhatsNewBox.Click += AboutWhatsNewCheck_Click;",
            "dialog.AgentSafeRepairsBox.Click += OnAgentRepairsChanged;",
            "dialog.AgentDisruptiveRepairsBox.Click += OnAgentRepairsChanged;",
            "dialog.AgentRepairClearLockLink.Click += OnAgentRepairClearLock;",
        })
            if (!settings.Contains(wiring)) throw new InvalidDataException("AppSettings.cs is missing: " + wiring);

        var dialog = XDocument.Load(CheckSource.Find("Controls/AppSettingsDialog.xaml"));
        var body = dialog.Descendants().Single(e => Name(e) == "SettingsBody");
        if ((string?)body.Attribute("Margin") != "8,8,8,8")
            throw new InvalidDataException("The App Settings body is not 8px in from the window's sides.");
        // Few options, so one column: no side-by-side grid.
        if (body.Descendants().Any(e => e.Name.LocalName == "ColumnDefinition"))
            throw new InvalidDataException("App Settings splits its few options into columns again.");
        if (dialog.Descendants().Any(e => e.Name.LocalName == "Style" && e.Attributes().Any(a => a.Name.LocalName == "Key" && a.Value == "SettingsBox")))
            throw new InvalidDataException("App Settings boxes its settings in again; it is a plain window.");
        // Behavior comes first, and every option is a SettingsCheck row, the ThemeCheck row that lights
        // up under the pointer.
        var firstHeading = body.Elements().First(e => (string?)e.Attribute("Style") == "{StaticResource SettingsHeading}");
        if ((string?)firstHeading.Attribute("Text") != "{DynamicResource Str_Settings_Behavior}")
            throw new InvalidDataException("Behavior is not the first App Settings heading.");
        var settingsCheck = dialog.Descendants().Single(e => e.Name.LocalName == "Style" && e.Attributes().Any(a => a.Name.LocalName == "Key" && a.Value == "SettingsCheck"));
        if ((string?)settingsCheck.Attribute("BasedOn") != "{StaticResource ThemeCheck}")
            throw new InvalidDataException("SettingsCheck is not the ThemeCheck row.");
        foreach (var box in dialog.Descendants().Where(e => e.Name.LocalName == "CheckBox"))
            if ((string?)box.Attribute("Style") != "{StaticResource SettingsCheck}")
                throw new InvalidDataException(Name(box) + " is not a SettingsCheck row, so it does not light up under the pointer.");
        var shortcuts = dialog.Descendants().Single(e => Name(e) == "ShowShortcutsBox");
        if ((string?)shortcuts.Attribute("IsChecked") != "{Binding Source={x:Static kl:ShortcutHints.Current}, Path=Enabled, Mode=TwoWay}")
            throw new InvalidDataException("The menu shortcuts box is not bound to ShortcutHints.");
        string dialogCode = File.ReadAllText(CheckSource.Find("Controls/AppSettingsDialog.xaml.cs"));
        if (!dialogCode.Contains("Title = Services.AppInfo.DisplayName + \" - \" + "))
            throw new InvalidDataException("The App Settings title is not \"KillerBench - App Settings\".");

        string strings = Path.GetDirectoryName(CheckSource.Find("Strings/en-US.xaml"))!;
        foreach (string file in Directory.GetFiles(strings, "*.xaml"))
        {
            string text = File.ReadAllText(file);
            foreach (string key in new[] { "Str_Settings_Title", "Str_Settings_Startup", "Str_Settings_Behavior", "Str_Settings_Animations" })
                if (!text.Contains("x:Key=\"" + key + "\""))
                    throw new InvalidDataException(Path.GetFileName(file) + " is missing " + key);
        }
        Console.WriteLine("PASS: App Settings holds the moved settings, opens from the gear and Ctrl+, and is in every language.");
    }
}
