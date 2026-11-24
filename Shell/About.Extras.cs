using System.Windows;
using System.Windows.Input;
using KillerBench.Features;
using KillerBench.Services;

namespace KillerBench.Shell
{
    /// <summary>
    /// APP-OWNED: KillerBench's side of the shared About core (Shell/About.cs). It holds the shell
    /// services the controller reports through, the wordmark link, the F12 toggle, and the agent
    /// repair settings refresh that runs each time the card opens.
    /// </summary>
    public partial class MainWindow
    {
        Window IShellServices.Window => this;
        string IShellServices.Loc(string key) => TryFindResource(key) as string ?? key;
        void IShellServices.SetStatus(string text) => Report(text);

        // The card shows the current agent repair settings, so they are read again before it fades in.
        partial void ShowingCard(ref bool handled) => RefreshAgentRepairSettings();

        // The What's new card (Shell/WhatsNew.cs) stays out of demo and screenshot runs and out of the
        // checks, which host the window in their own Application, the same as the startup update check.
        partial void SkipWhatsNew(ref bool skip) =>
            skip |= Application.Current is not App || App.DemoMode || App.ScreenshotMode;

        // Preferences are otherwise saved when the app closes, so the seen version and the box's
        // choice are written at once, as the theme's update check choice is (Services/AppTheme.cs).
        partial void WhatsNewRemembered() => Preferences.Save();

        // One card at a time: the shortcuts and About cards step aside for the What's new card.
        partial void ShowingWhatsNew()
        {
            if (ShortcutsOverlay.Visibility == Visibility.Visible) FadeOverlayOut(ShortcutsOverlay);
            if (AboutOverlay.Visibility == Visibility.Visible) FadeOverlayOut(AboutOverlay);
        }

        private void OnAboutWebsite(object sender, MouseButtonEventArgs e)
        {
            WebLink.Open("https://killerbench.net");
            e.Handled = true;
        }
    }
}
