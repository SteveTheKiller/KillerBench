using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KillerBench.Controls;
using KillerBench.Engine.Core.Checks;

namespace KillerBench.Shell;

// The verdict and the table with one row for every check, as every report shows them on both systems.
public partial class MainWindow
{
    private static (string Headline, string Explain, string Tone) VerdictWords(ResultsTable table, int fixable, string title)
    {
        int problems = table.Count(CheckStatus.Problem), unknown = table.Count(CheckStatus.Incomplete);
        string cutOff = table.Stopped ? " " + LocalizedText.Of(ScanText.CutOff) : "";
        return table.Verdict switch
        {
            ResultsVerdict.Problems => (
                problems == 1 ? LocalizedText.Get("Str_Results_OneProblem") : LocalizedText.Format("Str_Results_Problems", problems),
                (fixable == 0 ? LocalizedText.Get("Str_Results_CantFix")
                    : fixable < problems ? LocalizedText.Format("Str_Results_CanFixSome", fixable)
                    : LocalizedText.Get(problems == 1 ? "Str_Results_CanFixAll" : "Str_Results_CanFixAllMany")) + cutOff,
                fixable > 0 ? "StatusFixTextBrush" : "StatusLookTextBrush"),
            ResultsVerdict.Fixed => (LocalizedText.Get("Str_Results_Fixed"), LocalizedText.Get("Str_Results_FixedDetail"), "StatusClearTextBrush"),
            ResultsVerdict.Incomplete => (
                LocalizedText.Get("Str_Results_Incomplete"),
                unknown == 0 ? LocalizedText.Format("Str_Ui_Stopped", title)
                    : (unknown == 1 ? LocalizedText.Get("Str_Results_IncompleteDetailOne") : LocalizedText.Format("Str_Results_IncompleteDetail", unknown)) + cutOff,
                "TextBrush"),
            // What only tells something hasn't passed anything, and "0 passed" would read like a failure.
            _ => (LocalizedText.Get("Str_Results_AllGood"),
                table.Count(CheckStatus.Healthy) is > 0 and var passed ? LocalizedText.Format("Str_Results_AllGoodDetail", passed) : LocalizedText.Get("Str_Results_AllGoodNoCount"),
                "StatusClearTextBrush")
        };
    }

    // The verdict is a line of type on the pane, not a box. Its tone is in the words.
    private static void AddVerdict(StackPanel host, (string Headline, string Explain, string Tone) words, string title, DateTimeOffset startedUtc, bool dated = false)
    {
        var big = Body(words.Headline, 17, new Thickness(0, 0, 0, 2));
        big.FontWeight = FontWeights.SemiBold;
        big.SetResourceReference(TextBlock.ForegroundProperty, words.Tone);
        host.Children.Add(big);
        host.Children.Add(Body(words.Explain, 13, new Thickness(0, 0, 0, 2)));
        host.Children.Add(Body(LocalizedText.Format("Str_Results_Checked", title,
            startedUtc.ToLocalTime().ToString(dated ? "g" : "t", CultureInfo.CurrentCulture)), 12, new Thickness(0, 0, 0, 6), "MutedTextBrush"));
    }

    // Every check the run made, one row each, in the family table look: a cut piece for each heading, and every other row a strip with slanted ends.
    // The state word carries the tone. The last column appears only when a row has a next step to name or something to offer.
    // What it offers stands first there, and what a person can do by hand comes under it.
    private static Grid BuildResultsTable(IReadOnlyList<CheckResult> rows, Func<string, string> name, Func<string, string> detail, Func<CheckResult, string?>? nextHint = null, Func<CheckResult, FrameworkElement?>? offer = null)
    {
        FrameworkElement?[] offers = [.. rows.Select(row => offer?.Invoke(row))];
        bool steps = rows.Any(row => row.Next is not null) || offers.Any(offered => offered is not null);
        var table = new Grid { Tag = "ResultsTable", Margin = new Thickness(0, 0, 0, 8) };
        table.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MinWidth = 96 });
        table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });
        table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.6, GridUnitType.Star) });
        if (steps) table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) });

        table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        string[] titles = ["Str_Results_ColumnStatus", "Str_Results_ColumnCheck", "Str_Results_ColumnResult", "Str_Report_NextStep"];
        for (int column = 0; column < table.ColumnDefinitions.Count; column++)
        {
            // Nothing happens on a click here, so the piece has the grain and doesn't rise. In 98SE and a contrast theme the faces
            // side by side are one strip with a line under it.
            var head = new HeadFace { IsEnabled = false, BorderThickness = new Thickness(0, 0, 0, 1) };
            head.SetResourceReference(Border.BackgroundProperty, "TableHeaderBrush");
            head.SetResourceReference(Border.BorderBrushProperty, "HeaderLineBrush");
            head.SetResourceReference(MinHeightProperty, "TableHeadMinHeight");
            Grid.SetColumn(head, column);
            table.Children.Add(head);
            Cell(table, 0, column, LocalizedText.Get(titles[column]), 11, "TableHeadTextBrush").VerticalAlignment = VerticalAlignment.Center;
        }

        for (int index = 0; index < rows.Count; index++)
        {
            var result = rows[index];
            int row = index + 1;
            table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            // The place in the list picks the strip's ends.
            var strip = new RowStrip { Row = index };
            strip.SetResourceReference(Border.BackgroundProperty, index % 2 == 0 ? "TableRowBrush" : "GridRowAltBrush");
            Grid.SetRow(strip, row);
            Grid.SetColumnSpan(strip, table.ColumnDefinitions.Count);
            table.Children.Add(strip);
            (string state, string brush) = result.Status switch
            {
                CheckStatus.Problem when result.CanFix => ("Str_Results_StateFix", "StatusFixTextBrush"),
                CheckStatus.Problem => ("Str_Results_StateLook", "StatusLookTextBrush"),
                CheckStatus.Incomplete => ("Str_Results_StateUnknown", "StatusQuietTextBrush"),
                CheckStatus.Healthy => ("Str_Choice_CheckState_Clear", "StatusClearTextBrush"),
                _ => ("Str_Choice_CheckState_Information", "StatusQuietTextBrush")
            };
            var status = Cell(table, row, 0, LocalizedText.Get(state), 12, brush);
            status.TextWrapping = TextWrapping.NoWrap;
            status.FontWeight = FontWeights.SemiBold;
            Cell(table, row, 1, LocalizedText.Of(name(result.Title)), 12.5, "TextBrush").FontWeight = FontWeights.SemiBold;
            Cell(table, row, 2, LocalizedText.Of(detail(result.Detail)), 12.5, "TextBrush");
            if (offers[index] is { } offered)
            {
                var both = new StackPanel();
                both.SetResourceReference(MarginProperty, "ResultsCellMargin");
                both.Children.Add(offered);
                if (result.Next is { } byHand) both.Children.Add(Body(LocalizedText.Of(byHand), 12, new Thickness(0, 6, 0, 0), "MutedTextBrush"));
                Grid.SetRow(both, row);
                Grid.SetColumn(both, 3);
                table.Children.Add(both);
            }
            else if (result.Next is { } next) Cell(table, row, 3, LocalizedText.Of(next), 12.5, "TextBrush").ToolTip = nextHint?.Invoke(result);
        }
        // What was found keeps the most room, also when the table is narrow.
        KeepWordsWhole(table, 1, 0.36);
        if (steps) KeepWordsWhole(table, 3, 0.25);
        return table;
    }

    // Names are one long word in some languages, and one that is broken in the middle looks like a mistake. So the column is as wide as
    // its longest word, but never wider than its share of what the state leaves over.
    private static void KeepWordsWhole(Grid table, int column, double share)
    {
        TextBlock[] cells = [.. table.Children.OfType<TextBlock>().Where(cell => Grid.GetColumn(cell) == column)];
        double longest = 0;
        object? font = null;
        table.SizeChanged += (_, _) => Fit();
        // A report is measured before it is in the window, and only there it gets the window's font and its way to set letters.
        table.Loaded += (_, _) => Fit();

        void Fit()
        {
            var now = (cells[0].FontFamily, TextOptions.GetTextFormattingMode(cells[0]));
            if (!Equals(font, now)) (font, longest) = (now, cells.Max(LongestWord) + 17);
            table.ColumnDefinitions[column].MinWidth = Math.Min(longest, Math.Max(0, Math.Floor((table.ActualWidth - table.ColumnDefinitions[0].ActualWidth) * share)));
        }
    }

    private static double LongestWord(TextBlock cell)
    {
        double longest = 0;
        foreach (System.Text.RegularExpressions.Match word in Unbroken().Matches(cell.Text ?? ""))
        {
            var alone = new TextBlock { Text = word.Value, FontFamily = cell.FontFamily, FontSize = cell.FontSize, FontWeight = cell.FontWeight };
            TextOptions.SetTextFormattingMode(alone, TextOptions.GetTextFormattingMode(cell));
            alone.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            longest = Math.Max(longest, alone.DesiredSize.Width);
        }
        return Math.Ceiling(longest);
    }

    // A line may end after a hyphen, and between any two Chinese or Japanese characters.
    [System.Text.RegularExpressions.GeneratedRegex(@"[^\s\-\p{IsCJKUnifiedIdeographs}\p{IsHiragana}\p{IsKatakana}]+-?")]
    private static partial System.Text.RegularExpressions.Regex Unbroken();

    private static TextBlock Cell(Grid table, int row, int column, string text, double size, string brush)
    {
        var cell = Body(text, size, default, brush);
        cell.SetResourceReference(MarginProperty, "ResultsCellMargin");
        Grid.SetRow(cell, row);
        Grid.SetColumn(cell, column);
        table.Children.Add(cell);
        return cell;
    }
}
