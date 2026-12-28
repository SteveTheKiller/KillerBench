using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using KillerBench.Controls;

namespace KillerBench.Shell
{
    /// <summary>
    /// APP-OWNED: App Settings, opened from the gear after Theme on the rail or with Ctrl+,.
    /// The startup update check, the What's new box, the menu shortcut hints and the KillerMCP
    /// repair options moved here from the About card. The shared About and What's new code
    /// (Shell/About.cs, Shell/WhatsNew.cs) still sets and reads the boxes it always named, so those
    /// names stay as plain controls that live outside the window. The dialog's boxes bind to them
    /// and send their clicks to the same handlers, so nothing about how a setting is saved changed.
    /// </summary>
    public partial class MainWindow
    {
        // Set by the About controller at startup (IAboutHost.StartupUpdateCheck) and saved by
        // AboutStartupUpdateCheck_Click in Shell/About.cs.
        private readonly CheckBox AboutStartupUpdateCheck = new();

        // Kept in step with the What's new card's own box by SyncWhatsNewChecks (Shell/WhatsNew.cs).
        private readonly CheckBox AboutWhatsNewCheck = new();

        // The KillerMCP repair level and lock state (Shell/AgentRepairs.cs).
        private readonly CheckBox AgentSafeRepairsCheck = new();
        private readonly CheckBox AgentDisruptiveRepairsCheck = new();
        private readonly TextBlock AgentRepairLockBlock = new() { Visibility = Visibility.Collapsed };
        private readonly Run AgentRepairLockRun = new();

        private AppSettingsDialog? _appSettings;

        private void SettingsButton_Click(object sender, RoutedEventArgs e) => ShowAppSettings();

        /// <summary>Opens App Settings over the main window, or brings it forward when it is already open.</summary>
        internal void ShowAppSettings()
        {
            if (_appSettings != null)
            {
                _appSettings.Activate();
                return;
            }

            // One card at a time: the About and shortcut cards and the theme menu step aside.
            if (AboutOverlay.Visibility == Visibility.Visible) FadeOverlayOut(AboutOverlay);
            if (ShortcutsOverlay.Visibility == Visibility.Visible) FadeOverlayOut(ShortcutsOverlay);
            ThemeFlyout.IsOpen = false;

            // Read the saved values fresh, as the About card did each time it opened.
            SyncWhatsNewChecks();
            RefreshAgentRepairSettings();

            var dialog = new AppSettingsDialog { Owner = this };
            Follow(dialog.StartupUpdateCheckBox, ToggleButtonIsChecked, AboutStartupUpdateCheck, BindingMode.TwoWay);
            dialog.StartupUpdateCheckBox.Click += AboutStartupUpdateCheck_Click;
            Follow(dialog.WhatsNewBox, ToggleButtonIsChecked, AboutWhatsNewCheck, BindingMode.TwoWay);
            dialog.WhatsNewBox.Click += AboutWhatsNewCheck_Click;

            Follow(dialog.AgentSafeRepairsBox, ToggleButtonIsChecked, AgentSafeRepairsCheck, BindingMode.TwoWay);
            dialog.AgentSafeRepairsBox.Click += OnAgentRepairsChanged;
            Follow(dialog.AgentDisruptiveRepairsBox, ToggleButtonIsChecked, AgentDisruptiveRepairsCheck, BindingMode.TwoWay);
            Follow(dialog.AgentDisruptiveRepairsBox, UIElement.IsEnabledProperty, AgentDisruptiveRepairsCheck, BindingMode.OneWay);
            dialog.AgentDisruptiveRepairsBox.Click += OnAgentRepairsChanged;
            Follow(dialog.AgentRepairLockLine, UIElement.VisibilityProperty, AgentRepairLockBlock, BindingMode.OneWay);
            Follow(dialog.AgentRepairLockText, Run.TextProperty, AgentRepairLockRun, BindingMode.OneWay);
            dialog.AgentRepairClearLockLink.Click += OnAgentRepairClearLock;

            _appSettings = dialog;
            KillerFamily.Windowing.DialogScale.Apply(dialog);
            try { dialog.ShowDialog(); }
            finally { _appSettings = null; }
        }

        private static readonly DependencyProperty ToggleButtonIsChecked = System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty;

        // Binds a dialog control's property to the same property on the control the shared code names.
        private static void Follow(DependencyObject target, DependencyProperty property, DependencyObject source, BindingMode mode)
            => BindingOperations.SetBinding(target, property, new Binding(property.Name)
            {
                Source = source,
                Mode = mode,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged,
            });
    }
}
