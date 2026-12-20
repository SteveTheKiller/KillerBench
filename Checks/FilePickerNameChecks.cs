using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using KillerBench.Controls;
using KillerBench.Services;

// Every label in the file dialog that ends a long text in "...", with every kind of name, in windows of both
// directions. It runs in the real dialog, laid out without a window.
internal static class FilePickerNameChecks
{
    private const string Arabic = "\u062A\u0642\u0631\u064A\u0631", ArabicWords = " \u0627\u0644\u062A\u0634\u062E\u064A\u0635 \u0627\u0644\u0637\u0648\u064A\u0644 \u062C\u062F\u0627 \u0644\u0644\u062C\u0647\u0627\u0632 \u0627\u0644\u062B\u0627\u0646\u064A \u0641\u064A \u0627\u0644\u0645\u062E\u062A\u0628\u0631",
        Hebrew = "\u05D3\u05D5\u05D7", HebrewWords = " \u05D0\u05D1\u05D7\u05D5\u05DF \u05D0\u05E8\u05D5\u05DA \u05DE\u05D0\u05D5\u05D3 \u05E9\u05DC \u05D4\u05DE\u05DB\u05E9\u05D9\u05E8 \u05D4\u05E9\u05E0\u05D9 \u05D1\u05DE\u05E2\u05D1\u05D3\u05D4";

    // The kind, its short and long forms, and the side its dots belong on in a left-to-right and a right-to-left window.
    private static readonly (string Kind, string Short, string Long, string Dots)[] Names =
    [
        ("English", "Report", "Quarterly diagnostic evidence" + Again(" from the second attempt of the second machine"), "RR"),
        // Cut off inside the part that reads the other way, a name keeps the window's order.
        ("English, then Arabic", "Report " + Arabic, "Report " + Arabic + Again(ArabicWords), "RL"),
        ("Arabic, then English", Arabic + " report", Arabic + Again(" from the second attempt of the second machine"), "RL"),
        ("English with Arabic inside", "Report " + Arabic + " two", "Report " + Arabic + Again(" from the second attempt of the second machine"), "RR"),
        ("Arabic", Arabic, Arabic + Again(ArabicWords), "LL"),
        ("Arabic.pdf", Arabic + ".pdf", Arabic + Again(ArabicWords) + ".pdf", "LL"),
        ("Arabic with English inside", Arabic + " PDF " + Arabic, Arabic + " PDF" + Again(ArabicWords), "LL"),
        ("Arabic with digits", Arabic + " 2026", Arabic + " 2026" + Again(ArabicWords), "LL"),
        ("digits, then Arabic.pdf", "2026 " + Arabic + ".pdf", "2026 " + Arabic + Again(ArabicWords) + ".pdf", "LL"),
        ("Hebrew", Hebrew, Hebrew + Again(HebrewWords), "LL"),
        ("Hebrew.docx", Hebrew + ".docx", Hebrew + Again(HebrewWords) + ".docx", "LL"),
        ("digits", "20261213_184500", "20261213_184500" + Again("_20261214_193000_20261215_203000"), "RR"),
        ("digits.pdf", "20261213_18.pdf", "20261213_184500" + Again("_20261214_193000_20261215_203000") + ".pdf", "RR"),
        // Windows sets parts made of Arabic digits from right to left in either window.
        ("Arabic digits", "\u0662\u0660\u0662\u0666_\u0661\u0662", "\u0662\u0660\u0662\u0666" + Again("_\u0661\u0662_\u0661\u0663_\u0661\u0668_\u0664\u0665"), "LL"),
    ];
    private static string Again(string words) => string.Concat(Enumerable.Repeat(words, 8));

    private static readonly string[] Labels = ["list view", "icon view", "details view", "places", "recent folders", "file type", "selected name", "selection details"];

    public static string? Run()
    {
        var faults = new List<string>();
        int cases = 0;
        foreach (var window in new[] { FlowDirection.LeftToRight, FlowDirection.RightToLeft })
            foreach (string label in Labels)
                foreach (var (kind, small, large, dots) in Names)
                {
                    cases++;
                    using var stage = new Stage(label, large, window);
                    string what = $"{label}, {(window == FlowDirection.LeftToRight ? "left-to-right" : "right-to-left")} window, {kind}";
                    if (stage.CutOff(dots[window == FlowDirection.LeftToRight ? 0 : 1]) is { } fault) faults.Add($"{what}: {fault}");
                    // The same row reused for a short name goes back to the window's own order, and then to a cut-off one again.
                    stage.Rename(small);
                    if (stage.Fits(kind.StartsWith("digits", StringComparison.Ordinal) && !kind.Contains("Arabic") || kind == "English" ? FlowDirection.LeftToRight
                        : kind is "Arabic" or "Arabic with digits" or "Arabic digits" or "Hebrew" ? FlowDirection.RightToLeft : window) is { } wrong) faults.Add($"{what}, short: {wrong}");
                    stage.Rename(large);
                    if (stage.CutOff(dots[window == FlowDirection.LeftToRight ? 0 : 1]) is { } again) faults.Add($"{what}, after a short one: {again}");
                }
        faults.AddRange(FollowsItsRoom());
        faults.AddRange(TreeNamesAreWhole());
        return faults.Count == 0 ? null : $"Names in the file dialog, {faults.Count} faults in {cases} combinations:\n" + string.Join("\n", faults);
    }

    // A name starts or stops being cut off as its window or its text grows and shrinks, and turning it settles at once.
    private static IEnumerable<string> FollowsItsRoom()
    {
        string name = Arabic + ArabicWords + ".pdf";
        foreach (string label in new[] { "details view", "selected name" })
        {
            using var stage = new Stage(label, name, FlowDirection.LeftToRight);
            double narrow = label == "details view" ? 560 : 400;
            foreach (var (width, size, cutOff) in new[] { (1600.0, 12.0, false), (narrow, 12, true), (1600, 12, false), (1600, 100, true), (1600, 12, false), (narrow, 12, true) })
            {
                stage.Width = width;
                stage.Label.FontSize = size;
                int sizes = 0, turns = 0;
                SizeChangedEventHandler count = (_, _) => sizes++;
                var direction = System.ComponentModel.DependencyPropertyDescriptor.FromProperty(FrameworkElement.FlowDirectionProperty, typeof(TextBlock));
                EventHandler turned = (_, _) => turns++;
                var text = stage.Label;
                text.SizeChanged += count; direction.AddValueChanged(text, turned);
                stage.Arrange();
                text.SizeChanged -= count; direction.RemoveValueChanged(text, turned);
                string what = $"{label}, Arabic.pdf at {width:0} wide and {size:0} high";
                if ((cutOff ? stage.CutOff('L') : stage.Fits(FlowDirection.LeftToRight)) is { } fault) yield return $"{what}: {fault}";
                if (turns > 1 || sizes > 2) yield return $"{what}: one layout changed its direction {turns} times and its size {sizes} times.";
            }
        }
    }

    // The folder tree scrolls sideways, so its names are never cut off. Digits still keep their order there.
    private static IEnumerable<string> TreeNamesAreWhole()
    {
        foreach (var window in new[] { FlowDirection.LeftToRight, FlowDirection.RightToLeft })
            foreach (var (kind, _, large, _) in Names)
            {
                using var stage = new Stage("folder tree", large, window);
                if (stage.Runs().Any(run => IsDots(run.Text))) yield return $"folder tree, {window}, {kind}: the name is cut off.";
                if (kind == "digits" && stage.Label.FlowDirection != FlowDirection.LeftToRight) yield return $"folder tree, {window}, {kind}: the parts are in the wrong order.";
            }
    }

    // One full stop on its own belongs to an ending such as ".pdf".
    private static bool IsDots(string text) => text.Trim() is "\u2026" or "...";

    internal sealed class Stage : IDisposable
    {
        private readonly FileDialog picker = new();
        private readonly string label;
        private readonly FrameworkElement screen;
        private string name = "";
        public double Width = 720;

        public Stage(string label, string name, FlowDirection window)
        {
            this.label = label;
            var content = (FrameworkElement)picker.Content;
            if (label == "recent folders")
            {
                var popup = (Popup)picker.FindName("RecentsPopup");
                content = (FrameworkElement)popup.Child;
                popup.Child = null;
                content.Width = 320;   // it follows the path box, which isn't on this stage
            }
            else picker.Content = null;
            // The outer border reads left to right, so its coordinates are the ones on the screen.
            screen = new Border { FlowDirection = FlowDirection.LeftToRight, Child = new Border { FlowDirection = window, Child = content } };
            foreach (object key in picker.Resources.Keys) screen.Resources[key] = picker.Resources[key];
            if (label is "icon view" or "details view" or "list view")
                ((Button)picker.FindName(label == "icon view" ? "ViewIconsBtn" : label == "list view" ? "ViewListBtn" : "ViewDetailsBtn")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            foreach (object key in picker.Resources.Keys) screen.Resources[key] = picker.Resources[key];
            Rename(name);
        }

        public TextBlock Label { get; private set; } = null!;

        // A name changes in the label that already shows one, as a recycled row or the line beside the buttons does.
        public void Rename(string next)
        {
            name = next;
            var entry = new PickerEntry(next, @"C:\x", false, 1, DateTime.MinValue);
            FrameworkElement? box = null;
            switch (label)
            {
                case "places": Fill("PlacesList", new PickerPlace(next, @"C:\x")); break;
                case "recent folders": Fill("RecentsList", next); break;
                case "file type":
                    var combo = (ComboBox)picker.FindName("FilterCombo");
                    box = combo;
                    combo.Items.Clear(); combo.Items.Add(next); combo.SelectedIndex = 0;
                    break;
                case "selected name":
                    var files = (ListBox)picker.FindName("FileList");
                    files.ItemsSource = new[] { entry };
                    files.SelectedIndex = 0;
                    box = (FrameworkElement)picker.FindName("SelName");
                    break;
                case "selection details":
                    // Sizes, counts and the reason a folder can't be read, which Windows words in its own language.
                    box = (TextBlock)picker.FindName("SelMeta");
                    ((TextBlock)box).Text = next;
                    break;
                case "folder tree":
                    var tree = (TreeView)picker.FindName("FolderTreeCtl");
                    tree.Visibility = Visibility.Visible;
                    tree.Height = 80;
                    box = tree;
                    tree.ItemsSource = new[] { new FolderNode(@"C:\x", next, false) };
                    break;
                default: Fill("FileList", entry); break;
            }
            Arrange();
            Label = box as TextBlock ?? Descendants(box!).OfType<TextBlock>().First(text => text.Text.Contains(name, StringComparison.Ordinal));

            void Fill(string list, object item)
            {
                var rows = (ListBox)picker.FindName(list);
                box = rows;
                if (rows.ItemContainerGenerator.ContainerFromIndex(0) is ListBoxItem row) { row.DataContext = item; row.Content = item; }
                else rows.ItemsSource = new[] { item };
            }
        }

        public void Arrange()
        {
            screen.Measure(new Size(Width, 520));
            screen.Arrange(new Rect(0, 0, Width, 520));
            screen.UpdateLayout();
        }

        public (Rect Place, string Text)[] Runs()
        {
            var runs = new List<(Rect Place, string Text)>();
            Collect(VisualTreeHelper.GetDrawing(Label), Matrix.Identity);
            var toScreen = Label.TransformToAncestor(screen);
            return runs.Select(run => (toScreen.TransformBounds(run.Place), run.Text)).ToArray();

            void Collect(Drawing? drawing, Matrix matrix)
            {
                if (drawing is DrawingGroup group)
                {
                    if (group.Transform is { } transform) matrix = transform.Value * matrix;
                    foreach (var child in group.Children) Collect(child, matrix);
                }
                else if (drawing is GlyphRunDrawing glyphs && !glyphs.Bounds.IsEmpty)   // a space draws nothing
                    runs.Add((Rect.Transform(glyphs.Bounds, matrix), string.Concat(glyphs.GlyphRun.Characters ?? [])));
            }
        }

        /// <summary>What is wrong with a label that must end in its dots on one side, "L" or "R", with its beginning on the other.</summary>
        public string? CutOff(char side)
        {
            var runs = Runs();
            if (runs.Length == 0) return "the label draws nothing.";
            // The dots end at the baseline and the letters go below it.
            double bottom = runs.Max(run => run.Place.Bottom), slack = Label.FontSize / 2;
            var last = runs.Where(run => run.Place.Bottom > bottom - slack).ToArray();
            var dots = last.Where(run => IsDots(run.Text)).ToArray();
            var words = last.Where(run => run.Text.Any(char.IsLetterOrDigit)).ToArray();
            if (dots.Length != 1 || words.Length == 0) return $"expected a cut-off line with its dots, found {string.Join(" | ", last.Select(run => run.Text))}.";
            // Arabic ink reaches into the space beside it, so the middles are compared.
            bool right = Middle(dots[0].Place) > words.Max(run => Middle(run.Place)), left = Middle(dots[0].Place) < words.Min(run => Middle(run.Place));
            static double Middle(Rect place) => place.Left + place.Width / 2;
            if (side == 'R' ? !right : !left) return $"the dots are {(right ? "on the right" : left ? "on the left" : "inside the name")}.";
            var lettered = runs.Where(run => run.Text.Any(char.IsLetterOrDigit)).ToArray();
            double top = lettered.Min(run => run.Place.Bottom);
            var first = lettered.Where(run => run.Place.Bottom < top + slack).OrderBy(run => run.Place.Left).ToArray();
            string start = new(name.TakeWhile(char.IsLetterOrDigit).Take(3).ToArray()), edge = (side == 'R' ? first[0] : first[^1]).Text;
            return edge.Contains(start, StringComparison.Ordinal) || edge.Contains(new string(start.Reverse().ToArray()), StringComparison.Ordinal) || label == "selection details"
                ? null : $"the line starts with \"{edge}\".";
        }

        public string? Fits(FlowDirection direction) => Runs().Any(run => IsDots(run.Text)) ? "the name must fit."
            : Label.FlowDirection != direction ? $"it must read {direction}, not {Label.FlowDirection}." : null;

        public void Dispose() => picker.Close();
    }

    internal static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        yield return parent;
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
            foreach (var child in Descendants(VisualTreeHelper.GetChild(parent, index))) yield return child;
    }
}
