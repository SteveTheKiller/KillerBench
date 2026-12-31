using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KillerBench.Controls;

namespace KillerBench.Shell;

// The pieces that pages and reports are built from. The Linux window builds with them too.
public partial class MainWindow
{
    private static TextBlock Heading(string text, double size)
    {
        var block = new TextBlock { Text = text, FontSize = size, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 5) };
        block.SetResourceReference(StyleProperty, "PageHeading");
        KillerFamily.Theming.Marker.SetEnabled(block, true);
        return block;
    }

    private static TextBlock Body(string text, double size, Thickness margin, string brush = "TextBrush")
    {
        var block = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap, Margin = margin };
        // The color of headings has a style, because a Windows contrast theme has another one for them.
        if (brush == "PageHeadingBrush") block.SetResourceReference(StyleProperty, "PageHeading");
        else block.SetResourceReference(TextBlock.ForegroundProperty, brush);
        return block;
    }

    private static Button ResultsButton(string text, string style)
    {
        var button = new Button { Content = text, HorizontalAlignment = HorizontalAlignment.Left };
        button.SetResourceReference(StyleProperty, style);
        return button;
    }

    /// <summary>Check again is gray beside a filled button, like every second choice. Where none stands, it is the main one and keeps its outline.</summary>
    private static Button CheckAgainButton(bool besideFilled) =>
        ResultsButton(LocalizedText.Get("Str_Results_CheckAgain"), besideFilled ? "SurfaceButton" : "OutlineButton");

    /// <summary>The end of a question that is asked in place: the button that does it, and Cancel, which brings back the actions.</summary>
    private static void AddConfirmButtons(StackPanel confirm, WrapPanel actions, StackPanel body, Button now)
    {
        now.Margin = new Thickness(0, 0, 8, 0);
        var cancel = ResultsButton(LocalizedText.Get("Str_Results_Cancel"), "SurfaceButton");
        cancel.Click += (_, _) =>
        {
            confirm.Visibility = Visibility.Collapsed;
            actions.Visibility = Visibility.Visible;
        };
        var row = new WrapPanel();
        row.Children.Add(now);
        row.Children.Add(cancel);
        body.Children.Add(row);
        confirm.Children.Add(AreaCard(body));
    }

    /// <summary>One thing on an area's page that wants a look: what it is, how it stands and what was found.</summary>
    private static Border ReviewCard(string name, string state, string detail)
    {
        var content = new StackPanel();
        var title = Body(name, 15, new Thickness(0, 0, 0, 6));
        title.FontWeight = FontWeights.SemiBold;
        content.Children.Add(title);
        content.Children.Add(Body(state, 11, new Thickness(0, 0, 0, 8), "PageHeadingBrush"));
        var text = Body(detail, 12, new Thickness(0));
        text.MaxHeight = 64;
        text.TextTrimming = TextTrimming.CharacterEllipsis;
        text.ToolTip = detail;
        content.Children.Add(text);
        return AreaCard(content);
    }

    /// <summary>A card that opens something: its name, what it is about, how it went the last time, and a chevron.</summary>
    private static Border MoreCard(MoreItem item, Action open)
    {
        var button = new Button { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch, Padding = new Thickness(12, 0, 12, 0), MinHeight = 38 };
        var row = new DockPanel();
        var chevron = new TextBlock { FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 11, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
        SideArrow.SetGlyph(chevron, "\uE76C");
        chevron.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
        DockPanel.SetDock(chevron, Dock.Right);
        row.Children.Add(chevron);
        var lines = new StackPanel { Margin = new Thickness(0, 8, 8, 8), VerticalAlignment = VerticalAlignment.Top };
        var name = Body(item.Title, 13, new Thickness(0));
        name.FontWeight = FontWeights.SemiBold;
        lines.Children.Add(name);
        if (item.About.Length > 0) lines.Children.Add(Body(item.About, 12, new Thickness(0, 2, 0, 0), "MutedTextBrush"));
        if (item.State is { } state) lines.Children.Add(Body(state, 11, new Thickness(0, 4, 0, 0), item.Tone));
        row.Children.Add(lines);
        button.Content = row;
        button.SetResourceReference(StyleProperty, "AreaChoiceButton");
        button.SetResourceReference(FontFamilyProperty, "UiFont");
        System.Windows.Automation.AutomationProperties.SetName(button, item.Title);
        System.Windows.Automation.AutomationProperties.SetHelpText(button, (item.About + " " + item.State).Trim());
        button.Click += (_, _) => open();
        return AreaCard(button, new Thickness(0), CardGap, grained: false);
    }

    private static Border AreaCard(UIElement content) => AreaCard(content, new Thickness(14), 10, grained: true);

    // Only a card that can't be clicked has film grain, and it lies under the buttons on it.
    private static Border AreaCard(UIElement content, Thickness padding, double gap, bool grained)
    {
        var grid = new Grid();
        if (grained)
        {
            var grain = new Border();
            grain.SetResourceReference(StyleProperty, "FlyoutGrain");
            grid.Children.Add(grain);
        }
        grid.Children.Add(new Border { Child = content, Padding = padding });
        var card = new Border
        {
            Child = grid, Margin = new Thickness(0, 0, 0, gap), BorderThickness = new Thickness(1)
        };
        card.SetResourceReference(Border.BackgroundProperty, "ReportCardBrush");
        Controls.PaneEdge.SetIsBar(card, true);   // Its light edge is as strong as a button's. Only a pane's is softer.
        card.SetResourceReference(Controls.PaneEdge.LineProperty, "PaneBorderBrush");
        card.SetResourceReference(Border.CornerRadiusProperty, "PanelCornerRadius");
        return card;
    }
}
