using System.Windows;
using System.Windows.Controls;

namespace KillerBench.Shell;

// Which page fills the pane, and how Home fits into it. What the pages show is each system's own.
public partial class MainWindow
{
    private void OnWorkspaceToolbarClick(object sender, RoutedEventArgs e)
    {
        if (App.ScreenshotMode || !WorkspaceNavigation.IsEnabled ||
            AboutOverlay.Visibility == Visibility.Visible || ShortcutsOverlay.Visibility == Visibility.Visible ||
            WhatsNewOverlay.Visibility == Visibility.Visible) return;
        var item = WorkspaceNavigation.Items.OfType<ListBoxItem>().SingleOrDefault(candidate => ReferenceEquals(candidate.Content, sender));
        if (item is not null)
        {
            if (ReferenceEquals(WorkspaceNavigation.SelectedItem, item) && item.Tag is "Overview") ShowAreaEvidence();
            else WorkspaceNavigation.SelectedItem = item;
        }
    }

    // Only one thing fills the pane: the current page, or the output swapped in over it.
    private void RefreshPageVisibility()
    {
        if (OverviewPage is null || TerminalPanel is null) return;
        string page = WorkspaceNavigation.SelectedItem is ListBoxItem { Tag: string tag } ? tag : "Overview";
        bool covered = TerminalPanel.Visibility == Visibility.Visible;
        Visibility Show(string name) => page == name && !covered ? Visibility.Visible : Visibility.Collapsed;
        OverviewPage.Visibility = Show("Overview");
        HistoryPage.Visibility = Show("History");
        ConsoleBank.Visibility = Show("Tools");
        // The tabs belong to the Tools page and stay over a report that swaps in on it.
        CheckTabs.Visibility = page == "Tools" ? Visibility.Visible : Visibility.Collapsed;
        RefreshSidebarSelection();
    }

    private void ShowToolsWorkspace()
    {
        WorkspaceNavigation.SelectedIndex = 1;
        AreaEvidencePanel.Visibility = Visibility.Collapsed;
        SetOutputView();
        // Land on the tool controls; output swaps in when the tool runs.
        SetOutputOpen(false);
    }

    private void ShowHome()
    {
        WorkspaceNavigation.SelectedIndex = 0;
        AreaEvidencePanel.Visibility = Visibility.Collapsed;
        SetOutputOpen(false);
    }

    private object? heroFitKey;

    private void FitSystemMap()
    {
        if (!OverviewPage.IsVisible || OverviewScroll.ViewportHeight <= 0) return;
        // Header row on top, machine below, together filling the pane from top to floor. The machine takes the height its
        // width allows; the header never drops below 100% and grows into whatever height is left, so no band opens anywhere.
        double paneWidth = OverviewScroll.ViewportWidth, paneHeight = OverviewScroll.ViewportHeight - 2;
        if (paneWidth <= 0) return;
        const double gap = 12;
        var fitKey = (Math.Round(paneWidth), Math.Round(paneHeight), SymptomHint.Visibility, OverviewHeadline.Text, OverviewDetail.Text, OverviewChips.Children.Count, SymptomQuestion.Text, SymptomQuestion.FontSize);
        // Only refit when the pane or the header's content changed; re-fitting every pass would loop the layout.
        if (Equals(fitKey, heroFitKey)) return;
        heroFitKey = fitKey;
        // The Viewbox measures its child at unlimited width, so the header is wrapped to a chosen width before it scales.
        // A width left over from another window size would count here, and Home would look different after every way to the same size.
        OverviewHero.MaxWidth = double.PositiveInfinity;
        OverviewHero.ClearValue(WidthProperty);
        OverviewHero.Measure(new Size(paneWidth, double.PositiveInfinity));
        double natural = OverviewHero.DesiredSize.Height;
        // A wider window earns a bigger header: up to 1.5x, reserved before the machine takes the rest.
        double headerScale = Math.Clamp(paneWidth / 1000, 1, 1.5);
        double machineHeight = Math.Max(280, Math.Min(paneHeight - natural * headerScale - gap, paneWidth * 430 / 740));
        double headerHeight = Math.Max(natural, paneHeight - machineHeight - gap);
        // The header spans exactly the drawn machine: ring over the monitor's left edge, actions over the tower's right edge.
        double machineWidth = Math.Min(paneWidth, machineHeight * 740 / 430);
        double grow = 1;
        for (double step = 1.05; step <= 1.6; step += 0.05)
        {
            OverviewHero.Measure(new Size(machineWidth / step, double.PositiveInfinity));
            if (OverviewHero.DesiredSize.Height * step > headerHeight) break;
            grow = step;
        }
        OverviewHero.Width = machineWidth / grow;
        // WPF would measure it again at the last width tried above, and the header would then be scaled past the page's edge.
        OverviewHeroScale.InvalidateMeasure();
        OverviewHeroSpot.Height = headerHeight;
        SetMargin(SystemAreas, new Thickness(0, gap, 0, 0));
        SystemAreas.Height = machineHeight;
    }

    private static void SetMargin(FrameworkElement element, Thickness margin)
    {
        if (Math.Abs(element.Margin.Left - margin.Left) > 0.5 || Math.Abs(element.Margin.Top - margin.Top) > 0.5) element.Margin = margin;
    }

    private void FitInitialOverviewHeight()
    {
        // The page shares the width with the sidebar, which runs 1px over the page's left line.
        Thickness frame = RootGrid.Margin;   // 98SE's, nothing in the other themes
        double width = Math.Max(220, (Width - frame.Left - frame.Right - 40) / appScale - LeftPanel.Width + 1 - OverviewScroll.Padding.Left - OverviewScroll.Padding.Right);
        // Measure the whole scroll content (hero, map hint and map) so nothing on the page is left out of the sum.
        if (OverviewScroll.Content is not FrameworkElement page) return;
        // Heights left over from a larger window would inflate the sum; FitSystemMap sets them again after layout.
        SystemAreas.ClearValue(HeightProperty);
        OverviewHeroSpot.ClearValue(HeightProperty);
        OverviewHero.ClearValue(WidthProperty);
        // The cleared height must be fitted again, so drop the key FitSystemMap uses to skip unchanged fits.
        heroFitKey = null;
        page.Measure(new Size(width, double.PositiveInfinity));
        double content = page.DesiredSize.Height + OverviewScroll.Padding.Top + OverviewScroll.Padding.Bottom + 12;
        // Fit the Overview content, so the map isn't followed by a band of empty pane. The title bar and the footer have the app's size too.
        Height = Math.Max(MinHeight, content * appScale + Math.Ceiling(TallAtOne * appScale) + Math.Ceiling(24 * appScale) + 4 + frame.Top + frame.Bottom);
    }

    private void AddOverviewChip(string key, int count, string brush)
    {
        if (count <= 0) return;
        var dot = new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
        dot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, brush);
        var label = new TextBlock { Text = Controls.LocalizedText.Format(key, count), FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        var chip = new Controls.CutFace
        {
            BorderThickness = new Thickness(1), Padding = new Thickness(8, 3, 10, 3), Margin = new Thickness(0, 0, 8, 6),
            Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { dot, label } }
        };
        chip.SetResourceReference(Border.BorderBrushProperty, "PaneBorderBrush");
        chip.SetResourceReference(Border.CornerRadiusProperty, "ControlCornerRadius");
        System.Windows.Automation.AutomationProperties.SetName(chip, label.Text);
        OverviewChips.Children.Add(chip);
    }
}
