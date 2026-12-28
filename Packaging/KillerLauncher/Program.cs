using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Windows.Forms;

namespace KillerLauncher
{
    internal static class Program
    {
        private const string ProductName = "KillerBench";
        private const string InnerExeName = "KillerBench.exe";
        private const string PayloadResourceName = "KillerLauncher.payload.zip";
        private const string ManifestName = "payload.manifest";
        private const string PortableMarkerName = ".killerbench-portable";
        private const string TestInstallRootEnvironmentVariable = "KILLERBENCH_TEST_INSTALL_ROOT";
        private const string SkipRegistrationEnvironmentVariable = "KILLERBENCH_SKIP_REGISTRATION";

        private static readonly string UserInstallDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", ProductName);
        private static readonly string MachineInstallDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), ProductName);
        private static readonly string PortableRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ProductName, "Portable");
        /// <summary>An elevated portable run extracts here instead of the user's own profile, which the
        /// unelevated user could change while the administrator child loads from it.</summary>
        internal static readonly string ElevatedPortableRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), ProductName, "Portable");

        [STAThread]
        private static int Main(string[] args)
        {
            KillerFamily.Accessibility.AccessibleControls.Initialize();
            try
            {
#if INSTALLER_PACKAGE
                // An inherited installation-folder working directory prevents Windows from
                // renaming that folder, even after the installed application has exited.
                Directory.SetCurrentDirectory(Path.GetTempPath());
                TaskbarIdentity.UseInstaller();
                if (args.Any(a => string.Equals(a, "/install-user", StringComparison.OrdinalIgnoreCase)))
                {
                    // /install-user is the automatic update hand-off. Keep that path when the
                    // runtime is ready, but show the prerequisite-aware wizard on machines that
                    // cannot launch the new app yet.
                    if (!RuntimeReady())
                    {
                        Application.EnableVisualStyles();
                        Application.SetCompatibleTextRenderingDefault(false);
                        return InstallerWizard.Run(args);
                    }
                    return RelaunchAfterInstall(Install(machine: false, desktop: args.Any(a => string.Equals(a, "/desktop", StringComparison.OrdinalIgnoreCase)),
                        destinationOverride: ReadInstallDirectory(args)), args, machine: false);
                }
                if (args.Any(a => string.Equals(a, "/silent", StringComparison.OrdinalIgnoreCase)))
                {
                    // Unattended installs cannot show the prerequisite wizard. Refuse before
                    // extraction so automation receives a stable failure code and the machine is
                    // left completely untouched when the .NET 10 Desktop Runtime is absent.
                    int? rejection = InstallerPrerequisitePolicy.SilentInstallRejection(RuntimeReady());
                    if (rejection.HasValue) return rejection.Value;
                    // With admin rights (winget, choco, RMM) the install is machine-wide. Without
                    // them, as the Microsoft Store runs installers, it is the normal per-user
                    // install with no prompt. The app never needs admin rights.
                    bool machine = KillerFamily.Deployment.InstallerExitCodes.IsElevated();
                    return RelaunchAfterInstall(Install(machine: machine, desktop: args.Any(a =>
                        string.Equals(a, "/desktop", StringComparison.OrdinalIgnoreCase)), destinationOverride: ReadInstallDirectory(args)), args, machine);
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                return InstallerWizard.Run(args);
#else
                if (args.Any(PortableLauncherPolicy.IsInstallationArgument))
                    throw new InvalidOperationException(
                        LauncherStrings.Get("PortablePackage"));

                return RunPortable(args);
#endif
            }
            catch (Exception ex)
            {
#if INSTALLER_PACKAGE
                // The application's own Update button runs a machine install as /silent with /relaunch.
                // The app has already closed and nobody is watching a console, so that run shows the
                // failure and brings the old copy back; plain /silent (winget, an RMM) stays quiet.
                bool updateHandoff = UpdateRelaunchArguments.Requested(args);
                if (!updateHandoff && args.Any(a => string.Equals(a, "/silent", StringComparison.OrdinalIgnoreCase)))
                {
                    Console.Error.WriteLine(ProductName + " setup failed: " + ex.Message);
                    return KillerFamily.Deployment.InstallerExitCodes.FromException(ex);
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                try
                {
                    return InstallerWizard.ShowFailure(ex.Message, KillerFamily.Deployment.InstallerExitCodes.FromException(ex));
                }
                finally
                {
                    // Exit code 0 here only lets the relaunch run; the failure code is returned above.
                    if (updateHandoff)
                        RelaunchAfterInstall(0, args,
                            machine: !args.Any(a => string.Equals(a, "/install-user", StringComparison.OrdinalIgnoreCase))
                                && KillerFamily.Deployment.InstallerExitCodes.IsElevated());
                }
#else
                if (args.Any(a => string.Equals(a, "--startup-smoke", StringComparison.OrdinalIgnoreCase)))
                {
                    Console.Error.WriteLine(ProductName + " startup check failed: " + ex);
                    return 1;
                }
                LauncherDialog.ShowError(LauncherStrings.Format("StartFailed", ex.Message));
                return 1;
#endif
            }
        }

        private static int RunPortable(string[] args)
        {
            bool smoke = args.Any(a => string.Equals(a, "--startup-smoke", StringComparison.OrdinalIgnoreCase));
            bool elevated = !smoke && KillerFamily.Deployment.InstallerExitCodes.IsElevated();
            string root = smoke ? Path.GetTempPath() : elevated ? ElevatedPortableRoot : PortableRoot;
            if (elevated) PrepareElevatedPortableRoot(root);
            else Directory.CreateDirectory(root);
            if (!smoke) SweepAbandonedPortableDirectories(root);

            string version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "unknown";
            string directory = Path.Combine(root,
                version + "-" + Process.GetCurrentProcess().Id.ToString(CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N"));

            var hold = new PortablePayloadHold();
            try
            {
                if (elevated) PrepareElevatedPortableDirectory(root, directory);
                else Directory.CreateDirectory(directory);
                hold.HoldDirectory(directory);
                ExtractAndVerify(directory, hold);
                WritePortableMarker(directory, version, null);

                var start = new ProcessStartInfo(Path.Combine(directory, InnerExeName), QuoteArguments(args))
                {
                    UseShellExecute = false,
                    WorkingDirectory = directory
                };
                start.EnvironmentVariables["KILLERBENCH_LAUNCHER_PATH"] = CurrentExecutablePath();
                start.EnvironmentVariables["KILLERBENCH_LAUNCHER_PID"] =
                    Process.GetCurrentProcess().Id.ToString(CultureInfo.InvariantCulture);

                using (var child = Process.Start(start))
                {
                    if (child == null) throw new InvalidOperationException(LauncherStrings.Get("ProcessFailed"));
                    WritePortableMarker(directory, version, child);
                    child.WaitForExit();
                    return child.ExitCode;
                }
            }
            finally
            {
                // A scanner or another late reader can briefly retain a payload file after the
                // child exits. Leave that directory for the next launcher's abandoned-run sweep
                // instead of replacing the child's real exit result with a startup error.
                hold.Dispose();
                PortableDirectoryCleanup.TryDelete(directory);
            }
        }

        /// <summary>Creates each missing level of the elevated portable root with an admin-only access list and
        /// refuses a level that already exists with weaker protection or another owner.</summary>
        /// <remarks>ProgramData itself lets Users add folders and write attributes, so the install ancestry check
        /// would refuse it; Users still cannot rename or delete its children, so only the levels below it are checked.</remarks>
        internal static void PrepareElevatedPortableDirectory(string root, string leaf)
        {
            PrepareElevatedPortableRoot(root);
            CreateProtectedDirectory(leaf);
            ValidatePortableLevel(leaf);
        }

        /// <summary>Creates or validates the elevated portable root. Runs before the abandoned-run sweep, because
        /// Users can create folders in ProgramData and a root they made could hold planted folders or junctions.</summary>
        internal static void PrepareElevatedPortableRoot(string root)
        {
            string product = Path.GetDirectoryName(root) ?? throw new InvalidOperationException(LauncherStrings.Get("InvalidDirectory"));
            if (!Directory.Exists(product)) CreateProtectedDirectory(product);
            ValidatePortableLevel(product);
            if (!Directory.Exists(root)) CreateProtectedDirectory(root);
            ValidatePortableLevel(root);
        }

        private static void ValidatePortableLevel(string level)
        {
            if ((File.GetAttributes(level) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException(LauncherStrings.Format("UnsafePathDetail", level));
            KillerBench.Services.InstallationOwnership.ValidateElevatedAccess(new DirectoryInfo(level).GetAccessControl(), true);
        }

        /// <summary>Creates a new folder that only SYSTEM and Administrators can change. An existing folder is
        /// refused, so the protection is always the one set here.</summary>
        internal static void CreateProtectedDirectory(string path)
        {
            if (Directory.Exists(path) || File.Exists(path))
                throw new IOException(LauncherStrings.Get("InvalidDirectory") + " " + path);
            var security = new System.Security.AccessControl.DirectorySecurity();
            security.SetAccessRuleProtection(true, false);
            foreach (var sid in new[] { System.Security.Principal.WellKnownSidType.LocalSystemSid, System.Security.Principal.WellKnownSidType.BuiltinAdministratorsSid })
                security.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(
                    new System.Security.Principal.SecurityIdentifier(sid, null),
                    System.Security.AccessControl.FileSystemRights.FullControl,
                    System.Security.AccessControl.InheritanceFlags.ContainerInherit | System.Security.AccessControl.InheritanceFlags.ObjectInherit,
                    System.Security.AccessControl.PropagationFlags.None,
                    System.Security.AccessControl.AccessControlType.Allow));
            // An elevated token may be set to make the user the owner of what it creates; the owner can always
            // rewrite the access list, so an elevated run names Administrators explicitly.
            if (KillerFamily.Deployment.InstallerExitCodes.IsElevated())
                security.SetOwner(new System.Security.Principal.SecurityIdentifier(System.Security.Principal.WellKnownSidType.BuiltinAdministratorsSid, null));
            Directory.CreateDirectory(path, security);
        }

        internal static int Install(bool machine, bool desktop, string? destinationOverride = null)
        {
            if (!IsTrustedForInstall(CurrentExecutablePath()))
                throw new System.Security.SecurityException(
                    LauncherStrings.Get("SignatureInvalid"));

            // The disposable install root and skipped registration exist for the package build's smoke
            // test only. A signed shipping setup is compiled without them.
#if INSTALLER_TEST_HOOKS
            string? testRoot = Environment.GetEnvironmentVariable(TestInstallRootEnvironmentVariable);
            bool skipRegistration = string.Equals(
                Environment.GetEnvironmentVariable(SkipRegistrationEnvironmentVariable), "1", StringComparison.Ordinal);
#else
            string? testRoot = null;
            bool skipRegistration = false;
#endif
            if (string.IsNullOrWhiteSpace(testRoot) && !machine &&
                File.Exists(Path.Combine(MachineInstallDirectory, InnerExeName)))
                throw new InvalidOperationException(
                    LauncherStrings.Get("AlreadyMachine"));

            string destination = !string.IsNullOrWhiteSpace(testRoot)
                ? Path.GetFullPath(testRoot)
                : ValidateInstallDirectory(destinationOverride ?? DefaultInstallDirectory(machine));
            // The same per-folder lease the update helpers take, so an install and an update of one
            // folder never publish over each other.
            using var installLease = KillerFamily.Deployment.InstallerExitCodes.Acquire(ProductName, destination);
            ValidateInstallOwnership(destination, machine);
            if (string.IsNullOrWhiteSpace(testRoot))
                CloseInstalledCopies(machine
                    ? new[] { destination, UserInstallDirectory }
                    : new[] { destination });
            string parent = Path.GetDirectoryName(destination) ?? throw new InvalidOperationException(LauncherStrings.Get("InvalidDirectory"));
            Directory.CreateDirectory(parent);

            string staging = destination + ".staging-" + Guid.NewGuid().ToString("N");
            var retained = new List<string>();
            try
            {
                if (KillerFamily.Deployment.InstallerExitCodes.IsElevated())
                {
                    Directory.CreateDirectory(staging);
                    KillerBench.Services.InstallationOwnership.ValidateElevatedPath(staging, true);
                }
                ExtractAndVerify(staging);
                KillerBench.Services.InstallationOwnership.PublishPreparedDirectory(destination, staging,
                    path =>
                    {
                        ValidateInstallOwnership(path, machine);
                        if (KillerFamily.Deployment.InstallerExitCodes.IsElevated())
                            KillerBench.Services.InstallationOwnership.ValidateElevatedPath(staging, true);
                    }, () =>
                    {
                        if (KillerFamily.Deployment.InstallerExitCodes.IsElevated())
                            KillerBench.Services.InstallationOwnership.ValidateElevatedPath(destination, true);
                        int registrationExit = skipRegistration ? 0 : RunRegistration(destination, machine, desktop);
                        if (registrationExit != 0)
                            throw new System.ComponentModel.Win32Exception(registrationExit,
                                LauncherStrings.Format("RegistrationFailed", registrationExit));
                    }, retained.Add, MoveDirectoryWithRetries);
                // A machine install supersedes the per-user copy. If that copy cannot be removed, both stay
                // registered, which setup otherwise refuses, so report it instead of claiming success.
                if (machine && string.IsNullOrWhiteSpace(testRoot))
                {
                    int cleanupExit = RunMaintenance(destination, "/remove-user-install");
                    if (cleanupExit != 0)
                        throw new System.ComponentModel.Win32Exception(cleanupExit,
                            LauncherStrings.Format("UserCleanupFailed", cleanupExit));
                }
                // What earlier versions of setup left beside the program. The lease above keeps another setup of this folder
                // from having one of them in use. A folder that can't be cleared is no reason to call the install failed.
                foreach (var leftover in KillerBench.Services.InstallPayloadOwnership.ReadLeftovers(destination, PayloadNames()))
                {
                    try
                    {
                        if (KillerFamily.Deployment.InstallerExitCodes.IsElevated())
                            KillerBench.Services.InstallationOwnership.ValidateElevatedPath(leftover.Root, true);
                        KillerBench.Services.InstallPayloadOwnership.Remove(leftover);
                    }
                    catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is InvalidOperationException) { }
                }
                return 0;
            }
            catch (Exception error)
            {
                // Setup has no console, so the kept folders travel in the failure message that the wizard
                // shows and a /silent caller receives.
                if (Directory.Exists(staging) && !retained.Contains(staging)) retained.Add(staging);
                Exception surfaced = KillerBench.Services.InstallationOwnership.WithRetainedDirectories(error, retained,
                    list => LauncherStrings.Format("RetainedDirectories", list));
                if (ReferenceEquals(surfaced, error)) throw;
                throw surfaced;
            }
        }

        internal static string DefaultInstallDirectory(bool machine) =>
            machine ? MachineInstallDirectory : UserInstallDirectory;

        // The self-update hands off to this installer directly, with no script in between, and
        // asks it to start the new copy. An elevated installer starts it through explorer.exe so
        // the application comes back at the user's normal integrity level.
        private static int RelaunchAfterInstall(int exitCode, string[] args, bool machine)
        {
            if (exitCode != 0 || !UpdateRelaunchArguments.Requested(args)) return exitCode;
            try
            {
                string destination = ReadInstallDirectory(args) ?? DefaultInstallDirectory(machine);
                string executable = Path.Combine(destination, InnerExeName);
                if (!File.Exists(executable)) return exitCode;
                if (KillerFamily.Deployment.InstallerExitCodes.IsElevated())
                    Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + executable + "\"") { UseShellExecute = true });
                else
                    Process.Start(new ProcessStartInfo(executable) { UseShellExecute = true, WorkingDirectory = destination });
            }
            catch (Exception)
            {
                // The installation itself succeeded; the user can start the new copy normally.
            }
            return exitCode;
        }

        internal sealed class InstalledCopy
        {
            internal InstalledCopy(string directory, string executable, string version, bool machine, bool desktopShortcut)
            {
                Directory = directory;
                Executable = executable;
                Version = version;
                Machine = machine;
                DesktopShortcut = desktopShortcut;
            }

            internal string Directory { get; }
            internal string Executable { get; }
            internal string Version { get; }
            internal bool Machine { get; }
            internal bool DesktopShortcut { get; }
        }

        internal static InstalledCopy? FindInstalledCopy()
        {
            return FindInstalledCopy(ReadRegisteredExecutable, IsTrustedInstalledProduct, machine =>
                File.Exists(Path.Combine(Environment.GetFolderPath(machine
                    ? Environment.SpecialFolder.CommonDesktopDirectory
                    : Environment.SpecialFolder.DesktopDirectory), "KillerBench.lnk")), MachineInstallDirectory, UserInstallDirectory);
        }

        internal static InstalledCopy? FindInstalledCopy(Func<bool, string?> registeredExecutable,
            Func<string, bool> trustedProduct, Func<bool, bool> desktopShortcut, string machineDefault, string userDefault)
        {
            InstalledCopy? Candidate(string? executable, bool machine)
            {
                if (executable == null || string.IsNullOrWhiteSpace(executable)) return null;
                try
                {
                    if (!Path.IsPathRooted(executable) || !string.Equals(Path.GetFullPath(executable), executable, StringComparison.OrdinalIgnoreCase) ||
                        !string.Equals(Path.GetFileName(executable), InnerExeName, StringComparison.OrdinalIgnoreCase)) return null;
                    string directory = ValidateInstallDirectory(Path.GetDirectoryName(executable)!);
                    for (var ancestor = new DirectoryInfo(directory); ancestor != null; ancestor = ancestor.Parent)
                        if (ancestor.Exists && (ancestor.Attributes & FileAttributes.ReparsePoint) != 0) return null;
                    if (!File.Exists(executable) || (File.GetAttributes(executable) & FileAttributes.ReparsePoint) != 0 || !trustedProduct(executable)) return null;
                    string rawVersion = FileVersionInfo.GetVersionInfo(executable).FileVersion ?? "installed";
                    string version = Version.TryParse(rawVersion, out Version? parsed) ? parsed.ToString(3) : rawVersion;
                    return new InstalledCopy(directory, executable, version, machine, desktopShortcut(machine));
                }
                catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is IOException ||
                    ex is UnauthorizedAccessException || ex is System.Security.SecurityException || ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException)
                { return null; }
            }
            return Candidate(registeredExecutable(true), true) ?? Candidate(registeredExecutable(false), false) ??
                Candidate(Path.Combine(machineDefault, InnerExeName), true) ?? Candidate(Path.Combine(userDefault, InnerExeName), false);
        }

        private static string? ReadRegisteredExecutable(bool machine)
        {
            try
            {
                using var registration = (machine ? Microsoft.Win32.Registry.LocalMachine : Microsoft.Win32.Registry.CurrentUser)
                    .OpenSubKey(@"Software\KillerBench");
                return registration?.GetValue("InstallPath") as string;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException)
            { return null; }
        }

        internal static string SetupVersion =>
            Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "unknown";

        // Ask any copy running from a folder we are about to replace or remove to close normally,
        // preserving its own prompts, and do not touch the installation until it has exited.
        private static void CloseInstalledCopies(IEnumerable<string> installDirectories)
        {
            string[] roots = installDirectories
                .Where(directory => !string.IsNullOrWhiteSpace(directory))
                .Select(directory => Path.GetFullPath(directory)
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    + Path.DirectorySeparatorChar)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (roots.Length == 0) return;

            int currentProcessId;
            using (Process current = Process.GetCurrentProcess()) currentProcessId = current.Id;
            var running = new List<Process>();
            try
            {
                foreach (Process process in Process.GetProcesses())
                {
                    if (process.Id == currentProcessId)
                    {
                        process.Dispose();
                        continue;
                    }
                    try
                    {
                        string path = Path.GetFullPath(process.MainModule?.FileName ?? string.Empty);
                        if (!roots.Any(root => path.StartsWith(root, StringComparison.OrdinalIgnoreCase)))
                        {
                            process.Dispose();
                            continue;
                        }
                        running.Add(process);
                    }
                    catch { process.Dispose(); }
                }

                foreach (Process process in running)
                {
                    if (process.HasExited) continue;
                    if (!process.CloseMainWindow())
                        throw new InvalidOperationException(
                            LauncherStrings.Get("StillRunning"));
                }
                foreach (Process process in running)
                {
                    if (!process.HasExited && !process.WaitForExit(60000))
                        throw new InvalidOperationException(
                            LauncherStrings.Get("StillOpen"));
                }
            }
            finally
            {
                foreach (Process process in running) process.Dispose();
            }
        }

        internal static string ValidateInstallDirectory(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory))
                throw new InvalidOperationException(LauncherStrings.Get("ChooseDirectory"));
            string path = Path.GetFullPath(Environment.ExpandEnvironmentVariables(directory.Trim()));
            string? root = Path.GetPathRoot(path);
            if (string.IsNullOrEmpty(root) || string.Equals(
                    path.TrimEnd(Path.DirectorySeparatorChar), root.TrimEnd(Path.DirectorySeparatorChar),
                    StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(LauncherStrings.Get("DriveRoot"));
            return path.TrimEnd(Path.DirectorySeparatorChar);
        }

        internal static string PrepareInstallDirectory(string directory, bool machine)
        {
            string destination = ValidateInstallDirectory(directory);
            ValidateInstallOwnership(destination, machine);
            return destination;
        }

        private static void ValidateInstallOwnership(string directory, bool machine)
        {
            if (KillerFamily.Deployment.InstallerExitCodes.IsElevated())
                KillerBench.Services.InstallationOwnership.ValidateElevatedPath(directory, true);
            string[] trusted = PayloadNames();
            using var registration = (machine ? Microsoft.Win32.Registry.LocalMachine : Microsoft.Win32.Registry.CurrentUser)
                .OpenSubKey(@"Software\KillerBench");
            string? registered = registration?.GetValue("InstallPath") as string;
            KillerBench.Services.InstallationOwnership.ValidateDestination(directory, trusted, registered, IsTrustedInstalledProduct, TrustedPriorManifestHashes());
        }

        /// <summary>The files this setup installs, by their names in the program folder.</summary>
        private static string[] PayloadNames()
        {
            using var payload = Assembly.GetExecutingAssembly().GetManifestResourceStream(PayloadResourceName)
                ?? throw new InvalidDataException(LauncherStrings.Get("PayloadMissing"));
            using var archive = new ZipArchive(payload, ZipArchiveMode.Read);
            var entry = archive.GetEntry(ManifestName) ?? throw new InvalidDataException(LauncherStrings.Get("ManifestMissing"));
            using var reader = new StreamReader(entry.Open(), Encoding.UTF8, true);
            return ReadManifest(reader).Keys.ToArray();
        }

        private static IReadOnlyCollection<string> TrustedPriorManifestHashes()
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("KillerLauncher.PayloadHistory.txt")
                ?? throw new InvalidDataException(LauncherStrings.Get("PayloadHistoryMissing"));
            using var reader = new StreamReader(stream, Encoding.UTF8, true);
            var hashes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#", StringComparison.Ordinal)) continue;
                string[] fields = line.Split('\t');
                if (fields.Length != 3 || fields[0].Length != 64 || !fields[0].All(Uri.IsHexDigit) || string.IsNullOrWhiteSpace(fields[1]) || string.IsNullOrWhiteSpace(fields[2]))
                    throw new InvalidDataException(LauncherStrings.Get("PayloadHistoryInvalid"));
                hashes.Add(fields[0]);
            }
            return hashes;
        }

        private static bool IsTrustedInstalledProduct(string executable)
        {
            if (!File.Exists(executable) || !string.Equals(Path.GetFileName(executable), InnerExeName, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(FileVersionInfo.GetVersionInfo(executable).ProductName, ProductName, StringComparison.Ordinal)) return false;
#if ALLOW_UNSIGNED_INSTALL
            return true;
#else
            if (!AuthenticodeTrust.IsValid(executable)) return false;
            using var installed = new X509Certificate2(X509Certificate.CreateFromSignedFile(executable));
            using var installer = new X509Certificate2(X509Certificate.CreateFromSignedFile(CurrentExecutablePath()));
            return installed.SubjectName.RawData.SequenceEqual(installer.SubjectName.RawData);
#endif
        }

        internal static string InstalledExecutable(string directory) =>
            Path.Combine(ValidateInstallDirectory(directory), InnerExeName);

        internal static string EncodeInstallDirectoryArgument(string directory) =>
            "/install-dir64:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(ValidateInstallDirectory(directory)));

        private static string? ReadInstallDirectory(IEnumerable<string> args)
        {
            const string prefix = "/install-dir64:";
            string? value = args.FirstOrDefault(a => a.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
            if (value == null) return null;
            try { return Encoding.UTF8.GetString(Convert.FromBase64String(value.Substring(prefix.Length))); }
            catch (FormatException) { throw new InvalidOperationException(LauncherStrings.Get("RequestedDirectoryInvalid")); }
        }

        /// <summary>
        /// True for the Microsoft Store package, whose payload carries its own .NET runtime because the
        /// Store installs silently on machines that may not have the .NET 10 Desktop Runtime.
        /// </summary>
        internal static bool IsStorePackage =>
#if STORE_PACKAGE
            true;
#else
            false;
#endif

        internal static bool RuntimeReady() => IsStorePackage || HasDesktopRuntime10();

        internal static bool HasDesktopRuntime10() => InstallerPrerequisitePolicy.HasDesktopRuntime10(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), IsArm64Host());

        private const ushort ImageFileMachineArm64 = 0xAA64;

        [DllImport("kernel32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWow64Process2(IntPtr process, out ushort processMachine, out ushort nativeMachine);

        /// <summary>True on Arm64 Windows, where this x64 setup runs under emulation.</summary>
        private static bool IsArm64Host()
        {
            try
            {
                return IsWow64Process2(Process.GetCurrentProcess().Handle, out _, out ushort native) &&
                    native == ImageFileMachineArm64;
            }
            catch (EntryPointNotFoundException) { return false; }
        }

        private static int RunRegistration(string directory, bool machine, bool desktop)
        {
            var arguments = new List<string> { machine ? "/register-machine" : "/register-user" };
            if (desktop) arguments.Add("/desktop");
            var start = new ProcessStartInfo(Path.Combine(directory, InnerExeName), QuoteArguments(arguments.ToArray()))
            {
                UseShellExecute = false,
                WorkingDirectory = directory
            };
            using (var process = Process.Start(start))
            {
                if (process == null) return 1;
                process.WaitForExit();
                return process.ExitCode;
            }
        }

        private static int RunMaintenance(string directory, string argument)
        {
            var start = new ProcessStartInfo(Path.Combine(directory, InnerExeName), argument)
            {
                UseShellExecute = false,
                WorkingDirectory = directory
            };
            using (var process = Process.Start(start))
            {
                if (process == null) return 1;
                process.WaitForExit();
                return process.ExitCode;
            }
        }

        /// <summary>Extracts and verifies the payload. With <paramref name="hold"/>, each file is verified through
        /// the handle that then stays open, so the bytes checked are the bytes the child loads.</summary>
        internal static void ExtractAndVerify(string destination, PortablePayloadHold? hold = null, Stream? payloadForChecks = null)
        {
            Directory.CreateDirectory(destination);
            using (var payload = payloadForChecks ?? Assembly.GetExecutingAssembly().GetManifestResourceStream(PayloadResourceName))
            {
                if (payload == null) throw new InvalidOperationException(LauncherStrings.Get("PayloadMissing"));
                using (var archive = new ZipArchive(payload, ZipArchiveMode.Read, leaveOpen: false))
                {
                    var manifestEntry = archive.GetEntry(ManifestName)
                        ?? throw new InvalidDataException(LauncherStrings.Get("ManifestMissing"));
                    Dictionary<string, ManifestFile> manifest;
                    using (var reader = new StreamReader(manifestEntry.Open(), Encoding.UTF8, true))
                        manifest = ReadManifest(reader);

                    var payloadEntries = archive.Entries
                        .Where(e => !string.IsNullOrEmpty(e.Name) && !string.Equals(e.FullName, ManifestName, StringComparison.Ordinal))
                        .ToDictionary(e => NormalizeRelativePath(e.FullName), StringComparer.OrdinalIgnoreCase);

                    if (payloadEntries.Count != manifest.Count || manifest.Keys.Any(k => !payloadEntries.ContainsKey(k)))
                        throw new InvalidDataException(LauncherStrings.Get("ManifestMismatch"));

                    string destinationRoot = EnsureTrailingSeparator(Path.GetFullPath(destination));
                    foreach (var item in manifest.OrderBy(p => p.Key, StringComparer.Ordinal))
                    {
                        string outputPath = Path.GetFullPath(Path.Combine(destination, item.Key.Replace('/', Path.DirectorySeparatorChar)));
                        if (!outputPath.StartsWith(destinationRoot, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException(LauncherStrings.Get("UnsafePath"));

                        Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? destination);
                        using (var input = payloadEntries[item.Key].Open())
                        using (var output = new FileStream(outputPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                            input.CopyTo(output);

                        long length;
                        string hash;
                        if (hold != null)
                        {
                            var held = hold.HoldFile(outputPath);
                            length = held.Length;
                            using (var sha = SHA256.Create())
                                hash = BitConverter.ToString(sha.ComputeHash(held)).Replace("-", string.Empty);
                            held.Position = 0;
                        }
                        else
                        {
                            length = new FileInfo(outputPath).Length;
                            hash = HashFile(outputPath);
                        }
                        if (length != item.Value.Size || !string.Equals(hash, item.Value.Sha256, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException(LauncherStrings.Format("VerificationFailed", item.Key));
                    }

                    File.WriteAllLines(Path.Combine(destination, ManifestName),
                        manifest.OrderBy(p => p.Key, StringComparer.Ordinal)
                            .Select(p => p.Value.Sha256 + "\t" +
                                p.Value.Size.ToString(CultureInfo.InvariantCulture) + "\t" + p.Key),
                        new UTF8Encoding(false));
                }
            }

            if (!File.Exists(Path.Combine(destination, InnerExeName)))
                throw new InvalidDataException(LauncherStrings.Format("ExecutableMissing", InnerExeName));
        }

        private static Dictionary<string, ManifestFile> ReadManifest(TextReader reader)
        {
            var result = new Dictionary<string, ManifestFile>(StringComparer.OrdinalIgnoreCase);
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#", StringComparison.Ordinal)) continue;
                var parts = line.Split(new[] { '\t' }, 3);
                if (parts.Length != 3 || parts[0].Length != 64 || !long.TryParse(parts[1], NumberStyles.None,
                        CultureInfo.InvariantCulture, out long size) || size < 0)
                    throw new InvalidDataException(LauncherStrings.Get("ManifestInvalid"));
                string path = NormalizeRelativePath(parts[2]);
                if (result.ContainsKey(path))
                    throw new InvalidDataException(LauncherStrings.Get("DuplicatePath"));
                result.Add(path, new ManifestFile(parts[0], size));
            }
            return result;
        }

        private static string NormalizeRelativePath(string path)
        {
            string normalized = path.Replace('\\', '/').TrimStart('/');
            if (string.IsNullOrWhiteSpace(normalized) || Path.IsPathRooted(path) || normalized.Contains(":") ||
                normalized.Split('/').Any(p => p.Length == 0 || p == "." || p == ".."))
                throw new InvalidDataException(LauncherStrings.Format("UnsafePathDetail", path));
            return normalized;
        }

        private static void SweepAbandonedPortableDirectories(string root)
        {
            if (!Directory.Exists(root)) return;
            foreach (string directory in Directory.GetDirectories(root))
            {
                string marker = Path.Combine(directory, PortableMarkerName);
                if (!File.Exists(marker)) continue;
                try
                {
                    var lines = File.ReadAllLines(marker);
                    if (lines.Length > 0 && string.Equals(lines[0], ProductName, StringComparison.Ordinal) &&
                        !MarkerHasLiveProcess(directory, lines))
                        PortableDirectoryCleanup.TryDelete(directory);
                }
                catch { }
            }
        }

        private static void WritePortableMarker(string directory, string version, Process? child)
        {
            using (Process launcher = Process.GetCurrentProcess())
            File.WriteAllLines(Path.Combine(directory, PortableMarkerName), new[]
            {
                ProductName,
                version,
                launcher.Id.ToString(CultureInfo.InvariantCulture),
                child?.Id.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                launcher.StartTime.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture),
                child?.StartTime.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture) ?? string.Empty
            }, new UTF8Encoding(false));
        }

        private static bool MarkerHasLiveProcess(string directory, string[] lines)
        {
            if (lines.Length >= 6)
            {
                if (PortableProcessIdentity.IsLive(lines[2], lines[4])) return true;
                if (PortableProcessIdentity.IsLive(lines[3], lines[5], directory)) return true;
                return false;
            }

            // Legacy markers carried only PIDs. Ignore their launcher PID because Windows may
            // have reused it, and retain the directory only if its child still runs from there.
            return lines.Length >= 4
                && PortableProcessIdentity.IsLive(lines[3], null, directory);
        }

        private static void MoveDirectoryWithRetries(string source, string destination)
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    Directory.Move(source, destination);
                    return;
                }
                catch (IOException) when (attempt < 20)
                {
                    System.Threading.Thread.Sleep(250);
                }
            }
        }

        private static bool IsTrustedForInstall(string path)
        {
#if ALLOW_UNSIGNED_INSTALL
            // Local packages produced by build-portable.ps1 are intentionally unsigned and must
            // remain installable for end-to-end testing. release.ps1 omits this compile-time flag;
            // its public launcher has no environment-variable or command-line bypass.
            return true;
#else
            return AuthenticodeTrust.IsValid(path);
#endif
        }

        private static string HashFile(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", string.Empty);
        }

        private static string CurrentExecutablePath() => Process.GetCurrentProcess().MainModule?.FileName
            ?? Assembly.GetExecutingAssembly().Location;

        private static string EnsureTrailingSeparator(string path) =>
            path.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
                ? path
                : path + Path.DirectorySeparatorChar;

        private static string QuoteArguments(IEnumerable<string> arguments) =>
            string.Join(" ", arguments.Select(QuoteArgument));

        private static string QuoteArgument(string argument)
        {
            if (argument.Length > 0 && argument.All(c => !char.IsWhiteSpace(c) && c != '"')) return argument;
            var sb = new StringBuilder("\"");
            int slashes = 0;
            foreach (char c in argument)
            {
                if (c == '\\') { slashes++; continue; }
                if (c == '"') sb.Append('\\', slashes * 2 + 1).Append('"');
                else { sb.Append('\\', slashes).Append(c); }
                slashes = 0;
            }
            sb.Append('\\', slashes * 2).Append('"');
            return sb.ToString();
        }

        private sealed class ManifestFile
        {
            internal ManifestFile(string sha256, long size) { Sha256 = sha256; Size = size; }
            internal string Sha256 { get; }
            internal long Size { get; }
        }
    }

    internal static class AuthenticodeTrust
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct WinTrustFileInfo
        {
            internal uint Size;
            internal IntPtr FilePath;
            internal IntPtr File;
            internal IntPtr KnownSubject;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WinTrustData
        {
            internal uint Size;
            internal IntPtr PolicyCallbackData;
            internal IntPtr SipClientData;
            internal uint UiChoice;
            internal uint RevocationChecks;
            internal uint UnionChoice;
            internal IntPtr Union;
            internal uint StateAction;
            internal IntPtr StateData;
            internal IntPtr UrlReference;
            internal uint ProviderFlags;
            internal uint UiContext;
            internal IntPtr SignatureSettings;
        }

        private static readonly Guid VerifyGeneric = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

        [DllImport("wintrust.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern uint WinVerifyTrust(IntPtr window, ref Guid action, IntPtr trustData);

        internal static bool IsValid(string path)
        {
            IntPtr pathPointer = Marshal.StringToHGlobalUni(path);
            IntPtr filePointer = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(WinTrustFileInfo)));
            IntPtr dataPointer = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(WinTrustData)));
            try
            {
                Marshal.StructureToPtr(new WinTrustFileInfo
                {
                    Size = (uint)Marshal.SizeOf(typeof(WinTrustFileInfo)),
                    FilePath = pathPointer
                }, filePointer, false);
                Marshal.StructureToPtr(new WinTrustData
                {
                    Size = (uint)Marshal.SizeOf(typeof(WinTrustData)),
                    UiChoice = 2,
                    UnionChoice = 1,
                    Union = filePointer,
                    ProviderFlags = 0x1000
                }, dataPointer, false);
                var action = VerifyGeneric;
                return WinVerifyTrust(IntPtr.Zero, ref action, dataPointer) == 0;
            }
            finally
            {
                Marshal.FreeHGlobal(dataPointer);
                Marshal.FreeHGlobal(filePointer);
                Marshal.FreeHGlobal(pathPointer);
            }
        }
    }
}
