using System.Windows;
using KillerBench.Controls;
using KillerBench.Features.About;
using KillerBench.Services;

namespace KillerBench.Shell;

// The footer's PORTABLE link. It shows only behind the portable launcher and installs KillerBench from
// there: the verified installer for this same version is downloaded and its setup wizard opens, then
// this copy closes so it does not stay open beside the installed one. The download and its checks are
// the update's own (Services\UpdateService.Extras.cs), and the wizard asks the rest. A download that
// fails for any reason but verification opens this version's release page instead.
public partial class MainWindow
{
    private bool portableInstallRunning;

    /// <summary>Reads whether this is a portable copy. It checks two signatures, and their revocation check can
    /// wait many seconds on a network that drops the traffic. Checks replace it.</summary>
    internal static Func<bool> ReadPortableCopy { get; set; } = () => UpdateService.IsPortableCopy;

    /// <summary>Called once the window has loaded (MainWindow.xaml.cs). The signatures are read off the window's
    /// thread, so the link appears when they answer and the window never waits for them.</summary>
    private async void ShowPortableLink()
    {
        PortableBadge.Visibility = Visibility.Collapsed;
        if (App.DemoMode || App.ScreenshotMode) return;
        bool portable;
        try { portable = await Task.Run(ReadPortableCopy); }
        catch { return; }   // a copy that cannot be read is not offered for install
        if (portable) PortableBadge.Visibility = Visibility.Visible;
    }

    private async void Install_Click(object sender, RoutedEventArgs e)
    {
        if (portableInstallRunning || updateHandoffActive) return;
        if (repairRunning)
        {
            Report(LocalizedText.Get("Str_Install_Waits"));
            return;
        }
        var confirm = new ConfirmDialog(LocalizedText.Get("Str_Install_Heading"), LocalizedText.Get("Str_Install_Detail"),
            LocalizedText.Get("Str_Btn_Install"), LocalizedText.Get("Str_Btn_Cancel")) { Owner = this };
        confirm.ShowDialog();
        if (!confirm.Confirmed) return;

        string version = AppInfo.AssemblyVersion?.ToString(3) ?? AppInfo.Version;
        portableInstallRunning = true;
        IAboutRepairHold hold = this;
        try
        {
            Report(LocalizedText.Get("Str_About_Downloading"));
            string download;
            try { download = await UpdateService.DownloadSetupAsync(version); }
            catch (UpdateVerificationException)
            {
                Report(LocalizedText.Get("Str_Install_Rejected"));
                return;
            }
            catch
            {
                Report(LocalizedText.Get("Str_Install_Failed"));
                WebLink.Open(UpdateService.ReleaseUrl(version));
                return;
            }

            // A repair started while the download ran keeps the window open; the download is dropped.
            if (repairRunning)
            {
                UpdateService.DiscardDownload(download);
                Report(LocalizedText.Get("Str_Install_Waits"));
                return;
            }
            hold.HoldRunsForUpdate(true);
            try { await Task.Run(() => UpdateService.StartSetup(download, version)); }
            catch (System.ComponentModel.Win32Exception error) when (error.NativeErrorCode == 1223)
            {
                hold.HoldRunsForUpdate(false);
                Report(LocalizedText.Get("Str_Install_ElevationCanceled"));
                return;
            }
            catch
            {
                hold.HoldRunsForUpdate(false);
                Report(LocalizedText.Get("Str_Install_Failed"));
                WebLink.Open(UpdateService.ReleaseUrl(version));
                return;
            }
            Application.Current.Shutdown();
        }
        finally
        {
            portableInstallRunning = false;
        }
    }
}
