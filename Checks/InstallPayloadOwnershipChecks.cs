using System.Diagnostics;
using System.IO;
using KillerBench.Services;

/// <summary>Uninstall and setup delete exactly what the installer put there. Every case here runs in a scratch folder.</summary>
internal static class InstallPayloadOwnershipChecks
{
    internal static void Run(string scratch)
    {
        ForeignFoldersOwnNothing(scratch);
        OnlyListedFilesGo(scratch);
        LinksAreNeverFollowed(scratch);
        ASwappedFolderIsNeverFollowed(scratch);
        OnlySetupsOwnLeftoversGo(scratch);
        TheScriptDoesTheSame(scratch);
    }

    private static void ForeignFoldersOwnNothing(string scratch)
    {
        foreach (var (name, manifest) in new (string, string?)[]
        {
            ("no-manifest", null), ("empty-manifest", ""), ("another-program", Line("Other.exe")), ("broken-line", Line("KillerBench.exe") + "KillerBench.dll\n"),
            ("goes-up", Line("KillerBench.exe") + Line("../outside.txt")), ("goes-up-later", Line("KillerBench.exe") + Line("sub/../../outside.txt")),
            ("absolute", Line("KillerBench.exe") + Line(@"C:\outside.txt")), ("rooted", Line("KillerBench.exe") + Line("/outside.txt")), ("stream", Line("KillerBench.exe") + Line("a.txt:b")),
        })
        {
            string folder = Folder(scratch, name);
            File.WriteAllText(Path.Combine(folder, "KillerBench.exe"), "x");
            if (manifest is not null) File.WriteAllText(Path.Combine(folder, "payload.manifest"), manifest);
            Require(InstallPayloadOwnership.Read(folder) is null, "A folder was taken for an installed copy: " + name);
        }
        Require(InstallPayloadOwnership.Read(Path.Combine(scratch, "missing")) is null && InstallPayloadOwnership.Read("") is null && InstallPayloadOwnership.Read(@"C:\") is null,
            "A missing folder or a whole drive was taken for an installed copy.");
        Console.WriteLine("PASS: a folder without KillerBench's own list of files owns nothing.");
    }

    private static void OnlyListedFilesGo(string scratch)
    {
        string clean = Install(scratch, "clean");
        File.SetAttributes(Path.Combine(clean, "KillerBench.dll"), FileAttributes.ReadOnly);
        Require(InstallPayloadOwnership.Remove(InstallPayloadOwnership.Read(clean)!) && !Directory.Exists(clean), "An installed copy with nothing else in it was left behind.");

        string shared = Install(scratch, "shared");
        string mine = Path.Combine(shared, "runtimes", "mine.txt"), folder = Path.Combine(shared, "my folder");
        File.WriteAllText(mine, "keep");
        Directory.CreateDirectory(folder);
        Require(!InstallPayloadOwnership.Remove(InstallPayloadOwnership.Read(shared)!), "A folder with somebody's own files was reported as gone.");
        Require(File.ReadAllText(mine) == "keep" && Directory.Exists(folder), "A file or folder that the installer didn't put there was deleted.");
        Require(Directory.GetFiles(shared, "*", SearchOption.AllDirectories).Length == 1 && !Directory.Exists(Path.Combine(shared, "runtimes", "win")),
            "Files of the program stayed beside somebody's own file.");
        Console.WriteLine("PASS: only listed files are deleted, and folders only when they are empty.");
    }

    private static void LinksAreNeverFollowed(string scratch)
    {
        string elsewhere = Folder(scratch, "elsewhere");
        Directory.CreateDirectory(Path.Combine(elsewhere, "win"));
        string victim = Path.Combine(elsewhere, "win", "native.dll");
        File.WriteAllText(victim, "keep");
        string folder = Install(scratch, "linked");
        Directory.Delete(Path.Combine(folder, "runtimes"), true);
        Link(Path.Combine(folder, "runtimes"), elsewhere);
        InstallPayloadOwnership.Remove(InstallPayloadOwnership.Read(folder)!);
        Require(File.ReadAllText(victim) == "keep" && !File.Exists(Path.Combine(folder, "KillerBench.exe")), "A link inside the program folder was followed out of it.");

        // The link appears after the list was read.
        string late = Install(scratch, "late");
        var owned = InstallPayloadOwnership.Read(late)!;
        Directory.Delete(Path.Combine(late, "runtimes"), true);
        Link(Path.Combine(late, "runtimes"), elsewhere);
        InstallPayloadOwnership.Remove(owned);
        Require(File.ReadAllText(victim) == "keep", "A link that appeared after the list was read was followed.");

        string real = Install(scratch, "real"), whole = Path.Combine(scratch, "whole-" + Guid.NewGuid().ToString("N"));
        Link(whole, real);
        Require(InstallPayloadOwnership.Read(whole) is null, "A program folder that is a link was accepted.");
        foreach (string link in new[] { Path.Combine(folder, "runtimes"), Path.Combine(late, "runtimes"), whole }) Directory.Delete(link);
        Console.WriteLine("PASS: a link is never followed out of the program folder.");
    }

    // Setup for everyone deletes the copy for one account with administrator rights, and that account can change the folder after its list was read.
    // So the folder itself, or one above it, becomes a link to a folder with files of the same names.
    internal static void ASwappedFolderIsNeverFollowed(string scratch)
    {
        foreach (string swapped in new[] { "the program folder", "the folder above it" })
        {
            string above = Folder(scratch, "account"), app = Path.Combine(above, "KillerBench");
            string protectedAbove = Folder(scratch, "protected"), victim = Path.Combine(protectedAbove, "KillerBench");
            Fill(app);
            Fill(victim);
            File.SetAttributes(Path.Combine(victim, "KillerBench.dll"), FileAttributes.ReadOnly);
            string[] before = Directory.GetFileSystemEntries(victim, "*", SearchOption.AllDirectories);
            var owned = InstallPayloadOwnership.Read(app)!;
            bool whole = swapped == "the program folder";
            string link = whole ? app : above;
            Directory.Move(link, link + "-moved");
            Link(link, whole ? victim : protectedAbove);

            bool gone = InstallPayloadOwnership.Remove(owned);

            Require(Directory.GetFileSystemEntries(victim, "*", SearchOption.AllDirectories).SequenceEqual(before),
                "Files outside the program folder were deleted, because " + swapped + " had become a link.");
            Require((File.GetAttributes(Path.Combine(victim, "KillerBench.dll")) & FileAttributes.ReadOnly) != 0, "A file outside the program folder lost its write protection.");
            Require(!gone, "A folder that is still there was reported as gone.");
            File.SetAttributes(Path.Combine(victim, "KillerBench.dll"), FileAttributes.Normal);
            Directory.Delete(link);
        }
        // A folder that nobody swapped still goes whole, also with a file that is write-protected and one that is in use for a moment.
        string plain = Install(scratch, "plain");
        File.SetAttributes(Path.Combine(plain, "KillerBench.dll"), FileAttributes.ReadOnly);
        var held = new FileStream(Path.Combine(plain, "KillerBench.exe"), FileMode.Open, FileAccess.Read, FileShare.Read);
        var closing = Task.Run(() => { Thread.Sleep(300); held.Dispose(); });
        Require(InstallPayloadOwnership.Remove(InstallPayloadOwnership.Read(plain)!) && !Directory.Exists(plain), "A program folder that nobody swapped stayed.");
        closing.Wait();
        Console.WriteLine("PASS: nothing is deleted through a program folder that became a link after its list was read.");
    }

    private static void OnlySetupsOwnLeftoversGo(string scratch)
    {
        string parent = Folder(scratch, "programs"), id = Guid.NewGuid().ToString("N"), app = Path.Combine(parent, "KillerBench");
        string previous = app + ".previous-" + id, staging = app + ".staging-" + id;
        Fill(app);
        Fill(previous);
        // Setup writes the list last, so an interrupted one left files without it.
        Fill(staging);
        File.Delete(Path.Combine(staging, "payload.manifest"));
        string[] others = [app + ".previous-notes", app + ".previous-" + id + "-copy", app + ".previous-" + id[..31], app + ".backup-" + id, app + "2.previous-" + id, Path.Combine(parent, "My KillerBench.previous-" + id)];
        foreach (string other in others) Fill(other);
        string linked = app + ".previous-" + Guid.NewGuid().ToString("N");
        Link(linked, others[0]);

        var found = InstallPayloadOwnership.LeftoverSiblings(app);
        Require(found.SequenceEqual(new[] { previous, staging }), "The wrong folders were taken for setup's own: " + string.Join(", ", found));
        Require(InstallPayloadOwnership.ReadLeftovers(app).Count == 1, "A folder without a list was accepted without knowing what setup puts there.");
        foreach (var owned in InstallPayloadOwnership.ReadLeftovers(app, ["KillerBench.exe", "KillerBench.dll", "runtimes/win/native.dll"]))
            Require(InstallPayloadOwnership.Remove(owned), "A leftover of setup stayed: " + owned.Root);
        Require(others.Append(app).All(folder => File.Exists(Path.Combine(folder, "KillerBench.exe"))), "A folder that only looks like one of setup's was touched.");
        Directory.Delete(linked);
        Console.WriteLine("PASS: only the folders setup itself made beside the program are cleared.");
    }

    // The script runs in a real cmd, with a name that cmd would otherwise take apart, while a file is still in use.
    private static void TheScriptDoesTheSame(string scratch)
    {
        string parent = Folder(scratch, "José & 100%TEMP% (1)!"), app = Path.Combine(parent, "KillerBench"), old = app + ".previous-" + Guid.NewGuid().ToString("N");
        Fill(app);
        Fill(old);
        string mine = Path.Combine(app, "mine.txt");
        File.WriteAllText(mine, "keep");
        string script = Path.Combine(Folder(scratch, "script"), "remove.bat");
        InstallPayloadOwnership.WriteRemovalScript(script, [InstallPayloadOwnership.Read(app)!, .. InstallPayloadOwnership.ReadLeftovers(app)], removeFolder: true);
        using var held = new FileStream(Path.Combine(app, "KillerBench.exe"), FileMode.Open, FileAccess.Read, FileShare.Read);
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe")) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Environment.SystemDirectory };
        foreach (string argument in new[] { "/d", "/c", script }) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        Thread.Sleep(3500);
        Require(!process.HasExited && File.Exists(held.Name), "The script gave up while the program was still closing.");
        held.Dispose();
        if (!process.WaitForExit(20_000)) { process.Kill(true); throw new Exception("The uninstall script didn't end."); }
        Require(Directory.GetFileSystemEntries(app).SequenceEqual([mine]) && File.ReadAllText(mine) == "keep", "The script left program files, or took somebody's own: " + string.Join(", ", Directory.GetFileSystemEntries(app)));
        Require(!Directory.Exists(old), "The script left the old copy.");
        Require(!Directory.Exists(Path.GetDirectoryName(script)), "The script left itself behind.");
        Console.WriteLine("PASS: the uninstall script waits for the program and deletes only its files.");
    }

    private static string Install(string scratch, string name)
    {
        string folder = Path.Combine(scratch, name + "-" + Guid.NewGuid().ToString("N"));
        Fill(folder);
        return folder;
    }

    private static void Fill(string folder)
    {
        Directory.CreateDirectory(Path.Combine(folder, "runtimes", "win"));
        foreach (string file in new[] { "KillerBench.exe", "KillerBench.dll", @"runtimes\win\native.dll" }) File.WriteAllText(Path.Combine(folder, file), "program");
        File.WriteAllText(Path.Combine(folder, "payload.manifest"), Line("KillerBench.exe") + Line("KillerBench.dll") + Line("runtimes/win/native.dll"));
    }

    private static string Folder(string scratch, string name)
    {
        string folder = Path.Combine(scratch, name + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static void Link(string link, string target)
    {
        var start = new ProcessStartInfo("cmd.exe") { UseShellExecute = false, CreateNoWindow = true };
        foreach (string argument in new[] { "/d", "/c", "mklink", "/J", link, target }) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        if (!process.WaitForExit(15_000) || process.ExitCode != 0) throw new Exception("The link for this check could not be made.");
    }

    private static string Line(string name) => new string('0', 64) + "\t7\t" + name + "\n";
    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
}
