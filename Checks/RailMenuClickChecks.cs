using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using KillerBench.Shell;
using static BenchWindow;

/// <summary>The theme and language buttons open their menu and close it again. The clicks are the messages Windows sends, which go to
/// whichever window holds the mouse: the press that closes an open menu reaches the button too, and must not open it again.</summary>
internal static class RailMenuClickChecks
{
    internal static int Run()
    {
        using var desk = new FakeDesk();
        return BenchWindow.Run(desk, window =>
        {
            window.Left = window.Top = 0;
            window.Activate();
            Pump(200);
            foreach (string name in new[] { "ThemeButton", "LangButton" }) OpensAndCloses(window, name);
        }, "A second click on the theme or language button closes its menu, and the next one opens it again.");
    }

    private static void OpensAndCloses(MainWindow window, string name)
    {
        var button = Named<Button>(window, name);
        var page = Named<FrameworkElement>(window, "LeftPanel");
        foreach (bool right in new[] { false, true })
        {
            string click = name + (right ? ", right click" : ", click");
            Press(button, button, right);
            Expect(Open(button), click + ": the first opens the menu.");
            Press(button, button, right);
            Expect(!Open(button), click + ": the second closes it.");
            Press(button, button, right);
            Expect(Open(button), click + ": the third opens it again.");
            Press(page, button);
            Expect(!Open(button), click + ": a click elsewhere closes it.");
            Press(button, button, right);
            Expect(Open(button), click + ": the next one on the button opens it.");
            Press(button, button, right);
            Expect(!Open(button), click + ": and another closes it.");
            if (Open(button)) button.ContextMenu.IsOpen = false;
            Pump(250);
        }
    }

    private static bool Open(Button button) => button.ContextMenu is { IsOpen: true };

    private static void Press(FrameworkElement on, Button opener, bool right = false)
    {
        // A button that is pressed while a menu holds the mouse takes it over until the release. WPF can't do that without a pointer
        // to read, and the hidden desktop has none, so there the button clicks on the press.
        if (on is Button button) button.ClickMode = Open(opener) ? ClickMode.Press : ClickMode.Release;
        Send(on, down: true, right);
        Send(on, down: false, right);
        if (Open(opener)) HoldMouse(opener.ContextMenu);
    }

    /// <summary>An open menu holds the mouse. WPF gives up on that when it can't read the pointer, so the menu gets it here once its own
    /// window has seen the mouse.</summary>
    private static void HoldMouse(ContextMenu menu)
    {
        nint popup = ((HwndSource)(PresentationSource.FromVisual(menu) ?? throw new InvalidOperationException("The menu has no window."))).Handle;
        SendMessageW(popup, 0x0200, 0, Place(popup, Find<RadioButton>(menu).First(row => row.IsVisible)));
        (typeof(MenuBase).GetProperty("IsMenuMode", Any) ?? throw new InvalidOperationException("WPF's menu has no IsMenuMode.")).SetValue(menu, true);
        Mouse.Capture(menu, CaptureMode.SubTree);
        Pump(250);
        if (Mouse.Captured != menu) throw new InvalidOperationException("The menu doesn't hold the mouse, so a click outside it means nothing.");
    }

    private static void Send(FrameworkElement on, bool down, bool right)
    {
        nint held = GetCapture(), to = held != 0 ? held : new WindowInteropHelper(Window.GetWindow(on)).Handle;
        nint place = Place(to, on);
        int button = right ? 2 : 1;
        SendMessageW(to, 0x0200, down ? 0 : button, place);
        // WPF asks the thread's key state which buttons are held.
        var keys = new byte[256];
        keys[button] = (byte)(down ? 0x80 : 0);
        SetKeyboardState(keys);
        SendMessageW(to, (right ? 0x0204 : 0x0201) + (down ? 0 : 1), down ? button : 0, place);
        Pump(250);
    }

    /// <summary>The middle of an element, as a mouse message to the given window carries it.</summary>
    private static nint Place(nint window, FrameworkElement on)
    {
        Point at = on.PointToScreen(new Point(on.ActualWidth / 2, on.ActualHeight / 2));
        var client = new NativePoint { X = (int)at.X, Y = (int)at.Y };
        ScreenToClient(window, ref client);
        return (client.Y << 16) | (client.X & 0xFFFF);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint { public int X, Y; }
    [DllImport("user32.dll")]
    private static extern nint GetCapture();
    [DllImport("user32.dll")]
    private static extern bool ScreenToClient(nint window, ref NativePoint point);
    [DllImport("user32.dll")]
    private static extern bool SetKeyboardState(byte[] keys);
    [DllImport("user32.dll")]
    private static extern nint SendMessageW(nint window, int message, nint wParam, nint lParam);
}
