// The Linux half of Shell/QuitShortcut.cs, whose commands are WPF's.
namespace KillerFamily.Shell
{
    /// <summary>Ctrl+Q runs the app's own close, as on Windows.</summary>
    public static class QuitShortcut
    {
        public static void Attach(Avalonia.Controls.Window window, Action requestQuit)
        {
            ArgumentNullException.ThrowIfNull(window);
            ArgumentNullException.ThrowIfNull(requestQuit);
            window.AddHandler(InputElement.KeyDownEvent, (_, e) =>
            {
                if (e.Key != Key.Q || e.KeyModifiers != KeyModifiers.Control) return;
                e.Handled = true;
                requestQuit();
            }, RoutingStrategies.Tunnel);
        }
    }
}
