using System.Windows;
using System.Windows.Controls;

namespace KillerBench.Controls;

/// <summary>Lays its children side by side: one in a row in a narrow pane, two in the normal one, three in a wide one. The children of a
/// row share its width, so no row ends with a hole. A row is as high as its highest child, and children that aren't shown take no room.</summary>
public sealed class ColumnsPanel : Panel
{
    private const double Gap = 6, TwoColumns = 520, ThreeColumns = 1080;

    private static int ColumnsAt(double width) => width >= ThreeColumns ? 3 : width >= TwoColumns ? 2 : 1;

    /// <summary>Shows everything if it fits into this height, otherwise as many full rows as fit. Where the next row is too high, the next
    /// children that are low enough take its place. Returns the height they take.</summary>
    /// <param name="gap">What may stay empty. Where more would, one row reaches over the end, and the page scrolls for it.</param>
    /// <param name="all">False when something had to be left out.</param>
    public double ShowRows(double width, double room, double gap, int atLeast, out bool all)
    {
        int columns = ColumnsAt(width);
        UIElement[] children = [.. Children.Cast<UIElement>()];
        // Only what can be seen has a height.
        foreach (var child in children) child.Visibility = Visibility.Visible;
        double used = Rows(children, columns).Sum(row => RowHeight(row, width));
        all = used <= room || children.Length <= atLeast * columns;
        if (all) return used;
        used = 0;
        List<UIElement> left = [.. children];
        for (int shown = 0; ; shown++)
        {
            UIElement[] row = [.. left.Take(columns)];
            if (row.Length < columns) break;
            if (shown >= atLeast && used + RowHeight(row, width) > room)
            {
                UIElement[] lower = [.. left.Where(child => used + RowHeight([child], Share(row, width)) <= room).Take(columns)];
                if (lower.Length == columns) row = lower;
                else if (room - used <= gap) break;
            }
            used += RowHeight(row, width);
            left.RemoveAll(row.Contains);
        }
        foreach (var child in left) child.Visibility = Visibility.Collapsed;
        return used;
    }

    // Four go into two rows of two and not into three and one.
    private static IEnumerable<UIElement[]> Rows(UIElement[] children, int columns)
    {
        int rows = (children.Length + columns - 1) / columns;
        for (int row = 0, at = 0; row < rows; row++)
        {
            int count = children.Length / rows + (row < children.Length % rows ? 1 : 0);
            yield return children[at..(at += count)];
        }
    }

    private IEnumerable<UIElement[]> ShownRows(double width) => Rows([.. Children.Cast<UIElement>().Where(child => child.Visibility != Visibility.Collapsed)], ColumnsAt(width));

    private static double Share(UIElement[] row, double width) => Math.Max(0, (width - Gap * (row.Length - 1)) / row.Length);

    private static double RowHeight(UIElement[] row, double width)
    {
        double height = 0;
        foreach (var child in row)
        {
            child.Measure(new Size(Share(row, width), double.PositiveInfinity));
            height = Math.Max(height, child.DesiredSize.Height);
        }
        return height;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        bool endless = double.IsInfinity(availableSize.Width);
        double width = endless ? ThreeColumns : availableSize.Width;
        return new Size(endless ? width : 0, ShownRows(width).Sum(row => RowHeight(row, width)));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double top = 0;
        foreach (var row in ShownRows(finalSize.Width))
        {
            double height = row.Max(child => child.DesiredSize.Height), left = 0, width = Share(row, finalSize.Width);
            foreach (var child in row) { child.Arrange(new Rect(left, top, width, height)); left += width + Gap; }
            top += height;
        }
        return finalSize;
    }
}
