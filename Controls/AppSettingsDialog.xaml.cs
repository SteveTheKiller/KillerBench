using System.Windows;
using System.Windows.Input;

namespace KillerBench.Controls
{
    // App Settings: the confirm dialog's frame around the app-wide settings. The window only
    // lays the boxes out and closes; Shell/AppSettings.cs binds every box and handles every click,
    // so the settings keep the same code paths they had on the About card.
    public partial class AppSettingsDialog : Window
    {
        public AppSettingsDialog()
        {
            InitializeComponent();
            TaskbarIdentity.Track(this);
            // "KillerBench - App Settings", a hyphen as in every family window title.
            Title = Services.AppInfo.DisplayName + " - " + (TryFindResource("Str_Settings_Title") as string ?? "App Settings");
            // One column needs little room, and a long name needs more: "Paramètres de l'application" beside the app's name and the X.
            TitleBar.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            // The app's mark holds the title too, in one piece with the icon and the name or as 98SE's plain row.
            if (TitleBar.TitleIcon.Parent is FrameworkElement { Parent: AppMark { Parent: FrameworkElement bar } mark })
                Width = System.Math.Max(Width, System.Math.Ceiling(mark.DesiredSize.Width + TitleBar.CloseButton.DesiredSize.Width + 8
                    + Across(bar.Margin) + Across(RootBorder.Margin) + Across(RootBorder.BorderThickness)));
            AnimationsBox.IsChecked = AnimationSwitch.On;
            AnimationsBox.Click += (_, _) => AnimationSwitch.On = AnimationsBox.IsChecked == true;
            Loaded += (_, _) => Anim.FadeIn(RootBorder);
            Closing += (_, e) => { if (!e.Cancel && Anim.FadeOutAndClose(this, ref _leaving)) e.Cancel = true; };
            PreviewKeyDown += OnPreviewKeyDown;
        }

        private bool _leaving;

        // Esc closes through the Close button's IsCancel. Ctrl+, closes it as well, so the
        // shortcut that opened the dialog also puts it away.
        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.OemComma && Keyboard.Modifiers == ModifierKeys.Control)
            {
                e.Handled = true;
                Close();
            }
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();

        private static double Across(Thickness edge) => edge.Left + edge.Right;
    }
}
