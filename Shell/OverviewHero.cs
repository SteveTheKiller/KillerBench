using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using KillerBench.Controls;
using KillerBench.Engine.Core.Checks;
using KillerBench.Services;

namespace KillerBench.Shell;

// How a score is drawn: the gauge on Home, the three counts of an area, and the bar of states.
public partial class MainWindow
{
    private void RefreshOverviewHero(OverviewScore score)
    {
        OverviewGauge.Percent = score.CheckedPercent;
        string percent = score.CheckedPercent.ToString(CultureInfo.CurrentCulture) + "%";
        // In a right-to-left window the sign lands left of the number, as Arabic writes it. Hebrew writes it on the right.
        OverviewPercent.Text = LocaleManager.Current == Locale.HeIL ? BidiText.LeftToRight(percent) : percent;
        OverviewGauge.SetResourceReference(CoverageGauge.ToneBrushProperty, score.Tone switch
        {
            OverviewTone.Clear => "OkBrush",
            OverviewTone.Review => "WarnBrush",
            OverviewTone.Fixable => "DangerRed",
            OverviewTone.Incomplete => "MutedTextBrush",
            _ => "PaneBorderBrush"
        });
        if (score.Total == 0)
        {
            // Before any check the question and its one hint line are the whole header; the result lines replace the hint later.
            SymptomHint.Visibility = Visibility.Visible;
            OverviewHeadline.Visibility = OverviewDetail.Visibility = OverviewChips.Visibility = Visibility.Collapsed;
            return;
        }
        SymptomHint.Visibility = Visibility.Collapsed;
        OverviewHeadline.Visibility = Visibility.Visible;
        OverviewHeadline.Text = score.NeedsAttention > 0 ? LocalizedText.Format("Str_Overview_HeadlineReview", score.NeedsAttention)
            : LocalizedText.Get(score.Unknown > 0 ? "Str_Overview_HeadlineIncomplete" : "Str_Overview_HeadlineClear");
        OverviewDetail.Text = LocalizedText.Format("Str_Overview_Coverage", score.Ran, score.Total);
        OverviewDetail.Visibility = Visibility.Visible;
        OverviewChips.Children.Clear();
        AddOverviewChip("Str_Overview_Fixable", score.Fixable, "DangerRed");
        AddOverviewChip("Str_Overview_Review", score.NeedsAttention - score.Fixable, "WarnBrush");
        AddOverviewChip("Str_Overview_Unknown", score.Unknown, "MutedTextBrush");
        AddOverviewChip("Str_Overview_Fine", score.Ran - score.NeedsAttention, "OkBrush");
        OverviewChips.Visibility = Visibility.Visible;
    }

    private void AddAreaCoverage(string label, int count, int total, int column)
    {
        AreaCoverageChart.ColumnDefinitions.Add(new ColumnDefinition());
        var stack = new StackPanel { Margin = new Thickness(0, 0, column == 2 ? 0 : 12, 0) };
        var value = Body(count.ToString("N0", CultureInfo.CurrentCulture), 27, new Thickness(0, 0, 0, 2), column == 1 ? "PageHeadingBrush" : "TextBrush");
        stack.Children.Add(value);
        stack.Children.Add(Body(LocalizedText.Get(label), 11, new Thickness(0, 0, 0, 8), "MutedTextBrush"));
        double fraction = total > 0 ? Math.Clamp((double)count / total, 0, 1) : 0;
        var bar = new Grid { Height = 5 };
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(fraction, GridUnitType.Star) });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - fraction, GridUnitType.Star) });
        var track = new Border { Opacity = .18, CornerRadius = new CornerRadius(2) };
        track.SetResourceReference(Border.BackgroundProperty, "MutedTextBrush");
        Grid.SetColumnSpan(track, 2);
        bar.Children.Add(track);
        var fill = new Border { CornerRadius = new CornerRadius(2) };
        fill.SetResourceReference(Border.BackgroundProperty, column == 1 ? "AccentFillBrush" : "MutedTextBrush");
        bar.Children.Add(fill);
        stack.Children.Add(bar);
        Grid.SetColumn(stack, column);
        AreaCoverageChart.Children.Add(stack);
    }

    /// <summary>How full a drive is, in words and as a bar.</summary>
    private static StackPanel SpaceBar(string text, double fraction, string brush)
    {
        var row = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
        System.Windows.Automation.AutomationProperties.SetName(row, text);
        row.Children.Add(Body(text, 12, new Thickness(0, 0, 0, 4), "TextBrush"));
        var bar = new Grid { Height = 10 };
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(fraction, GridUnitType.Star) });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - fraction, GridUnitType.Star) });
        var track = new Border { Opacity = .18, CornerRadius = new CornerRadius(3) };
        track.SetResourceReference(Border.BackgroundProperty, "MutedTextBrush");
        Grid.SetColumnSpan(track, 2);
        bar.Children.Add(track);
        var fill = new Border { CornerRadius = new CornerRadius(3) };
        fill.SetResourceReference(Border.BackgroundProperty, brush);
        bar.Children.Add(fill);
        row.Children.Add(bar);
        return row;
    }

    // One stacked bar of check states, split from the same score as the gauge and the counts above.
    private void BuildAreaStateChart(OverviewScore score) => FillStateChart(AreaStateChart, AreaStateLegend, score);

    // Shared by the area summary and the readable report so both draw a result the same way.
    private static void FillStateChart(Grid chart, WrapPanel legend, OverviewScore score)
    {
        chart.Children.Clear();
        chart.ColumnDefinitions.Clear();
        legend.Children.Clear();
        (string Key, int Count, string Brush)[] segments =
        [
            ("Str_Overview_Fixable", score.Fixable, "DangerRed"),
            ("Str_Overview_Review", score.NeedsAttention - score.Fixable, "WarnBrush"),
            ("Str_Overview_Unknown", score.Unknown, "MutedTextBrush"),
            ("Str_Overview_Fine", score.Ran - score.NeedsAttention, "OkBrush"),
        ];
        var names = new List<string>();
        foreach (var (key, count, brush) in segments.Where(segment => segment.Count > 0))
        {
            int column = chart.ColumnDefinitions.Count;
            chart.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(count, GridUnitType.Star) });
            var bar = new Border { Margin = new Thickness(column == 0 ? 0 : 2, 0, 0, 0), CornerRadius = new CornerRadius(3) };
            bar.SetResourceReference(Border.BackgroundProperty, brush);
            Grid.SetColumn(bar, column);
            chart.Children.Add(bar);
            string text = LocalizedText.Format(key, count);
            names.Add(text);
            var item = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 16, 4) };
            var dot = new Border { Width = 9, Height = 9, CornerRadius = new CornerRadius(5), Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            dot.SetResourceReference(Border.BackgroundProperty, brush);
            item.Children.Add(dot);
            item.Children.Add(Body(text, 12, new Thickness(0), "TextBrush"));
            legend.Children.Add(item);
        }
        System.Windows.Automation.AutomationProperties.SetName(chart, string.Join(", ", names));
        if (names.Count == 0)
            chart.Visibility = legend.Visibility = Visibility.Collapsed;
    }
}
