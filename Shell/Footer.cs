using System.Windows;
using System.Windows.Controls;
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
