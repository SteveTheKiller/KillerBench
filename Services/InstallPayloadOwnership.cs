using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace KillerBench.Services;

/// <summary>
/// Names what a KillerBench program folder owns, so uninstall and setup delete those files and nothing else. The list is
/// the payload manifest the installer wrote. A folder without one owns nothing, a link is never followed, and a folder
/// goes only when it is empty. From KillerPDF's class of the same name. The app and the installer both compile it.
/// </summary>
public static class InstallPayloadOwnership
{
    private const string ManifestName = "payload.manifest", ProductExecutable = "KillerBench.exe";
    private const long ManifestLimit = 4 * 1024 * 1024;

    /// <summary>Absolute paths of the owned files, and of the owned folders, deepest first.</summary>
    public sealed class OwnedPayload
    {
        internal OwnedPayload(string root, IReadOnlyList<string> files, IReadOnlyList<string> directories)
        {
            Root = root;
            Files = files;
            Directories = directories;
        }

        public string Root { get; }
        public IReadOnlyList<string> Files { get; }
        public IReadOnlyList<string> Directories { get; }
    }

    /// <summary>
    /// Reads the manifest in <paramref name="directory"/>. Null when the folder is missing or reached through a link, or when
    /// its manifest is missing, names a path outside the folder, or isn't KillerBench's. <paramref name="payloadNames"/> stands
    /// in for a missing manifest: setup writes it last, so a folder of an interrupted setup has none.
    /// </summary>
    public static OwnedPayload? Read(string directory, IReadOnlyCollection<string>? payloadNames = null)
    {
        if (string.IsNullOrWhiteSpace(directory)) return null;
        string root = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (!Directory.Exists(root) || Path.GetDirectoryName(root) == null) return null;
        for (var folder = new DirectoryInfo(root); folder != null; folder = folder.Parent)
            if ((folder.Attributes & FileAttributes.ReparsePoint) != 0) return null;

        var manifest = new FileInfo(Path.Combine(root, ManifestName));
        var names = new List<string>();
        if (manifest.Exists)
        {
            if ((manifest.Attributes & FileAttributes.ReparsePoint) != 0 || manifest.Length > ManifestLimit) return null;
            foreach (string line in File.ReadLines(manifest.FullName))
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#", StringComparison.Ordinal)) continue;
                string[] parts = line.Split(new[] { '\t' }, 3);
                if (parts.Length != 3) return null;
                names.Add(parts[2]);
            }
        }
        else if (payloadNames != null) names.AddRange(payloadNames);
        if (!names.Contains(ProductExecutable, StringComparer.OrdinalIgnoreCase)) return null;

        var files = new List<string>();
        var directories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string name in names)
        {
            string relative = name.Replace('/', Path.DirectorySeparatorChar);
            if (Path.IsPathRooted(relative) || relative.IndexOf(':') >= 0 ||
                relative.Split(Path.DirectorySeparatorChar).Any(part => string.IsNullOrWhiteSpace(part) || part == "." || part == "..")) return null;
            string path = Path.Combine(root, relative);
            if (PassesLink(root, path)) continue;
            files.Add(path);
            for (string? parent = Path.GetDirectoryName(path); parent != null && parent.Length > root.Length; parent = Path.GetDirectoryName(parent))
                directories.Add(parent);
        }
        if (manifest.Exists) files.Add(manifest.FullName);
        return new OwnedPayload(root, files,
            directories.OrderByDescending(path => path.Length).ThenBy(path => path, StringComparer.OrdinalIgnoreCase).ToList());
    }

    /// <summary>Deletes the owned files and then the owned folders that are empty. A file that is still in use is tried again for
    /// about two seconds. True when the folder itself is gone.</summary>
    public static bool Remove(OwnedPayload owned)
    {
        if (owned == null) throw new ArgumentNullException(nameof(owned));
        for (int attempt = 0; attempt < 5; attempt++)
        {
            if (attempt > 0) Thread.Sleep(200 * attempt);
            foreach (string file in owned.Files)
                Try(() =>
                {
                    if (!File.Exists(file) || PassesLink(owned.Root, file)) return;
                    if ((File.GetAttributes(file) & FileAttributes.ReadOnly) != 0) File.SetAttributes(file, FileAttributes.Normal);
                    File.Delete(file);
                });
            if (owned.Files.Any(File.Exists)) continue;
            foreach (string folder in owned.Directories)
                Try(() => { if (Directory.Exists(folder) && !PassesLink(owned.Root, folder)) Directory.Delete(folder, false); });
            Try(() => Directory.Delete(owned.Root, false));
            break;
        }
        return !Directory.Exists(owned.Root);
    }

    /// <summary>The folders setup made beside <paramref name="destination"/> while it installed: its name, ".staging-" or
    /// ".previous-", and 32 hex digits. A folder with any other name isn't one of them, and neither is a link.</summary>
    public static IReadOnlyList<string> LeftoverSiblings(string destination)
    {
        string full = Path.GetFullPath(destination).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string? parent = Path.GetDirectoryName(full);
        if (parent == null || !Directory.Exists(parent)) return Array.Empty<string>();
        var made = new Regex("^" + Regex.Escape(Path.GetFileName(full)) + @"\.(staging|previous)-[0-9a-f]{32}\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        try
        {
            return new DirectoryInfo(parent).GetDirectories()
                .Where(folder => made.IsMatch(folder.Name) && (folder.Attributes & FileAttributes.ReparsePoint) == 0)
                .Select(folder => folder.FullName).OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToList();
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { return Array.Empty<string>(); }
    }

    /// <summary>What the folders beside <paramref name="destination"/> own.</summary>
    public static IReadOnlyList<OwnedPayload> ReadLeftovers(string destination, IReadOnlyCollection<string>? payloadNames = null)
    {
        var found = new List<OwnedPayload>();
        foreach (string folder in LeftoverSiblings(destination))
            Try(() => { if (Read(folder, payloadNames) is { } owned) found.Add(owned); });
        return found;
    }

    /// <summary>
    /// Writes the script that deletes these files once this program has closed, and then itself. It names every file, and
    /// removes a folder only when it is empty. It tries for about thirty seconds while a file is still in use.
    /// </summary>
    public static void WriteRemovalScript(string path, IReadOnlyList<OwnedPayload> payloads, bool removeFolder)
    {
        if (payloads == null) throw new ArgumentNullException(nameof(payloads));
        // cmd reads a batch file in its console's code page, so the script switches to UTF-8 before the first path. Quotes keep
        // spaces and & apart, a percent sign has to be doubled, and delayed expansion would take an exclamation mark out.
        var script = new StringBuilder("@echo off\r\nsetlocal DisableDelayedExpansion\r\nchcp 65001 >nul\r\nset /a tries=0\r\n:again\r\nping -n 2 127.0.0.1 >nul\r\n");
        foreach (var owned in payloads)
        {
            foreach (string file in owned.Files) script.Append("if exist ").Append(Quoted(file)).Append(" del /f /q ").Append(Quoted(file)).Append(" >nul 2>&1\r\n");
            foreach (string folder in owned.Directories) script.Append("rmdir ").Append(Quoted(folder)).Append(" >nul 2>&1\r\n");
            script.Append("rmdir ").Append(Quoted(owned.Root)).Append(" >nul 2>&1\r\n");
        }
        script.Append("set /a tries+=1\r\nif %tries% geq 30 goto done\r\n");
        foreach (var owned in payloads)
            foreach (string file in owned.Files) script.Append("if exist ").Append(Quoted(file)).Append(" goto again\r\n");
        script.Append(":done\r\n").Append(removeFolder ? "del \"%~f0\" & rd \"%~dp0.\"\r\n" : "del \"%~f0\"\r\n");
        File.WriteAllText(path, script.ToString(), new UTF8Encoding(false));

        static string Quoted(string value) => "\"" + value.Replace("%", "%%") + "\"";
    }

    // Whether the path, or a folder between it and the root, is a link to somewhere else.
    private static bool PassesLink(string root, string path)
    {
        for (string? current = path; current != null && current.Length > root.Length; current = Path.GetDirectoryName(current))
            try { if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) return true; }
            catch (Exception error) when (error is FileNotFoundException || error is DirectoryNotFoundException) { }
        return false;
    }

    private static void Try(Action action)
    {
        try { action(); }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { }
    }
}
