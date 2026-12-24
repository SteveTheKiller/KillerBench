using System.Windows;
using System.Windows.Controls;

namespace KillerBench.Shell;

// The pieces that pages and reports are built from. The Linux window builds with them too.
public partial class MainWindow
{
    private static TextBlock Heading(string text, double size)
    {
        var block = new TextBlock { Text = text, FontSize = size, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 5) };
        block.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryBrush");
        return block;
    }

    private static TextBlock Body(string text, double size, Thickness margin, string brush = "TextBrush")
    {
        var block = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap, Margin = margin };
        block.SetResourceReference(TextBlock.ForegroundProperty, brush);
        return block;
    }

    private static Button ResultsButton(string text, string style)
    {
        var button = new Button { Content = text, HorizontalAlignment = HorizontalAlignment.Left };
        button.SetResourceReference(StyleProperty, style);
        return button;
    }

    private static Border AreaCard(UIElement content) => AreaCard(content, new Thickness(14), 10);

    private static Border AreaCard(UIElement content, Thickness padding, double gap)
    {
        var grid = new Grid();
        grid.Children.Add(new Border { Child = content, Padding = padding });
        var grain = new Border();
        grain.SetResourceReference(StyleProperty, "FlyoutGrain");
        grid.Children.Add(grain);
        var card = new Border
        {
            Child = grid, Margin = new Thickness(0, 0, 0, gap), BorderThickness = new Thickness(1)
        };
        card.SetResourceReference(Border.BackgroundProperty, "ReportCardBrush");
        card.SetResourceReference(Border.BorderBrushProperty, "PaneBorderBrush");
        card.SetResourceReference(Border.CornerRadiusProperty, "ControlCornerRadius");
        return card;
    }
}
