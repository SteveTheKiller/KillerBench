using System.Windows;
using KillerBench.Services;

namespace KillerBench.Shell;

// The title bar shares its width between the logo, the page buttons and the search box.
public partial class MainWindow
{
    private bool titleSearchReady;

    private void InitializeCaption()
    {
        titleSearchReady = true;
        SizeChanged += (_, _) => ReflowCaption();
        LogoBar.SizeChanged += (_, _) => ReflowCaption();
        CaptionButtons.SizeChanged += (_, _) => ReflowCaption();
        Loaded += (_, _) => ReflowCaption();
        ThemeManager.ThemeChanged += ReflowCaption;
        InitializeTitleTabs();
        Closed += (_, _) => ThemeManager.ThemeChanged -= ReflowCaption;
        ReflowCaption();
    }

    private void ReflowCaption()
    {
        if (!titleSearchReady || !double.IsFinite(ActualWidth) || ActualWidth < 1) return;
        // The box is as wide as its hint needs, which is different in every language, as long as the title bar has the room.
        TitleSearchHint.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double hint = Math.Ceiling(TitleSearchHint.DesiredSize.Width) + 2,
            room = ActualWidth - RootGrid.Margin.Left - RootGrid.Margin.Right - LogoBar.ActualWidth - CaptionButtons.ActualWidth - 76;
        TitleSearchHint.InvalidateMeasure();
        searchWidth = Math.Max(Math.Clamp(ActualWidth * .21, 150, 240), Math.Min(hint, room));
        FitTitleTabs();
        double budget = Math.Max(184, room - searchWidth);
        WorkspaceNavigation.MaxWidth = budget;
        RestoreToolbarCaptions();
        CompactWorkspaceToolbarButtons();
        // The shared engine sheds captions only when necessary, retaining every destination.
        ShedToolbarCaptions(() =>
        {
            double width = 0;
            foreach (var (button, _, _) in ToolbarItems())
            {
                button.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                width += button.DesiredSize.Width + 4;
            }
            return width <= budget;
        });
        TitleSearchCard.Width = Math.Min(464, Math.Max(300, ActualWidth - 44));
        CompactWorkspaceToolbarButtons();
    }
}
