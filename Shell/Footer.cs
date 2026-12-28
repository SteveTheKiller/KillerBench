using System.Windows;
using System.Windows.Controls;
using KillerBench.Services;
using KillerFamily.Controls;

namespace KillerBench.Shell;

/// <summary>The right end of the footer on both systems: the kit's FooterCorner, with what its version does here.</summary>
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
}
