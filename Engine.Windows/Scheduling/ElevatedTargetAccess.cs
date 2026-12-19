using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;

namespace KillerBench.Engine.Scheduling;

/// <summary>
/// Decides whether a file that will run with elevated or Local System rights can be changed by a
/// non-administrator. A writable file, a writable parent (where DLLs load from), a writable or
/// replaceable ancestor, an untrusted owner or a redirected path component all count as writable.
/// </summary>
[SupportedOSPlatform("windows")]
public static class ElevatedTargetAccess
{
    // GENERIC_ALL, GENERIC_WRITE, DELETE, WRITE_DAC, WRITE_OWNER, FILE_DELETE_CHILD, FILE_WRITE_ATTRIBUTES, FILE_WRITE_EA.
    private const uint Replacement = 0x10000000u | 0x40000000u | 0x00010000u | 0x00040000u | 0x00080000u | 0x40u | 0x100u | 0x10u;
    // FILE_WRITE_DATA / FILE_ADD_FILE and FILE_APPEND_DATA / FILE_ADD_SUBDIRECTORY.
    private const uint Content = 0x2u | 0x4u;

    /// <summary>
    /// Checks the program, the working directory and every existing absolute path in the arguments, so a signed
    /// interpreter such as cmd.exe or powershell.exe cannot run a script a non-administrator can change.
    /// </summary>
    public static string? FindNonAdminWriter(ScheduledTaskAction action)
    {
        ArgumentNullException.ThrowIfNull(action);
        string? reason = FindNonAdminWriter(action.Executable);
        if (reason is not null) return reason;
        if (action.WorkingDirectory is not null)
        {
            reason = FindNonAdminFolderWriter(action.WorkingDirectory, "The working directory");
            if (reason is not null) return reason;
        }
        foreach (string candidate in ArgumentPaths(action.Arguments ?? ""))
        {
            reason = File.Exists(candidate) ? FindNonAdminWriter(candidate)
                : Directory.Exists(candidate) ? FindNonAdminFolderWriter(candidate, "A folder named in the arguments") : null;
            if (reason is not null) return "An argument path is unsafe. " + reason;
        }
        return null;
    }

    /// <summary>
    /// Absolute drive paths in a command line, taken from whole tokens, from name=value or name:value tokens, and
    /// from inside a quoted command such as "run.bat /quiet". A quoted path can hold spaces, so the longest reading
    /// that exists is the path; one that does not exist at any length is returned whole and refuses nothing.
    /// </summary>
    internal static IEnumerable<string> ArgumentPaths(string arguments)
    {
        foreach (string token in Tokens(arguments))
            for (int start = 0; start + 2 < token.Length; start++)
                if (char.IsAsciiLetter(token[start]) && token[start + 1] == ':' && token[start + 2] == '\\' &&
                    (start == 0 || EndsPath(token[start - 1]) || token[start - 1] is '=' or ':' or '('))
                    yield return LongestExisting(token[start..]);
    }

    private static string LongestExisting(string text)
    {
        string whole = Trimmed(text);
        if (Path.Exists(whole)) return whole;
        for (int end = text.Length - 1; end > 2; end--)
            if (EndsPath(text[end]) && Trimmed(text[..end]) is { Length: > 3 } shorter && Path.Exists(shorter)) return shorter;
        return whole;
    }

    private static string Trimmed(string text) => text.TrimEnd('\'', '"', ';', ',', ')', ' ', '\t');

    private static bool EndsPath(char c) => char.IsWhiteSpace(c) || c is '\'' or '"' or ';' or ',' or '&' or '|' or '<' or '>' or ')';

    private static IEnumerable<string> Tokens(string arguments)
    {
        var current = new System.Text.StringBuilder();
        bool quoted = false;
        foreach (char c in arguments)
        {
            if (c == '"') { quoted = !quoted; continue; }
            if (char.IsWhiteSpace(c) && !quoted)
            {
                if (current.Length > 0) { yield return current.ToString(); current.Clear(); }
                continue;
            }
            current.Append(c);
        }
        if (current.Length > 0) yield return current.ToString();
    }

    private static string? FindNonAdminFolderWriter(string folderPath, string subject)
    {
        try
        {
            var folder = new DirectoryInfo(Path.GetFullPath(folderPath));
            if (!folder.Exists) return subject + " does not exist.";
            if (folder.Parent is not null && (folder.Attributes & FileAttributes.ReparsePoint) != 0) return subject + " is redirected.";
            string? reason = Describe(folder.GetAccessControl(), true, subject);
            return reason ?? Ancestors(folder.Parent);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or SystemException)
        { return subject + "'s access permissions could not be read: " + error.Message; }
    }

    private static string? Ancestors(DirectoryInfo? start)
    {
        for (var folder = start; folder is not null; folder = folder.Parent)
        {
            if (folder.Parent is not null && (folder.Attributes & FileAttributes.ReparsePoint) != 0)
                return "A folder on the path is redirected.";
            string? reason = Describe(folder.GetAccessControl(), false, "A parent folder");
            if (reason is not null) return reason;
        }
        return null;
    }

    /// <summary>Returns null when only SYSTEM, Administrators or TrustedInstaller can change the file, its folder or its ancestors; otherwise a reason.</summary>
    public static string? FindNonAdminWriter(string executable)
    {
        string path;
        try { path = Path.GetFullPath(executable); }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException)
        { return "The executable path is not a usable full path."; }
        try
        {
            var file = new FileInfo(path);
            if (!file.Exists) return "The executable does not exist.";
            if ((file.Attributes & FileAttributes.ReparsePoint) != 0) return "The executable is a redirected path.";
            string? reason = Describe(file.GetAccessControl(), true, "The executable");
            if (reason is not null) return reason;
            return FindNonAdminFolderWriter(file.DirectoryName ?? throw new IOException("The executable has no folder."), "The executable's folder");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or SystemException)
        { return "The executable's access permissions could not be read: " + error.Message; }
    }

    /// <summary>Returns null when the descriptor grants no change rights to a non-administrator. <paramref name="protectContent"/> also refuses adding or writing data.</summary>
    public static string? Describe(FileSystemSecurity security, bool protectContent, string subject)
    {
        ArgumentNullException.ThrowIfNull(security);
        var descriptor = new RawSecurityDescriptor(security.GetSecurityDescriptorBinaryForm(), 0);
        if (descriptor.Owner is null || !Trusted(descriptor.Owner.Value)) return subject + " is owned by a non-administrator.";
        if (descriptor.DiscretionaryAcl is null) return subject + " has no access list, so anyone can change it.";
        foreach (GenericAce ace in descriptor.DiscretionaryAcl)
            if (ace is not CommonAce common || common.IsCallback) return subject + " has an access entry KillerBench cannot evaluate.";
        uint mutation = Replacement | (protectContent ? Content : 0u);
        foreach (FileSystemAccessRule rule in security.GetAccessRules(true, true, typeof(SecurityIdentifier)))
        {
            if (rule.AccessControlType != AccessControlType.Allow) continue;
            // On an ancestor, inherit-only entries do not apply to the ancestor itself. On the program's own folder
            // they reach the files beside the program, so they count; CREATOR OWNER only reaches files its creator owns.
            bool inheritOnly = (rule.PropagationFlags & PropagationFlags.InheritOnly) != 0;
            if (inheritOnly && !protectContent) continue;
            string sid = rule.IdentityReference.Value;
            if (Trusted(sid) || inheritOnly && sid == "S-1-3-0") continue;
            if ((unchecked((uint)rule.FileSystemRights) & mutation) != 0)
                return subject + " can be changed by " + rule.IdentityReference.Value + ".";
        }
        return null;
    }

    private static bool Trusted(string sid) => sid is "S-1-5-18" or "S-1-5-32-544" or
        "S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464";
}
