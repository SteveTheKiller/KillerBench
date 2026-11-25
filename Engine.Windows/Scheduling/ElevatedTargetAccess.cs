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
            bool parent = true;
            for (var folder = file.Directory; folder is not null; folder = folder.Parent)
            {
                if (folder.Parent is not null && (folder.Attributes & FileAttributes.ReparsePoint) != 0)
                    return "A folder on the executable path is redirected.";
                reason = Describe(folder.GetAccessControl(), parent, parent ? "The executable's folder" : "A parent folder of the executable");
                if (reason is not null) return reason;
                parent = false;
            }
            return null;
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
            // Inherit-only entries do not apply to this object itself.
            if ((rule.PropagationFlags & PropagationFlags.InheritOnly) != 0) continue;
            if (Trusted(rule.IdentityReference.Value)) continue;
            if ((unchecked((uint)rule.FileSystemRights) & mutation) != 0)
                return subject + " can be changed by " + rule.IdentityReference.Value + ".";
        }
        return null;
    }

    private static bool Trusted(string sid) => sid is "S-1-5-18" or "S-1-5-32-544" or
        "S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464";
}
