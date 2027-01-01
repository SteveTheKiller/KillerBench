using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32.SafeHandles;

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
    /// about two seconds. Setup for everyone does this with administrator rights to a folder that the account can still change,
    /// so each one is opened first, and only what Windows then reports as being inside this very folder goes. True when the
    /// folder itself is gone.</summary>
    public static bool Remove(OwnedPayload owned)
    {
        if (owned == null) throw new ArgumentNullException(nameof(owned));
        string? real = WithoutLinks(owned.Root);
        for (int attempt = 0; real != null && attempt < 5; attempt++)
        {
            if (attempt > 0) Thread.Sleep(200 * attempt);
            foreach (string file in owned.Files) Delete(file, folder: false);
            if (owned.Files.Any(File.Exists)) continue;
            foreach (string folder in owned.Directories) Delete(folder, folder: true);
            Delete(owned.Root, folder: true);
            break;
        }
        return !Directory.Exists(owned.Root);

        void Delete(string path, bool folder) => DeleteOpened(path, real + path.Substring(owned.Root.Length), folder);
    }

    // Where the folder has to be when no link leads to it: the drive's own place and then the names as they are written out in full.
    private static string? WithoutLinks(string folder)
    {
        string drive = Path.GetPathRoot(folder)!;
        using var handle = CreateFileW(Extended(drive), ReadAttributes, ShareAll, IntPtr.Zero, OpenExisting, OpenFolder, IntPtr.Zero);
        string? place = handle.IsInvalid ? null : PlaceOf(handle);
        var names = new StringBuilder(LongestPath);
        uint length = GetLongPathNameW(Extended(folder), names, LongestPath);
        if (place == null || length == 0 || length >= LongestPath) return null;
        return place.TrimEnd('\\') + "\\" + names.ToString().Substring(Extended(drive).Length).TrimStart('\\');
    }

    // Opens the thing itself and not what a link leads to, and deletes it through the same handle, so nothing can change in between.
    private static void DeleteOpened(string path, string expected, bool folder)
    {
        using var handle = CreateFileW(Extended(path), DeleteAccess | ReadAttributes | WriteAttributes, ShareAll, IntPtr.Zero, OpenExisting, OpenLinkItself | (folder ? OpenFolder : 0), IntPtr.Zero);
        if (handle.IsInvalid || !expected.Equals(PlaceOf(handle), StringComparison.OrdinalIgnoreCase)) return;
        if (!GetFileInformationByHandleEx(handle, AttributeTagInfo, out AttributeTag found, 8)) return;
        var attributes = (FileAttributes)found.Attributes;
        if ((attributes & FileAttributes.ReparsePoint) != 0 || ((attributes & FileAttributes.Directory) != 0) != folder) return;
        // The name goes at once, as with File.Delete, also while a virus scanner still looks at the file, and write protection doesn't matter.
        int now = 0x1 | 0x2 | 0x10;
        if (SetFileInformationByHandle(handle, DispositionInfoEx, ref now, sizeof(int))) return;
        // File systems and versions of Windows that don't know this do it the older way.
        if ((attributes & FileAttributes.ReadOnly) != 0)
        {
            var plain = new BasicInfo { Attributes = (uint)FileAttributes.Normal };
            SetFileInformationByHandle(handle, BasicInfoClass, ref plain, 40);
        }
        int delete = 1;
        SetFileInformationByHandle(handle, DispositionInfo, ref delete, 1);
    }

    private static string? PlaceOf(SafeFileHandle handle)
    {
        var place = new StringBuilder(LongestPath);
        uint length = GetFinalPathNameByHandleW(handle, place, LongestPath, 0);
        return length == 0 || length >= LongestPath ? null : place.ToString();
    }

    // The form that Windows reports places in, which also has no limit of 260 characters.
    private static string Extended(string path) => path.StartsWith(@"\\?\", StringComparison.Ordinal) ? path
        : path.StartsWith(@"\\", StringComparison.Ordinal) ? @"\\?\UNC\" + path.Substring(2) : @"\\?\" + path;

    private const int LongestPath = 32768, BasicInfoClass = 0, DispositionInfo = 4, AttributeTagInfo = 9, DispositionInfoEx = 21;
    private const uint DeleteAccess = 0x10000, ReadAttributes = 0x80, WriteAttributes = 0x100, ShareAll = 7, OpenExisting = 3, OpenLinkItself = 0x00200000, OpenFolder = 0x02000000;

    [StructLayout(LayoutKind.Sequential)]
    private struct AttributeTag { public uint Attributes, Tag; }

    // A time of 0 stays as it is.
    [StructLayout(LayoutKind.Sequential)]
    private struct BasicInfo { public long Created, Accessed, Written, Changed; public uint Attributes, Unused; }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern uint GetFinalPathNameByHandleW(SafeFileHandle handle, StringBuilder path, uint size, uint flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern uint GetLongPathNameW(string path, StringBuilder names, uint size);
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandleEx(SafeFileHandle handle, int kind, out AttributeTag info, uint size);
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetFileInformationByHandle(SafeFileHandle handle, int kind, ref int info, uint size);
    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetFileInformationByHandle(SafeFileHandle handle, int kind, ref BasicInfo info, uint size);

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
