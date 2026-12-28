using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KillerBench.Services;
using KillerFamily.Controls;

namespace KillerBench.Shell;

/// <summary>The footer on both systems: its size, and the kit's FooterCorner at its right end, with what its version does here.</summary>
public partial class MainWindow
{
    private TextBlock PortableBadge => FooterCell.PortableText;

    private void InitializeFooter()
    {
        FooterCell.VersionText.Text = "v" + AppInfo.Version;
        FooterCell.VersionText.SetResourceReference(FrameworkElement.ToolTipProperty, "Str_KS_About");
        // Not FooterCorner's own VersionClick: that one is only the mouse, and Enter and Space open About too.
        FooterLink.AddClickHandler(FooterCell.VersionText, VersionLabel_Click);
        ZoomViewport.SizeChanged += (_, _) => PlaceFooterGrain();
        ContentPane.SizeChanged += (_, _) => PlaceFooterGrain();
    }

    // The page is a whole number of its own units high. At 250% a unit is two and a half pixels, so the page can end a little under the footer's top.
    // The footer's grain starts below it then, or it would lie over the page's bottom line.
    private void PlaceFooterGrain()
    {
        double pixels = VisualTreeHelper.GetDpi(this).DpiScaleY, under = ScaleHost.Margin.Top + ContentPane.ActualHeight * appScale - ZoomViewport.ActualHeight;
        double top = Math.Max(0, Math.Ceiling(under * pixels - 0.01) / pixels);
        if (FooterGrain.Margin.Top != top) FooterGrain.Margin = new Thickness(0, top, 0, 0);
    }

    /// <summary>The footer is outside what the app scales, as the title bar is, and takes the app's size the same way.</summary>
    private void SizeFooter()
    {
        double tall = KillerFamily.Windowing.TitleBarSize.Footer(24, appScale, FooterParts, FooterGrip);
        var row = RootGrid.RowDefinitions[2];
        if (row.Height.Value == tall) return;
        row.Height = new GridLength(tall);
        // Trash Polka pins its ink to the window, and a taller footer moves what is over it.
        if (IsLoaded) Dispatcher.BeginInvoke(new Action(Controls.ThemeMotif.Retune), System.Windows.Threading.DispatcherPriority.Loaded);
    }
}
