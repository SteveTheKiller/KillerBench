using System.IO;

/// <summary>Every check that changes Windows or a disk refuses a machine without the marker file, before it looks at anything else.</summary>
internal static class TestMachineChecks
{
    internal static void Run()
    {
        // A folder that isn't there, so that nothing could be written even if a check went on.
        string nowhere = Path.Combine(Path.GetTempPath(), "KillerBench-not-there-" + Guid.NewGuid().ToString("N"));
        foreach (var (name, start) in new (string, Action)[]
        {
            ("link opening", FileReviewLinkOpenChecks.Run),
            ("redirected root", () => StorageRedirectedRootChecks.RunAsync().GetAwaiter().GetResult()),
            ("scheduled task", () => ScheduledTaskNativeAcceptanceChecks.RunAsync(nowhere).GetAwaiter().GetResult()),
            ("profile", () => ProfileNativeAcceptanceChecks.RunAsync(nowhere).GetAwaiter().GetResult()),
            ("profile permissions", () => ProfileNativeAcceptanceChecks.RunAclOnlyAsync(nowhere).GetAwaiter().GetResult()),
            ("profile metadata", () => ProfileMetadataNativeAcceptanceChecks.RunAsync().GetAwaiter().GetResult()),
            ("profile cancellation", () => ProfileCancellationNativeAcceptanceChecks.RunAsync().GetAwaiter().GetResult()),
            ("profile boundary", () => ProfileBoundaryProcess.TryRun(["--profile-boundary-attacker", nowhere])),
            ("protected package", () => NativeAcceptancePackage.RunAsync(() => throw new Exception("The package was started.")).GetAwaiter().GetResult())
        })
            TestMachine.WithoutMarker(() =>
            {
                try { start(); }
                catch (InvalidOperationException error) when (error.Message == TestMachine.Refusal) { return; }
                catch (Exception error) { throw new Exception(name + " asked for something else before the marker file: " + error.Message); }
                throw new Exception(name + " ran without the marker file.");
            });
        if (Directory.Exists(nowhere)) throw new Exception("A refused check left a folder behind.");
        Console.WriteLine("PASS: the nine starts of checks that change Windows or a disk refuse a machine without the marker file.");
    }
}
