using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using KillerBench.Features;
using KillerBench.Services;

namespace KillerBench.Shell
{
    /// <summary>
    /// APP-OWNED: KillerBench's side of the shared About core (Shell/About.cs). It holds the shell
    /// services the controller reports through, the wordmark link and the F12 toggle. The card's
    /// settings, the agent repair options among them, are in App Settings (Shell/AppSettings.cs).
    /// </summary>
    public partial class MainWindow
    {
        Window IShellServices.Window => this;
        string IShellServices.Loc(string key) => TryFindResource(key) as string ?? key;
        void IShellServices.SetStatus(string text) => Report(text);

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
            if (!_whatsNewClipFollowsTheme)
            {
                // The clip is a local value cut to one theme's corner, so a theme change cuts it again.
                _whatsNewClipFollowsTheme = true;
                Services.ThemeManager.ThemeChanged += () => Dispatcher.BeginInvoke(new System.Action(() => { SpaceWhatsNewNotes(); ClipWhatsNewNotes(); }),
                    System.Windows.Threading.DispatcherPriority.Background);
            }
            SpaceWhatsNewNotes();
            ClipWhatsNewNotes();
        }

        private bool _whatsNewClipFollowsTheme;

        /// <summary>KillerPDF's header: it copies the title bar, whose 27px icon sits 4px down and hangs
        /// past the 29px bar into the toolbar. The card has no toolbar, so the notes pane drops to leave
        /// the same gap under the icon as over it. The card has no 98SE caption band, so 98SE keeps the
        /// title bar's 16px icon and plain name, and its logo margin's 2px top counts in the gap.</summary>
        private void SpaceWhatsNewNotes()
        {
            double bar = TryFindResource("TitleBarHeight") is double b ? b : 29;
            double icon = TryFindResource("TitleIconSize") is double i ? i : 27;
            double inset = TryFindResource("TitleLogoMargin") is Thickness m ? m.Top - m.Bottom : 0;
            double shift = TryFindResource("TitleLogoTransform") is TranslateTransform t ? t.Y : 0;
            double above = (bar - icon) / 2 + inset / 2 + shift;
            if (WhatsNewMark.HasPiece && Controls.AppMark.Art is { } art)
                // The icon and the name in one piece center the icon on the bar, and what hangs below it counts too.
                (above, icon) = (System.Math.Max(0, bar / 2 - art.Middle + art.Whole.Y), art.Whole.Height);
            double top = System.Math.Max(0, System.Math.Round(above + icon + above - bar));
            WhatsNewNotes.Margin = new Thickness(4, top, 4, 4);
            // The choice and Got it center on the whole band down to the notes, not on the bar alone.
            WhatsNewActions.Margin = new Thickness(0, 0, 0, -top);
        }

        private void WhatsNewNotesClip_SizeChanged(object sender, SizeChangedEventArgs e) => ClipWhatsNewNotes();

        /// <summary>A Border's CornerRadius never clips its children, and the notes' ScrollViewer
        /// clips square, so lines scrolling under the top and bottom edges painted over the rounded
        /// corners. The clip follows the pane's inner edge: the theme's corner less the 1px border.</summary>
        private void ClipWhatsNewNotes()
        {
            double width = WhatsNewNotesClip.ActualWidth, height = WhatsNewNotesClip.ActualHeight;
            if (width <= 0 || height <= 0) return;
            double corner = TryFindResource("PanelCornerRadius") is CornerRadius r ? r.TopLeft : 0;
            double radius = System.Math.Max(0, corner - 1);
            WhatsNewNotesClip.Clip = new RectangleGeometry(new Rect(0, 0, width, height), radius, radius);
        }

        /// <summary>The icon and the name in one piece take the card's whole width, with the description under them.
        /// 98SE and a contrast theme keep the icon beside both. The piece has another size than the name in letters,
        /// so this runs whenever one takes the other's place.</summary>
        private void AboutMark_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            bool piece = AboutMark.HasPiece;
            AboutIcon.Visibility = piece ? Visibility.Collapsed : Visibility.Visible;
            AboutDescription.Margin = new Thickness(0, piece ? 12 : 0, 0, 0);
        }

        private void OnAboutWebsite(object sender, MouseButtonEventArgs e)
        {
            WebLink.Open("https://killerbench.net");
            e.Handled = true;
        }
    }
}
