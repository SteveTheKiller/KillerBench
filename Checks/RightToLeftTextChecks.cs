using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using KillerBench.Controls;

/// <summary>
/// Short texts with a symbol at one end, such as "(Ctrl+,)", read in the same order in both window directions.
/// Each one is drawn without a window, and what stands on the screen is read back from left to right.
/// </summary>
internal static class RightToLeftTextChecks
{
    public static string? Run()
    {
        var faults = new List<string>();
        foreach (var window in new[] { FlowDirection.LeftToRight, FlowDirection.RightToLeft })
        {
            string where = window == FlowDirection.LeftToRight ? "left-to-right window" : "right-to-left window";
            foreach (var (keys, lines) in new[]
            {
                ("Ctrl+S", "(Ctrl+S)"), ("Ctrl+,", "(Ctrl+,)"), ("Ctrl++", "(Ctrl++)"), ("Ctrl+[", "(Ctrl+[)"),
                ("Ctrl+Alt+Shift+O", "(Ctrl+Alt+|Shift+O)")
            })
            {
                var tile = new Button { Content = "", Tag = "Tile", Style = (Style)Application.Current.FindResource("CardQuickButton") };
                AutomationProperties.SetAcceleratorKey(tile, keys);
                Place(tile, window);
                string shown = Shown((TextBlock)tile.Template.FindName("Shortcut", tile));
                if (shown != lines) faults.Add($"card tile, {where}, {keys}: it reads \"{shown}\".");
            }

            foreach (var (language, volume) in new[] { ("English", "Backup"), ("Arabic", "\u0646\u0633\u062E\u0629"), ("Hebrew", "\u05D2\u05D9\u05D1\u05D5\u05D9") })
            {
                using var tree = new FilePickerNameChecks.Stage("folder tree", FolderNode.DriveLabel("C:", volume), window);
                string shown = Shown(tree.Label);
                if (!shown.Contains("(C:)", StringComparison.Ordinal)) faults.Add($"drive with a name in {language}, {where}: it reads \"{shown}\".");
            }
        }
        return faults.Count == 0 ? null : $"Texts in both window directions, {faults.Count} faults:\n" + string.Join("\n", faults);
    }

    private static void Place(FrameworkElement element, FlowDirection window)
    {
        // The outer border reads left to right, so its coordinates are the ones on the screen.
        var screen = new Border { FlowDirection = FlowDirection.LeftToRight, Child = new Border { FlowDirection = window, Child = element } };
        screen.Measure(new Size(500, 120));
        screen.Arrange(new Rect(0, 0, 500, 120));
        screen.UpdateLayout();
    }

    // The label's letters and symbols from left to right, without spaces, with "|" between its lines.
    internal static string Shown(TextBlock label)
    {
        var runs = new List<(Rect Place, string Text)>();
        Collect(VisualTreeHelper.GetDrawing(label), Matrix.Identity);
        DependencyObject root = label;
        while (VisualTreeHelper.GetParent(root) is { } parent) root = parent;
        var toScreen = label.TransformToAncestor((Visual)root);
        return string.Join("|", runs.Select(run => (Place: toScreen.TransformBounds(run.Place), run.Text))
            .GroupBy(run => Math.Round(run.Place.Top / label.FontSize)).OrderBy(line => line.Key)
            .Select(line => string.Concat(line.OrderBy(run => run.Place.Left).Select(run => run.Text)).Replace(" ", "")));

        void Collect(Drawing? drawing, Matrix matrix)
        {
            if (drawing is DrawingGroup group)
            {
                if (group.Transform is { } transform) matrix = transform.Value * matrix;
                foreach (var child in group.Children) Collect(child, matrix);
            }
            else if (drawing is GlyphRunDrawing { GlyphRun: { } glyphs })
            {
                // The line's own box, so a comma and a letter beside it count as one line.
                var box = glyphs.ComputeAlignmentBox();
                box.Offset(glyphs.BaselineOrigin.X, glyphs.BaselineOrigin.Y);
                var characters = (glyphs.Characters ?? []).Where(c => c is not ('\u200E' or '\u200F'));
                // A run that reads right to left has its last character first on the screen, and its brackets face the other way.
                runs.Add((Rect.Transform(box, matrix), string.Concat((glyphs.BidiLevel & 1) == 0 ? characters : characters.Reverse().Select(Mirrored))));
            }
        }

        static char Mirrored(char c) => c switch { '(' => ')', ')' => '(', '[' => ']', ']' => '[', _ => c };
    }
}
