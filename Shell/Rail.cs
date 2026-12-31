using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using KillerBench.Services;
using KillerFamily.Controls;

namespace KillerBench.Shell;

// The app buttons at the foot of the sidebar: a row under the full sidebar, a stack under the icon-only one. They have the family's
// three sizes (RailSizes.cs), picked from a right click on them or with Alt+Shift+Plus, Minus and 0.
public partial class MainWindow
{
    private const double RailGap = 4, StackGap = 10;
    private readonly ContextMenu railMenu = CardBuilder.Menu(300);

    private void InitializeRail()
    {
        SidebarRail.ContextMenu = railMenu;
        Controls.FlyoutPlacement.CloseOnSecondRightClick(SidebarRail);
        railMenu.PreviewKeyDown += (_, e) => { if (RailSizes.HandleKey(e)) railMenu.IsOpen = false; };
        // A tile's own click is still running when the size changes, so an open card gets its new marks once it is closed.
        railMenu.Closed += (_, _) => FillRailMenu();
        RailSizes.Changed += OnRailSize;
        ThemeManager.ThemeChanged += FadeRail;
        Closed += (_, _) => { RailSizes.Changed -= OnRailSize; ThemeManager.ThemeChanged -= FadeRail; };
        RailScroll.ScrollChanged += (_, _) => FadeRail();
        FillRailMenu();
    }

    partial void RailSizeKey(KeyEventArgs e) => RailSizes.HandleKey(e);

    private void OnRailSize()
    {
        RefreshSidebarWidth();
        FillRailMenu();
    }

    private void FillRailMenu()
    {
        if (railMenu.IsOpen) return;
        string title = Loc("Str_KS_RailSize");
        railMenu.Items.Clear();
        railMenu.Items.Add(CardBuilder.Header(title));
        railMenu.Items.Add(CardBuilder.Slot(CardBuilder.TileGroups(railMenu, title, new[] { RailSizes.Tiles(Loc).ToList() }), new Thickness(0)));
    }

    /// <summary>What the full sidebar needs for the buttons in a row, with the page's gap and line that its tabs reach over.</summary>
    private double RailRowWidth => 10 + RailButtons.Children.Count * (RailSizes.Button + RailGap) - RailGap + 9;

    private void ArrangeRail(bool compact)
    {
        var buttons = RailButtons.Children.OfType<Button>().ToList();
        int count = buttons.Count;
        double size = RailSizes.Button, gap = RailGap, shown = size;
        if (compact)
        {
            // Home and History take 86 with the room around them, and each area 32. The stack moves together where the areas would have to
            // scroll. Where even that leaves them less than four rows, the stack scrolls too.
            double free = ActualHeight > 0 ? (ActualHeight - barHeight - RootGrid.RowDefinitions[2].Height.Value - 8) / appScale - 86 - 16 : double.PositiveInfinity;
            gap = Math.Clamp(Math.Floor((free - CategoryList.Items.Count * 32) / count - size), RailGap, StackGap);
            shown = Math.Min(count * (size + gap) - gap, Math.Max(2 * size + gap, free - 4 * 32));
            railRoom = shown + gap;
        }
        else railRoom = size + 14;
        // Given outright: on Linux a scroller that is left to find its size can keep the last one, and then cuts the last button off.
        RailScroll.Height = shown - RailScroll.Margin.Top - RailScroll.Margin.Bottom;
        RailScroll.Width = (compact ? size : count * (size + gap) - gap) - RailScroll.Margin.Left - RailScroll.Margin.Right;
        RailButtons.Orientation = compact ? Orientation.Vertical : Orientation.Horizontal;
        foreach (var button in buttons)
            button.Margin = button == buttons[^1] ? new Thickness(0) : compact ? new Thickness(0, 0, 0, gap) : new Thickness(0, 0, gap, 0);
        // Stacked, they stand under the middle of the areas' icons. One less on the right, or the buttons hold the column wider than
        // 98SE's side tabs, which reach two lines into the page.
        SidebarRail.Margin = compact ? new Thickness(27 - size / 2, 0, -1, 4) : new Thickness(10, 0, -1, 10);
        FitRailSpacer();
    }

    // A stack that goes on past an end fades out there. 98SE has no fades.
    private void FadeRail()
    {
        double height = RailScroll.ViewportHeight, more = RailScroll.ScrollableHeight - RailScroll.VerticalOffset;
        // Gaps rounded to whole pixels can make a stack up to 2 longer than its room. The scroller reaches 4 past it, so nothing is hidden then.
        bool above = RailScroll.VerticalOffset > 2, below = more > 2;
        if (height <= 0 || !above && !below || TryFindResource("EdgeFadeOpacity") is double strength && strength <= 0)
        {
            RailScroll.OpacityMask = null;
            return;
        }
        double end = Math.Min(18 / height, 0.4);
        var fade = new LinearGradientBrush { StartPoint = GradientPoint.At(0, 0), EndPoint = GradientPoint.At(0, 1) };
        fade.GradientStops.Add(new GradientStop(above ? Colors.Transparent : Colors.Black, 0));
        fade.GradientStops.Add(new GradientStop(Colors.Black, end));
        fade.GradientStops.Add(new GradientStop(Colors.Black, 1 - end));
        fade.GradientStops.Add(new GradientStop(below ? Colors.Transparent : Colors.Black, 1));
        fade.Freeze();
        RailScroll.OpacityMask = fade;
    }
}
