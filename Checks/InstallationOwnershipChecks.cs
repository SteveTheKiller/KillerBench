using System.IO;
using System.Security.Cryptography;
using System.Diagnostics;
using KillerBench.Services;

internal static class InstallationOwnershipChecks
{
    /// <summary>The Store package carries runtime files that change between versions, so setup accepts an earlier
    /// install only when its inventory digest is embedded. Every released version needs both package kinds listed.</summary>
    private static void EveryReleaseHasTrustedInventories()
    {
        string current = System.Xml.Linq.XDocument.Load(CheckSource.Find("KillerBench.csproj")).Descendants("Version").First().Value;
        var listed = File.ReadAllLines(CheckSource.Find(Path.Combine("Packaging", "PayloadHistory.txt")))
            .Where(line => !string.IsNullOrWhiteSpace(line) && !line.StartsWith('#'))
            .Select(line => line.Split('\t')).ToArray();
        if (listed.Any(fields => fields.Length != 3 || fields[0].Length != 64 || !fields[0].All(Uri.IsHexDigit)))
            throw new Exception("PayloadHistory.txt holds a line the launcher would reject.");
        if (listed.Select(fields => fields[0]).Distinct(StringComparer.OrdinalIgnoreCase).Count() != listed.Length)
            throw new Exception("PayloadHistory.txt lists one inventory for two packages.");
        string[] released = File.ReadAllLines(CheckSource.Find("CHANGELOG.md"))
            .Select(line => System.Text.RegularExpressions.Regex.Match(line, @"^## \[(\d+\.\d+\.\d+)\] - \d{4}-\d{2}-\d{2}"))
            .Where(match => match.Success).Select(match => match.Groups[1].Value).Where(version => version != current).ToArray();
        if (released.Length == 0) throw new Exception("No released versions were read from the changelog.");
        string[] missing = released.SelectMany(version => new[] { "Installer", "Store" }.Select(kind => (version, kind)))
            .Where(package => listed.Count(fields => fields[1] == package.version && fields[2] == package.kind) != 1)
            .Select(package => package.version + " " + package.kind).ToArray();
        if (missing.Length != 0)
            throw new Exception("Setup would refuse to update these released packages, because PayloadHistory.txt does not list them: " + string.Join(", ", missing));
        Console.WriteLine("PASS: setup recognizes the installer and Store package of every earlier release.");
    }

    internal static void Run(string scratch)
    {
        EveryReleaseHasTrustedInventories();
        string directory =Path.Combine(scratch, "unowned-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(directory, "Documents"));
        string sentinel = Path.Combine(directory, "Documents", "keep.txt");
        File.WriteAllText(sentinel, "Unrelated sentinel must remain intact.");
        bool refused = false;
        try { InstallationOwnership.ValidateDestination(directory, ["KillerBench.exe"], null, _ => true); }
        catch (InvalidOperationException) { refused = true; }
        if (!refused || File.ReadAllText(sentinel) != "Unrelated sentinel must remain intact.")
            throw new Exception("Setup accepted a nonempty unowned destination containing unrelated sentinel files.");
        string empty = Path.Combine(scratch, "empty-" + Guid.NewGuid().ToString("N"));
        InstallationOwnership.ValidateDestination(empty, ["KillerBench.exe"], null, _ => false);
        Directory.CreateDirectory(empty);
        InstallationOwnership.ValidateDestination(empty, ["KillerBench.exe"], null, _ => false);

        string owned = Path.Combine(scratch, "owned-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(owned);
        string exe = Path.Combine(owned, "KillerBench.exe");
        File.WriteAllText(exe, "Synthetic old product executable");
        string inventory = Entry(exe, "KillerBench.exe");
        File.WriteAllText(Path.Combine(owned, "payload.manifest"), inventory);
        InstallationOwnership.ValidateDestination(owned, ["KillerBench.exe"], exe, _ => true);
        if (!InstallationOwnership.UserCopyCleared(null, () => false) || !InstallationOwnership.UserCopyCleared("", () => false) ||
            InstallationOwnership.UserCopyCleared(exe, () => false) || !InstallationOwnership.UserCopyCleared(exe, () => true))
            throw new Exception("A machine install must pass when no user copy exists and report a registered copy it could not remove.");
        InstallationOwnership.ValidateDestination(owned, ["KillerBench.exe"], null, _ => true);
        try { InstallationOwnership.ValidateDestination(owned, ["KillerBench.exe"], null, _ => false); throw new Exception("An untrusted retained installation was accepted."); }
        catch (InvalidOperationException) { }
        string removed = Path.Combine(owned, "old-component.dll");
        File.WriteAllText(removed, "Verified prior payload component removed from the new package");
        File.WriteAllText(Path.Combine(owned, "payload.manifest"), inventory + Entry(removed, "old-component.dll"));
        string priorDigest = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(owned, "payload.manifest"))));
        InstallationOwnership.ValidateDestination(owned, ["KillerBench.exe"], exe, _ => true, [priorDigest]);
        File.AppendAllText(Path.Combine(owned, "payload.manifest"), Entry(removed, "claimed-user-file.txt"));
        refused = false;
        try { InstallationOwnership.ValidateDestination(owned, ["KillerBench.exe"], exe, _ => true, [priorDigest]); }
        catch (InvalidOperationException) { refused = true; }
        if (!refused || !File.Exists(removed)) throw new Exception("A forged prior inventory was accepted or previous payload was lost.");
        File.Delete(removed);
        File.WriteAllText(Path.Combine(owned, "payload.manifest"), inventory);
        foreach (string invalid in new[] { "wrong-registration", "untrusted", "changed-payload", "unknown-file", "forged-inventory" })
        {
            string extra = Path.Combine(owned, "keep.txt");
            File.WriteAllText(exe, invalid == "changed-payload" ? "Modified data" : "Synthetic old product executable");
            File.WriteAllText(Path.Combine(owned, "payload.manifest"), inventory);
            if (invalid is "unknown-file" or "forged-inventory") File.WriteAllText(extra, "Preserved unrelated document");
            if (invalid == "forged-inventory") File.AppendAllText(Path.Combine(owned, "payload.manifest"), Entry(extra, "keep.txt"));
            refused = false;
            try { InstallationOwnership.ValidateDestination(owned, ["KillerBench.exe"], invalid == "wrong-registration" ? Path.Combine(scratch, "Other", "KillerBench.exe") : exe, _ => invalid != "untrusted"); }
            catch (InvalidOperationException) { refused = true; }
            if (!refused || !File.Exists(exe) || File.Exists(extra) && File.ReadAllText(extra) != "Preserved unrelated document")
                throw new Exception("Setup failed to preserve/refuse ownership case " + invalid + ".");
            if (File.Exists(extra)) File.Delete(extra);
        }

        bool metadataRemoved = false;
        if (!InstallationOwnership.Unregister(directory, Path.Combine(directory, "KillerBench.exe"), () => metadataRemoved = true) ||
            !metadataRemoved || File.ReadAllText(sentinel) != "Unrelated sentinel must remain intact.")
            throw new Exception("Unregistering a matching copy removed its application folder or unrelated files.");
        metadataRemoved = false;
        if (InstallationOwnership.Unregister(directory, exe, () => metadataRemoved = true) || metadataRemoved)
            throw new Exception("Unregistering one folder changed another installation's metadata.");
        StartupEntryCases();

        string link = Path.Combine(scratch, "redirected-" + Guid.NewGuid().ToString("N"));
        var start = new ProcessStartInfo("cmd.exe") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (string argument in new[] { "/d", "/c", "mklink", "/J", Path.GetFullPath(link), Path.GetFullPath(directory) }) start.ArgumentList.Add(argument);
        using (var process = Process.Start(start) ?? throw new Exception("Owned scratch junction fixture did not start."))
        {
            var fixtureError = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(15_000)) { process.Kill(true); throw new Exception("Owned scratch junction fixture timed out."); }
            if (process.ExitCode != 0) throw new Exception("Owned scratch junction fixture failed: " + fixtureError.GetAwaiter().GetResult());
        }
        try
        {
            refused = false;
            try { InstallationOwnership.ValidateDestination(link, ["KillerBench.exe"], Path.Combine(link, "KillerBench.exe"), _ => true); }
            catch (InvalidOperationException) { refused = true; }
            if (!refused || File.ReadAllText(sentinel) != "Unrelated sentinel must remain intact.")
                throw new Exception("A redirected installation destination was accepted or its target changed.");
        }
        finally { Directory.Delete(link); }
        PublicationCases(scratch);
        InstallPayloadOwnershipChecks.Run(scratch);
    }

    /// <summary>Two copies can be installed at once, for everyone and for one account, and "Start with Windows" is one entry for
    /// both. An uninstall takes it only when it starts the copy that goes.</summary>
    private static void StartupEntryCases()
    {
        const string mine = @"C:\Users\one\AppData\Local\Programs\KillerBench", other = @"C:\Program Files\KillerBench";
        foreach (var (command, goes) in new (string?, bool)[]
        {
            ("\"" + mine + "\\KillerBench.exe\" --minimized", true), (mine.ToUpperInvariant() + @"\killerbench.exe --minimized", true),
            ("\"" + mine + "\\KillerBench.exe\"", true), ("\"" + other + "\\KillerBench.exe\" --minimized", false),
            (other + @"\KillerBench.exe --minimized", false), ("\"" + mine + " 2\\KillerBench.exe\" --minimized", false),
            (@"D:\Portable\KillerBench.exe", false), ("\"", false), ("", false), (null, false),
        })
        {
            bool removed = false;
            InstallationOwnership.RemoveStartup(mine + @"\", command, () => removed = true);
            if (removed != goes) throw new Exception((goes ? "The startup entry of the removed copy stayed: " : "The startup entry of another copy was removed: ") + command);
        }
        Console.WriteLine("PASS: an uninstall removes Start with Windows only when it starts the removed copy.");
    }

    private static void PublicationCases(string scratch)
    {
        foreach (string mode in new[] { "clean", "success", "registration-failed", "rename-failed" })
        {
            string folder = Path.Combine(scratch, "publication-" + Guid.NewGuid().ToString("N"));
            string destination = Path.Combine(folder, "app"), staging = Path.Combine(folder, "app.staging-fixture");
            Directory.CreateDirectory(destination);
            Directory.CreateDirectory(staging);
            string oldExe = Path.Combine(destination, "KillerBench.exe");
            File.WriteAllText(oldExe, "Old payload must be preserved");
            File.WriteAllText(Path.Combine(destination, "payload.manifest"), Entry(oldExe, "KillerBench.exe"));
            File.WriteAllText(Path.Combine(staging, "KillerBench.exe"), "New prepared payload");
            var retained = new List<string>();
            bool failed = false;
            try
            {
                InstallationOwnership.PublishPreparedDirectory(destination, staging,
                    path => InstallationOwnership.ValidateDestination(path, ["KillerBench.exe"], oldExe, _ => true), () =>
                    {
                        string backup = Directory.GetDirectories(folder, "app.previous-*").Single();
                        if (File.ReadAllText(Path.Combine(backup, "KillerBench.exe")) != "Old payload must be preserved")
                            throw new Exception("The old copy was gone before the new one was registered.");
                        if (mode != "clean") File.WriteAllText(Path.Combine(backup, "inserted-after-validation.txt"), "Unowned sentinel inserted after final validation");
                        if (mode == "registration-failed") throw new IOException("Substituted registration failure.");
                    }, retained.Add,
                    (source, target) =>
                    {
                        if (mode == "rename-failed" && source == staging)
                        {
                            Directory.CreateDirectory(destination);
                            File.WriteAllText(Path.Combine(destination, "foreign.txt"), "Concurrent foreign destination");
                            throw new IOException("Substituted rename failure after a foreign destination appeared.");
                        }
                        Directory.Move(source, target);
                    });
            }
            catch (IOException) { failed = true; }
            if (failed != mode.EndsWith("-failed", StringComparison.Ordinal)) throw new Exception("Setup reported the wrong result for publication case " + mode + ".");
            if (mode == "clean")
            {
                if (Directory.GetDirectories(folder, "app.previous-*").Length != 0 || retained.Count != 0 ||
                    File.ReadAllText(Path.Combine(destination, "KillerBench.exe")) != "New prepared payload")
                    throw new Exception("An update left the old copy of the program behind.");
                continue;
            }
            // A file nobody can account for keeps the old folder, but not the program in it. After a failure everything is kept.
            string previous = Directory.GetDirectories(folder, "app.previous-*").Single();
            string oldCopy = Path.Combine(previous, "KillerBench.exe");
            if (!retained.Contains(previous) || (mode == "success" ? File.Exists(oldCopy) : File.ReadAllText(oldCopy) != "Old payload must be preserved"))
                throw new Exception("Setup did not clear/preserve or report the previous root for publication case " + mode + ".");
            if (mode == "rename-failed")
            {
                if (File.ReadAllText(Path.Combine(destination, "foreign.txt")) != "Concurrent foreign destination" ||
                    File.ReadAllText(Path.Combine(staging, "KillerBench.exe")) != "New prepared payload" || !retained.Contains(staging) || !retained.Contains(destination))
                    throw new Exception("Failed publication removed a foreign destination or staged recovery content.");
            }
            else if (File.ReadAllText(Path.Combine(destination, "KillerBench.exe")) != "New prepared payload" ||
                File.ReadAllText(Path.Combine(previous, "inserted-after-validation.txt")) != "Unowned sentinel inserted after final validation" ||
                mode == "registration-failed" && !retained.Contains(destination))
                throw new Exception("Publication cleanup lost a post-validation sentinel, new payload, or recovery path.");
        }
        RestoredPublicationCase(scratch);
    }

    private static void RestoredPublicationCase(string scratch)
    {
        // The staged payload cannot be moved in, so the previous install is moved back. The restored
        // live install is not recovery data and must never be reported as retained.
        string folder = Path.Combine(scratch, "publication-" + Guid.NewGuid().ToString("N"));
        string destination = Path.Combine(folder, "app"), staging = Path.Combine(folder, "app.staging-fixture");
        Directory.CreateDirectory(destination);
        Directory.CreateDirectory(staging);
        string oldExe = Path.Combine(destination, "KillerBench.exe");
        File.WriteAllText(oldExe, "Old payload must be preserved");
        File.WriteAllText(Path.Combine(staging, "KillerBench.exe"), "New prepared payload");
        var retained = new List<string>();
        bool failed = false;
        try
        {
            InstallationOwnership.PublishPreparedDirectory(destination, staging, _ => { }, () => { }, retained.Add,
                (source, target) =>
                {
                    if (source == staging) throw new IOException("Substituted staging move failure.");
                    Directory.Move(source, target);
                });
        }
        catch (IOException) { failed = true; }
        if (!failed || File.ReadAllText(oldExe) != "Old payload must be preserved" || Directory.GetDirectories(folder, "app.previous-*").Length != 0)
            throw new Exception("A failed staging move did not restore the previous install.");
        if (retained.Contains(destination) || !retained.Contains(staging))
            throw new Exception("Setup reported the restored live install as retained recovery data, or lost the staging path: " + string.Join(", ", retained));
        Console.WriteLine("PASS: a restored live install is not reported as retained recovery data.");
    }

    private static string Entry(string path, string name)
        => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))) + "\t" + new FileInfo(path).Length + "\t" + name + "\n";
}
