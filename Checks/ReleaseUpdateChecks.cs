using System.IO;
using KillerBench.Services;

internal static class ReleaseUpdateChecks
{
    public static void Run()
    {
        var running = new Version(1, 0, 0);
        Require(ReleasePackages.ParseNewerRelease("""{"tag_name":"v1.0.1","draft":false,"prerelease":false}""", running) == "v1.0.1",
            "A newer stable release is offered");
        Require(ReleasePackages.ParseNewerRelease("""{"tag_name":"v1.0.0","draft":false,"prerelease":false}""", running) is null &&
            ReleasePackages.ParseNewerRelease("""{"tag_name":"v0.9.9","draft":false,"prerelease":false}""", running) is null,
            "The running release and older releases are not offered");
        Require(ReleasePackages.ParseNewerRelease("""{"tag_name":"v1.1.0","draft":false,"prerelease":true}""", running) is null &&
            ReleasePackages.ParseNewerRelease("""{"tag_name":"v1.1.0","draft":true,"prerelease":false}""", running) is null &&
            ReleasePackages.ParseNewerRelease("""{"tag_name":"v1.1.0","prerelease":null}""", running) is null,
            "Prereleases, drafts and unclear release states are never offered");
        Require(ReleasePackages.ParseNewerRelease("""{"tag_name":"v1.1.0-beta"}""", running) is null &&
            ReleasePackages.ParseNewerRelease("""{"tag_name":"v1.1.0 & del x"}""", running) is null &&
            ReleasePackages.ParseNewerRelease("""{"tag_name":"1.1.0"}""", running) is null &&
            ReleasePackages.ParseNewerRelease("""{"tag_name":2}""", running) is null &&
            ReleasePackages.ParseNewerRelease("[]", running) is null,
            "Only a plain vX.Y.Z tag can reach the update script");
        const string sums = "KillerBench.exe          AAA\nKillerBench-Portable.exe BBB\r\nkillerbench-cli.exe      CCC\n";
        Require(ReleasePackages.ExpectedHash(sums, ReleasePackages.InstallerAsset) == "AAA" &&
            ReleasePackages.ExpectedHash(sums, ReleasePackages.PortableAsset) == "BBB",
            "Each package reads its own checksum line");
        Require(ReleasePackages.ExpectedHash("KillerBench.exe.old AAA\nKillerBench.exe\n", ReleasePackages.InstallerAsset) is null,
            "A checksum listed for another file, or a line with no checksum, is never used");
        Require(ReleasePackages.StartupCheckEnabled(null) && ReleasePackages.StartupCheckEnabled("1") && !ReleasePackages.StartupCheckEnabled("0"),
            "The startup check stays on until it is turned off");
        Console.WriteLine("PASS: self-update offers only newer stable vX.Y.Z releases and reads each package's own checksum.");
        PackageVersionMustBeOfferedAndNewer();
        PortableSetupTakesTheRunningVersion();
        TaggingFailuresStopRelease();
    }

    /// <summary>An installer or launcher package must carry the offered tag's version, newer than the running copy.
    /// ReleaseIdentity is internal to the app, so its version rule is reached by reflection.</summary>
    private static void PackageVersionMustBeOfferedAndNewer()
    {
        var method = typeof(ReleasePackages).Assembly.GetType("KillerBench.Services.ReleaseIdentity")
            ?.GetMethod("VerifyPackageVersion", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)
            ?? throw new Exception("ReleaseIdentity.VerifyPackageVersion exists");
        var installed = new Version(1, 2, 0, 0);
        bool Refused(Version package, string tag)
        {
            try { method.Invoke(null, [package, tag, installed]); return false; }
            catch (System.Reflection.TargetInvocationException e) when (e.InnerException is System.Security.SecurityException) { return true; }
        }
        Require(!Refused(new Version(1, 3, 0, 0), "v1.3.0"), "A package at the offered, newer version is accepted");
        Require(Refused(new Version(1, 2, 0, 0), "v1.2.0") && Refused(new Version(1, 1, 0, 0), "v1.1.0"),
            "A package at the running or an older version is refused");
        Require(Refused(new Version(1, 2, 0, 0), "v1.3.0"), "A package whose version differs from the offered tag is refused");
        Console.WriteLine("PASS: an installer or launcher package must carry the offered tag's version, newer than the running copy.");
    }

    /// <summary>The portable copy installs the version it is already running, so its setup is held to exactly that
    /// version instead of a newer one. Only the setup target asks for that rule.</summary>
    private static void PortableSetupTakesTheRunningVersion()
    {
        const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        var app = typeof(ReleasePackages).Assembly;
        var service = app.GetType("KillerBench.Services.UpdateService")!;
        bool SameVersion(string factory)
        {
            object target = service.GetMethod(factory, Any)!.Invoke(null, null)!;
            return target.GetType().GetProperty("SameVersion", Any)?.GetValue(target) is true;
        }
        Require(SameVersion("SetupTarget"), "The portable copy's setup is verified against the running version");
        Require(!SameVersion("Target"), "An update is never verified against the running version");

        var method = app.GetType("KillerBench.Services.ReleaseIdentity")!.GetMethod("VerifySetupVersion", Any)
            ?? throw new Exception("ReleaseIdentity.VerifySetupVersion exists");
        var running = new Version(1, 2, 0, 0);
        bool Refused(Version package, string tag)
        {
            try { method.Invoke(null, [package, tag, running]); return false; }
            catch (System.Reflection.TargetInvocationException e) when (e.InnerException is System.Security.SecurityException) { return true; }
        }
        Require(!Refused(new Version(1, 2, 0, 0), "v1.2.0"), "Setup for the running version is accepted");
        Require(Refused(new Version(1, 1, 0, 0), "v1.1.0") && Refused(new Version(1, 3, 0, 0), "v1.3.0"),
            "Setup for an older or newer version is refused");
        Require(Refused(new Version(1, 1, 0, 0), "v1.2.0"), "Setup whose version differs from its tag is refused");
        Console.WriteLine("PASS: the portable copy installs setup for exactly its own version.");
    }

    /// <summary>A release stops when the tag cannot be created or pushed, and takes a tag that never reached GitHub off
    /// again, since the next run refuses an existing tag. Read only; never run.</summary>
    private static void TaggingFailuresStopRelease()
    {
        string script = File.ReadAllText(CheckSource.Find("release.ps1"));
        int publish = script.IndexOf("Publish-Commits -Name", StringComparison.Ordinal);
        Require(publish >= 0 && script.IndexOf("New-GitHubRelease -Name", StringComparison.Ordinal) > publish,
            "release.ps1 pushes the commits and the tag before it creates the release");

        string steps = File.ReadAllText(CheckSource.Find("build/kit/ReleaseSteps.ps1")).Replace("\r\n", "\n");
        int start = steps.IndexOf("function Publish-Commits", StringComparison.Ordinal);
        Require(start >= 0, "The shared release steps have Publish-Commits");
        string push = steps[start..steps.IndexOf("\n}\n", start, StringComparison.Ordinal)];
        int tag = push.IndexOf("git tag -a $Tag", StringComparison.Ordinal);
        int pushed = push.IndexOf("git push --atomic origin", StringComparison.Ordinal);
        Require(tag >= 0 && pushed > tag, "The release tags and then pushes the commits and the tag together");
        Require(push[tag..pushed].Contains("if ($LASTEXITCODE -ne 0) { Fail", StringComparison.Ordinal),
            "The release stops when git tag -a fails");
        string failed = push[pushed..];
        int removed = failed.IndexOf("git tag -d $Tag | Out-Null", StringComparison.Ordinal);
        Require(removed > 0 && failed.IndexOf("Fail ", removed, StringComparison.Ordinal) > removed,
            "A failed push takes the local tag off again and stops the release");
        Console.WriteLine("PASS: a release stops on a failed tag or push and leaves no stranded local tag.");
    }

    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
}
