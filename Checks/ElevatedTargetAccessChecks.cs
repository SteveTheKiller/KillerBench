using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using KillerBench.Engine.Scheduling;

/// <summary>A Local System task must not point at a program a non-administrator can change or plant DLLs beside.</summary>
internal static class ElevatedTargetAccessChecks
{
    internal static void Run(string scratch)
    {
        var admins = new SecurityIdentifier("S-1-5-32-544");
        var users = new SecurityIdentifier("S-1-5-32-545");
        FileSecurity Acl(FileSystemRights rights, PropagationFlags propagation = PropagationFlags.None, SecurityIdentifier? owner = null)
        {
            var security = new FileSecurity();
            security.SetOwner(owner ?? admins);
            security.SetAccessRuleProtection(true, false);
            security.AddAccessRule(new FileSystemAccessRule(admins, FileSystemRights.FullControl, AccessControlType.Allow));
            security.AddAccessRule(new FileSystemAccessRule(users, rights, AccessControlType.Allow));
            return security;
        }
        DirectorySecurity Folder(FileSystemRights rights, PropagationFlags propagation)
        {
            var security = new DirectorySecurity();
            security.SetOwner(admins);
            security.SetAccessRuleProtection(true, false);
            security.AddAccessRule(new FileSystemAccessRule(admins, FileSystemRights.FullControl, AccessControlType.Allow));
            security.AddAccessRule(new FileSystemAccessRule(users, rights, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, propagation, AccessControlType.Allow));
            return security;
        }

        if (ElevatedTargetAccess.Describe(Acl(FileSystemRights.ReadAndExecute), true, "Fixture") is not null)
            throw new Exception("A read-only non-admin entry was treated as writable.");
        foreach (var right in new[] { FileSystemRights.WriteData, FileSystemRights.AppendData, FileSystemRights.Delete, FileSystemRights.ChangePermissions,
            FileSystemRights.TakeOwnership, FileSystemRights.WriteAttributes, FileSystemRights.Modify, FileSystemRights.FullControl })
            if (ElevatedTargetAccess.Describe(Acl(right), true, "Fixture") is null)
                throw new Exception("A non-admin " + right + " grant on a Local System task program was accepted.");
        if (ElevatedTargetAccess.Describe(Acl(FileSystemRights.ReadAndExecute, owner: users), true, "Fixture") is null)
            throw new Exception("A program owned by a non-administrator was accepted.");
        if (ElevatedTargetAccess.Describe(Folder(FileSystemRights.CreateDirectories, PropagationFlags.None), false, "Fixture") is not null)
            throw new Exception("An ancestor that only lets users add folders was refused.");
        if (ElevatedTargetAccess.Describe(Folder(FileSystemRights.Modify, PropagationFlags.InheritOnly), false, "Fixture") is not null)
            throw new Exception("An inherit-only grant on an ancestor was treated as applying to the ancestor itself.");
        if (ElevatedTargetAccess.Describe(Folder(FileSystemRights.WriteData, PropagationFlags.None), true, "Fixture") is null)
            throw new Exception("A program folder that lets users add files (DLL planting) was accepted.");

        string system = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe");
        string? systemReason = ElevatedTargetAccess.FindNonAdminWriter(system);
        if (systemReason is not null) throw new Exception("System32 cmd.exe was refused: " + systemReason);

        string writable = Path.Combine(scratch, "task-target-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(writable);
        string planted = Path.Combine(writable, "tool.exe");
        File.Copy(system, planted);
        if (ElevatedTargetAccess.FindNonAdminWriter(planted) is null)
            throw new Exception("A program in a user-writable scratch folder was accepted for a Local System task.");
        if (ElevatedTargetAccess.FindNonAdminWriter(Path.Combine(writable, "missing.exe")) is null)
            throw new Exception("A missing program was accepted.");
        if (ElevatedTargetAccess.Describe(Folder(FileSystemRights.Modify, PropagationFlags.InheritOnly), true, "Fixture") is null)
            throw new Exception("A program folder whose inherited grants let users change the files beside the program was accepted.");

        string script = Path.Combine(writable, "run.bat");
        File.WriteAllText(script, "@echo off");
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if (ElevatedTargetAccess.FindNonAdminWriter(new ScheduledTaskAction(system, "/c \"" + script + "\"")) is null)
            throw new Exception("A signed interpreter running a user-writable script was accepted for a Local System task.");
        if (ElevatedTargetAccess.FindNonAdminWriter(new ScheduledTaskAction(system, "-File=" + script)) is null)
            throw new Exception("A user-writable script passed as name=value was accepted.");
        foreach (string quoted in new[] { "/c \"" + script + " /quiet\"", "-Command \"& " + script + "\"", "-Command \"& '" + script + "' -Force\"" })
            if (ElevatedTargetAccess.FindNonAdminWriter(new ScheduledTaskAction(system, quoted)) is null)
                throw new Exception("A user-writable script with more text in the same quotes was accepted: " + quoted);
        foreach (string ordinary in new[] { "/c dir /S /B", "/c start https://killerbench.net/help", "/log:C:\\KillerBench-absent\\run.log", "\"/c echo C:\\KillerBench absent folder\\a.txt done\"" })
            if (ElevatedTargetAccess.FindNonAdminWriter(new ScheduledTaskAction(system, ordinary)) is { } wrong)
                throw new Exception("Ordinary task arguments were refused: " + ordinary + " " + wrong);
        if (ElevatedTargetAccess.FindNonAdminWriter(new ScheduledTaskAction(system, "/c echo ready", writable)) is null)
            throw new Exception("A user-writable working directory was accepted for a Local System task.");
        string? clean = ElevatedTargetAccess.FindNonAdminWriter(new ScheduledTaskAction(system, "/c dir \"" + windows + "\"", windows));
        if (clean is not null) throw new Exception("An admin-only program, argument and working directory were refused: " + clean);
        Console.WriteLine("PASS: Local System task programs must be admin-only, including their folder and ancestors.");
    }
}
