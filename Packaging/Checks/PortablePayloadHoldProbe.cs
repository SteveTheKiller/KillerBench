using System;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;

/// <summary>
/// An elevated portable run extracts under ProgramData into a folder only SYSTEM and Administrators can change,
/// and every run holds its payload so nothing can be rewritten, deleted or renamed while the child uses it.
/// </summary>
internal static class PortablePayloadHoldProbe
{
    [STAThread]
    private static int Main()
    {
        string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        if (!KillerLauncher.Program.ElevatedPortableRoot.StartsWith(programData + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new Exception("An elevated portable run does not extract under ProgramData: " + KillerLauncher.Program.ElevatedPortableRoot);

        string root = Path.Combine(Path.GetTempPath(), "KillerBench-hold-" + Guid.NewGuid().ToString("N"));
        string protectedLeaf = Path.Combine(root, "protected");
        Directory.CreateDirectory(root);
        try
        {
            KillerLauncher.Program.CreateProtectedDirectory(protectedLeaf);
            var security = new DirectoryInfo(protectedLeaf).GetAccessControl();
            if (!security.AreAccessRulesProtected)
                throw new Exception("The elevated portable folder inherits access from its parent.");
            var identities = security.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>()
                .Select(r => r.IdentityReference.Value).Distinct().OrderBy(s => s).ToArray();
            if (!identities.SequenceEqual(new[] { "S-1-5-18", "S-1-5-32-544" }))
                throw new Exception("The elevated portable folder grants access beyond SYSTEM and Administrators: " + string.Join(", ", identities));
            bool refusedExisting = false;
            try { KillerLauncher.Program.CreateProtectedDirectory(protectedLeaf); }
            catch (IOException) { refusedExisting = true; }
            if (!refusedExisting) throw new Exception("The elevated portable folder accepted a folder that already existed.");

            string leaf = Path.Combine(root, "payload");
            using (var hold = new KillerLauncher.PortablePayloadHold())
            {
                Directory.CreateDirectory(leaf);
                hold.HoldDirectory(leaf);
                KillerLauncher.Program.ExtractAndVerify(leaf, hold, Payload());
                string file = Directory.GetFiles(leaf, "*", SearchOption.AllDirectories).First(p => hold.Holds(p));
                Refused(() => File.OpenWrite(file).Dispose(), "A held payload file could be rewritten.");
                Refused(() => File.Delete(file), "A held payload file could be deleted.");
                Refused(() => Directory.Move(leaf, leaf + "-moved"), "The held payload folder could be renamed.");
                using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read)) { }
            }
            Directory.Move(leaf, leaf + "-released");

            if (KillerFamily.Deployment.InstallerExitCodes.IsElevated())
            {
                // The real ProgramData ancestry, which the install validator would refuse because Users can add folders there.
                string product = Path.Combine(programData, "KillerBench-hold-probe-" + Guid.NewGuid().ToString("N"));
                try { KillerLauncher.Program.PrepareElevatedPortableDirectory(Path.Combine(product, "Portable"), Path.Combine(product, "Portable", "run")); }
                finally { try { Directory.Delete(product, true); } catch (Exception) { } }
                // A root a user made first inherits ProgramData's create access and must be refused before any sweep.
                string planted = Path.Combine(programData, "KillerBench-planted-probe-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(Path.Combine(planted, "Portable"));
                try { Refused(() => KillerLauncher.Program.PrepareElevatedPortableRoot(Path.Combine(planted, "Portable")), "An elevated run accepted a portable root with inherited user access."); }
                finally { try { Directory.Delete(planted, true); } catch (Exception) { } }
                Console.WriteLine("PASS elevated portable folders validate under the real ProgramData.");
            }
            else Console.WriteLine("SKIP the ProgramData ancestry check needs an elevated run.");
        }
        finally
        {
            // The protected folder has no rights for the person who runs this without elevation. They own it, so they can give themselves some.
            try
            {
                using (var me = WindowsIdentity.GetCurrent())
                {
                    var open = new DirectoryInfo(protectedLeaf).GetAccessControl(AccessControlSections.Access);
                    open.AddAccessRule(new FileSystemAccessRule(me.User!, FileSystemRights.FullControl, AccessControlType.Allow));
                    new DirectoryInfo(protectedLeaf).SetAccessControl(open);
                }
                Directory.Delete(root, true);
            }
            catch (Exception) { }
        }
        if (Directory.Exists(root)) throw new Exception("This check left its folder behind: " + root);
        Console.WriteLine("PASS elevated portable runs extract to an admin-only folder and hold their payload while it runs.");
        return 0;
    }

    private static Stream Payload()
    {
        byte[] exe = System.Text.Encoding.ASCII.GetBytes("MZ stand-in payload for the hold probe");
        string hash;
        using (var sha = System.Security.Cryptography.SHA256.Create())
            hash = BitConverter.ToString(sha.ComputeHash(exe)).Replace("-", string.Empty);
        var zip = new MemoryStream();
        using (var archive = new System.IO.Compression.ZipArchive(zip, System.IO.Compression.ZipArchiveMode.Create, true))
        {
            using (var entry = archive.CreateEntry("KillerBench.exe").Open()) entry.Write(exe, 0, exe.Length);
            using (var writer = new StreamWriter(archive.CreateEntry("payload.manifest").Open()))
                writer.Write(hash + "\t" + exe.Length + "\tKillerBench.exe\n");
        }
        zip.Position = 0;
        return zip;
    }

    private static void Refused(Action action, string failure)
    {
        try { action(); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidOperationException) { return; }
        throw new Exception(failure);
    }
}
