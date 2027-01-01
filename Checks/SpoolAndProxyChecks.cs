using System.IO;
using KillerBench.Engine;
using KillerBench.Engine.Core;
using KillerBench.Engine.Printing;
using KillerBench.Engine.Windows.Primitives;

/// <summary>Waiting documents are counted only where Windows really keeps them, and what a proxy reset removes is written down in full.</summary>
internal static class SpoolAndProxyChecks
{
    internal static async Task RunAsync()
    {
        string folder = Path.Combine(Path.GetTempPath(), "KillerBench-spool-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            async Task<PrimitiveResult> Count(string? resolved, bool complete = true) =>
                await new WindowsFileCountProbe(_ => (folder, "*"), null, () => new PrintSpoolDirectorySnapshot(complete, resolved, resolved, true, false, DriveType.Fixed, 1, false))
                    .ObserveAsync(new Dictionary<string, string> { ["folder"] = "spool-printers" }, TimeSpan.FromSeconds(10), CancellationToken.None);
            if (await Count(folder + Path.DirectorySeparatorChar) is not { Complete: true, Value: "0" }) throw new Exception("An empty spool folder has no waiting documents.");
            if (await Count(@"D:\Spool") is { Complete: true } or { Value: "0" }) throw new Exception("With a moved spool folder nobody knows whether documents are waiting, and the check says that none are.");
            if (await Count(null, complete: false) is { Complete: true }) throw new Exception("When the place of the spool folder can't be read, the check says that no document is waiting.");
        }
        finally { Directory.Delete(folder, true); }

        // Flags with the proxy bit, "proxy:8080", and "<local>;*.test" as what goes around it.
        string bytes = "180000000500000003000000" + "0a000000" + Convert.ToHexString("proxy:8080"u8) + "0e000000" + Convert.ToHexString("<local>;*.test"u8);
        var proxy = WindowsWinHttpProxyProbe.Interpret(new ToolResult(0, bytes + "\r\n", "", false));
        if (proxy.Raw != "Proxy|proxy:8080|<local>;*.test") throw new Exception("The list of addresses that go around the proxy is kept: " + proxy.Raw);
        if (proxy.Detail?.ToString() is not { } said || !said.Contains("<local>;*.test", StringComparison.Ordinal)) throw new Exception("The list is shown before the reset: " + proxy.Detail);
        Console.WriteLine("PASS: waiting documents are counted only in the folder Windows uses, and the whole proxy setting is shown and kept before a reset.");
    }
}
