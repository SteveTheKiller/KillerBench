// The window's card on a right click on the title bar and on Alt+Space, and the corner that sizes the window. No Linux desktop does either
// for a window that draws its own frame. The tiles are the family's (Shell/SystemMenu.cs).
using System.Windows.Input;
using KillerBench.Controls;

namespace KillerBench.Shell;

public partial class MainWindow
{
    private int armedCommand;

    private void InitializeSystemMenu()
    {
        CaptionBar.PointerReleased += (_, e) =>
        {
            if (e.InitialPressMouseButton != Avalonia.Input.MouseButton.Right || FindButtonAncestor(e.Source as DependencyObject)) return;
            e.Handled = true;
            ShowSystemMenu(e.GetPosition(this), keyboard: false);
        };
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.Escape && armedCommand != 0) { Arm(0); e.Handled = true; }
            else if (e.Key == Key.Space && e.KeyModifiers == KeyModifiers.Alt) { e.Handled = true; ShowSystemMenu(new Point(8, 36), keyboard: true); }
        }, RoutingStrategies.Tunnel);
        // Wayland only lets a window move or change its size while a button is held, so Move and Size take hold at the next press.
        AddHandler(PointerPressedEvent, (_, e) =>
        {
            int command = armedCommand;
            if (command == 0) return;
            Arm(0);
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
            e.Handled = true;
            if (command == SC_MOVE) { BeginMoveDrag(e); return; }
            var at = e.GetPosition(this);
            bool left = at.X < Bounds.Width / 2, top = at.Y < Bounds.Height / 2;
            BeginResizeDrag(top ? left ? WindowEdge.NorthWest : WindowEdge.NorthEast : left ? WindowEdge.SouthWest : WindowEdge.SouthEast, e);
        }, RoutingStrategies.Tunnel);
        // The dots are at the bottom left in a language that is read from the right.
        PointGrip();
        ResizeGrip.PropertyChanged += (_, e) => { if (e.Property == FlowDirectionProperty) PointGrip(); };
        ResizeGrip.PointerPressed += (_, e) =>
        {
            if (WindowState != WindowState.Normal || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
            e.Handled = true;
            BeginResizeDrag(GripOnLeft ? WindowEdge.SouthWest : WindowEdge.SouthEast, e);
        };
    }

    private bool GripOnLeft => ResizeGrip.FlowDirection == FlowDirection.RightToLeft;

    private void PointGrip() => ResizeGrip.Cursor = GripOnLeft ? Cursors.SizeNESW : Cursors.SizeNWSE;

    private void Arm(int command)
    {
        armedCommand = command;
        if (command == 0) ClearValue(CursorProperty);
        else Cursor = command == SC_MOVE ? Cursors.SizeAll : Cursors.SizeNWSE;
    }

    private void ShowSystemMenu(Point at, bool keyboard)
    {
        if (_sysMenu is { IsOpen: true }) _sysMenu.IsOpen = false;
        SystemMenuOpening();
        var menu = _sysMenu = BuildSystemMenu(WindowState == WindowState.Maximized);
        menu.PlacementTarget = this;
        menu.Placement = Avalonia.Controls.PlacementMode.AnchorAndGravity;
        menu.PlacementAnchor = Avalonia.Controls.Primitives.PopupPositioning.PopupAnchor.TopLeft;
        menu.PlacementGravity = Avalonia.Controls.Primitives.PopupPositioning.PopupGravity.BottomRight;
        menu.PlacementRectangle = new Rect(at, new Size(1, 1));
        if (keyboard && _sysMenuTiles is { } tiles)
            menu.Opened += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                if (menu.IsOpen) FindTiles(tiles).FirstOrDefault(tile => tile.IsEnabled && tile.IsVisible && tile.Focusable)?.Focus();
            }, Avalonia.Threading.DispatcherPriority.Input);
        menu.IsOpen = true;
        Anim.FadeIn(menu);
    }

    partial void AddSystemMenuTiles(List<List<KillerFamily.Controls.CardTile>> groups)
    {
        bool on = TabsInTitleWanted;
        groups[1].Add(new KillerFamily.Controls.CardTile(char.ConvertFromUtf32(0xE737), Loc("Str_Sys_TabsInTitle"), null, () => SetTabsInTitleBar(!on), false, true) { Checked = on, Id = "TabsInTitle" });
    }

    private void SendSysCommand(int command)
    {
        switch (command)
        {
            case SC_MINIMIZE: WindowState = WindowState.Minimized; break;
            case SC_MAXIMIZE: WindowState = WindowState.Maximized; break;
            case SC_RESTORE: WindowState = WindowState.Normal; break;
            case SC_CLOSE: Close(); break;
            default: Arm(command); break;
        }
    }
}
