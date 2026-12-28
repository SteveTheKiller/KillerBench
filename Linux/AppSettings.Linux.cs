// App Settings on Linux: the shortcut hints, the update check and the What's new card. Shell/AppSettings.cs is the Windows side, with KillerMCP's options.
using KillerBench.Controls;

namespace KillerBench.Shell;

public partial class MainWindow
{
    // The boxes the shared About and What's new code sets and reads.
    private readonly CheckBox AboutStartupUpdateCheck = new();
    private readonly CheckBox AboutWhatsNewCheck = new();
    private AppSettingsDialog? _appSettings;

    private void SettingsButton_Click(object sender, RoutedEventArgs e) => ShowAppSettings();

    /// <summary>Opens App Settings over the main window, or brings it forward when it is already open.</summary>
    internal void ShowAppSettings()
    {
        if (_appSettings is not null) { _appSettings.Activate(); return; }
        // One card at a time: the About and shortcut cards and the theme menu step aside.
        if (AboutOverlay.Visibility == Visibility.Visible) FadeOverlayOut(AboutOverlay);
        if (ShortcutsOverlay.Visibility == Visibility.Visible) FadeOverlayOut(ShortcutsOverlay);
        ThemeFlyout.IsOpen = false;
        SyncWhatsNewChecks();

        var dialog = new AppSettingsDialog { Owner = this };
        dialog.StartupUpdateCheckBox.IsChecked = AboutStartupUpdateCheck.IsChecked;
        dialog.StartupUpdateCheckBox.Click += (sender, e) =>
        {
            AboutStartupUpdateCheck.IsChecked = dialog.StartupUpdateCheckBox.IsChecked;
            AboutStartupUpdateCheck_Click(sender, e);
        };
        dialog.WhatsNewBox.IsChecked = AboutWhatsNewCheck.IsChecked;
        dialog.WhatsNewBox.Click += (sender, e) =>
        {
            AboutWhatsNewCheck.IsChecked = dialog.WhatsNewBox.IsChecked;
            AboutWhatsNewCheck_Click(sender, e);
        };
        _appSettings = dialog;
        KillerFamily.Windowing.DialogScale.Apply(dialog);
        try { dialog.ShowDialog(); }
        finally { _appSettings = null; }
    }
}
