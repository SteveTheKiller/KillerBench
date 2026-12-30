using System;
using System.IO;
using System.Text;

namespace KillerBench.Services
{
    /// <summary>
    /// APP-OWNED: how KillerBench updates on the shared update stack (Services/UpdateService.cs).
    /// KillerBench installs the way KillerPDF does rather than by copying an exe over itself. An
    /// installed copy starts the verified installer with the same /install-user or /silent command a manual
    /// upgrade uses, into the folder it is already installed in, and asks it to start the new copy. A portable copy replaces its launcher
    /// once the launcher and this process have exited. A copy that is neither, such as a development
    /// build, is not updated; the download step fails and the release page opens instead.
    /// </summary>
    internal static partial class UpdateService
    {
        static partial void ChooseUpdateTarget(UpdateTarget target)
        {
            string? launcher = Environment.GetEnvironmentVariable("KILLERBENCH_LAUNCHER_PATH");
            string? launcherPidText = Environment.GetEnvironmentVariable("KILLERBENCH_LAUNCHER_PID");
            if (PortableUpdateTarget.IsTrustedLauncher(launcher, launcherPidText, AppContext.BaseDirectory, Environment.ProcessPath))
            {
                _ = int.TryParse(launcherPidText, out int launcherPid);
                target.Asset = ReleasePackages.PortableAsset;
                target.Replace = launcher;
                target.WaitForProcess = launcherPid;
                return;
            }
            var installed = App.InstalledCopy();
            if (installed is null)
            {
                target.Unsupported = true;
                return;
            }
            InstalledTarget(target, installed.Value.Directory, installed.Value.Machine);
        }

        /// <summary>The signed installer starts itself, so the UAC prompt names the publisher. It closes the
        /// running copy, installs into the same folder and starts the new copy. An installation carrying its
        /// runtime uses KillerBench-Store.exe so its update keeps that runtime.</summary>
        internal static void InstalledTarget(UpdateTarget target, string directory, bool machine)
        {
            bool bundledRuntime = File.Exists(Path.Combine(directory, "coreclr.dll"))
                && File.Exists(Path.Combine(directory, "System.Private.CoreLib.dll"));
            target.Asset = bundledRuntime ? ReleasePackages.StoreAsset : ReleasePackages.InstallerAsset;
            target.Machine = machine;
            target.DirectInstaller = true;
            target.InstallerArguments = (machine ? "/silent" : "/install-user")
                + " /install-dir64:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(directory))
                + " " + KillerLauncher.UpdateRelaunchArguments.Relaunch;
        }

        /// <summary>True when this copy runs behind the portable launcher, the same test the update uses.
        /// The footer's PORTABLE link shows only then.</summary>
        internal static bool IsPortableCopy => PortableUpdateTarget.IsTrustedLauncher(
            Environment.GetEnvironmentVariable("KILLERBENCH_LAUNCHER_PATH"),
            Environment.GetEnvironmentVariable("KILLERBENCH_LAUNCHER_PID"),
            AppContext.BaseDirectory, Environment.ProcessPath);

        /// <summary>The portable copy's install (Shell/PortableInstall.cs). The portable copy runs out of a
        /// folder its launcher unpacks and removes, so it cannot register itself the way KillerScan's copy
        /// does. It starts the verified installer for its own version with no arguments instead, so the
        /// setup wizard asks where to install, for whom, and about the desktop shortcut, and checks for the
        /// .NET 10 Desktop Runtime the installed copy needs.</summary>
        internal static UpdateTarget SetupTarget() =>
            new() { Asset = ReleasePackages.InstallerAsset, InstallerArguments = "", DirectInstaller = true, SameVersion = true };

        /// <summary>Downloads the installer for <paramref name="version"/> and verifies it against the
        /// release's SHA256SUMS.txt and publisher signature, as the update does.</summary>
        internal static async System.Threading.Tasks.Task<string> DownloadSetupAsync(string version)
        {
            var target = SetupTarget();
            string tag = "v" + version;
            using var http = NewClient(90);
            var exeUrl = $"https://github.com/{AppInfo.GitHubRepo}/releases/download/{tag}/{target.Asset}";
            var sumsUrl = $"https://github.com/{AppInfo.GitHubRepo}/releases/download/{tag}/SHA256SUMS.txt";
            return await DownloadVerifiedAsync(http, new Uri(exeUrl), new Uri(sumsUrl), target.Asset, target.IsPackage,
                tag, Path.GetTempPath(), MaximumDownloadBytes, DownloadDeadline, target.SameVersion).ConfigureAwait(false);
        }

        /// <summary>Starts the verified setup wizard. Its hash, version and signature are checked again under a
        /// handle that holds the file until it has started.</summary>
        internal static void StartSetup(string download, string version)
        {
            using var self = System.Diagnostics.Process.GetCurrentProcess();
            StartInstaller(download, version, self.MainModule!.FileName, SetupTarget(), new Platform());
        }
    }

    /// <summary>
    /// APP-OWNED: decides whether the launcher named by KILLERBENCH_LAUNCHER_PATH is the one to replace. The
    /// variable is inherited, and the replacement can run elevated, so the path alone is not trusted. It must be a
    /// KillerBench executable, the portable marker beside this copy must name the launcher process that started it,
    /// and the launcher must be one this copy may replace under its signature.
    /// </summary>
    public static class PortableUpdateTarget
    {
        private const string MarkerName = ".killerbench-portable";

        public static bool IsTrustedLauncher(string? launcher, string? launcherPid, string appDirectory, string? currentExecutable)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(launcher) || string.IsNullOrWhiteSpace(launcherPid) ||
                    string.IsNullOrWhiteSpace(currentExecutable)) return false;
                string path = Path.GetFullPath(launcher);
                string name = Path.GetFileName(path);
                if (!name.StartsWith("KillerBench", StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(Path.GetExtension(name), ".exe", StringComparison.OrdinalIgnoreCase) ||
                    !File.Exists(path)) return false;
                string marker = Path.Combine(appDirectory, MarkerName);
                if (!File.Exists(marker)) return false;
                string[] lines = File.ReadAllLines(marker);
                if (lines.Length < 3 || !string.Equals(lines[0], "KillerBench", StringComparison.Ordinal) ||
                    !string.Equals(lines[2], launcherPid.Trim(), StringComparison.Ordinal)) return false;
                return CodeSignature.MayReplace(currentExecutable, path);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                error is ArgumentException || error is NotSupportedException)
            {
                return false;
            }
        }
    }
}
