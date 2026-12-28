using System.IO;
using System.Reflection;
using System.Text;
using KillerBench.Services;
using KillerLauncher;

/// <summary>
/// An installed copy starts the signed installer itself, and the installer opens the new copy when it is done, as KillerPDF's does. Setup itself
/// needs a signed package and closes running copies, so a real update belongs to the disposable VM. What it does with the switch is read from its source.
/// </summary>
internal static class InstalledUpdateChecks
{
    internal static void Run()
    {
        Require(UpdateRelaunchArguments.Requested(["/silent", "/install-dir64:x", "/RELAUNCH"]), "The switch is found in any case");
        Require(!UpdateRelaunchArguments.Requested(["/silent"]) && !UpdateRelaunchArguments.Requested(["/install-user"]), "winget, choco and an RMM never open the app");

        var service = typeof(PortableUpdateTarget).Assembly.GetType("KillerBench.Services.UpdateService") ?? throw new Exception("UpdateService exists");
        var targetType = service.GetNestedType("UpdateTarget", BindingFlags.NonPublic) ?? throw new Exception("UpdateTarget exists");
        // A copy from the Store carries its own .NET. The regular installer refuses a computer without one, so that copy takes the Store's installer again.
        string store = Directory.CreateTempSubdirectory("KillerBench-store-copy-").FullName;
        foreach (string file in new[] { "coreclr.dll", "System.Private.CoreLib.dll" }) File.WriteAllBytes(Path.Combine(store, file), []);
        try
        {
            Cases(service, targetType, @"C:\Program Files\KillerBench", true, "KillerBench.exe");
            Cases(service, targetType, @"C:\Users\Zoë\AppData\Local\Programs\KillerBench", false, "KillerBench.exe");
            Cases(service, targetType, store, false, "KillerBench-Store.exe");
            Cases(service, targetType, store, true, "KillerBench-Store.exe");
        }
        finally { Directory.Delete(store, true); }

        static void Cases(Type service, Type targetType, string folder, bool machine, string asset)
        {
            object target = Activator.CreateInstance(targetType, true)!;
            (service.GetMethod("InstalledTarget", BindingFlags.Static | BindingFlags.NonPublic) ?? throw new Exception("UpdateService.InstalledTarget exists"))
                .Invoke(null, [target, folder, machine]);
            T Get<T>(string name) => (T)targetType.GetProperty(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(target)!;
            string[] arguments = Get<string>("InstallerArguments").Split(' ');
            Require(arguments.Length == 3 && arguments[0] == (machine ? "/silent" : "/install-user") && arguments[2] == "/relaunch"
                && Encoding.UTF8.GetString(Convert.FromBase64String(arguments[1]["/install-dir64:".Length..])) == folder,
                "The installer is told for whom, where, and to open the app: " + string.Join(" ", arguments));
            Require(Get<string>("Asset") == asset, folder + " updates with " + asset + ", not " + Get<string>("Asset"));
            Require(Get<bool>("DirectInstaller") && Get<bool>("Machine") == machine && Get<string?>("Replace") is null,
                "The signed installer starts itself, so Windows asks with the publisher's name and no PowerShell runs in between");
        }

        string source = File.ReadAllText(CheckSource.Find(Path.Combine("Packaging", "KillerLauncher", "Program.cs"))).ReplaceLineEndings("\n");
        int start = source.IndexOf("private static int Main", StringComparison.Ordinal), failure = source.IndexOf("catch (Exception ex)", start, StringComparison.Ordinal);
        string installs = source[start..failure], failed = source[failure..source.IndexOf("#else", failure, StringComparison.Ordinal)];
        Require(installs.Split("return RelaunchAfterInstall(Install(").Length == 3 && !installs.Contains("return Install(", StringComparison.Ordinal),
            "Both unattended installs open the app when they were asked to");
        int quiet = failed.IndexOf("Console.Error.WriteLine", StringComparison.Ordinal);
        Require(failed.LastIndexOf("!updateHandoff && ", quiet, StringComparison.Ordinal) > 0 && failed.IndexOf("RelaunchAfterInstall(0, args", quiet, StringComparison.Ordinal) > 0,
            "An update that fails says so and brings the old copy back, and only another silent install stays quiet");
        string relaunch = source[source.IndexOf("private static int RelaunchAfterInstall(", StringComparison.Ordinal)..];
        relaunch = relaunch[..relaunch.IndexOf("\n        }\n", StringComparison.Ordinal)];
        Require(relaunch.Contains("if (exitCode != 0 || !UpdateRelaunchArguments.Requested(args)) return exitCode;", StringComparison.Ordinal)
            && relaunch.Contains("InstallerExitCodes.IsElevated()", StringComparison.Ordinal) && relaunch.Contains("explorer.exe", StringComparison.Ordinal),
            "A setup with administrator rights opens the app without them");
        Console.WriteLine("PASS: an installed copy starts the signed installer itself, for one user and for everyone, and the installer opens the new copy, or the old one when it fails.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
