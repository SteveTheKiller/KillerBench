using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace KillerBench.Engine.Linux;

/// <summary>The few answers that .NET doesn't give: who is running this, who owns a file, and how many file entries a disk has left.</summary>
[SupportedOSPlatform("linux")]
internal static partial class LinuxNative
{
    private const int CurrentFolder = -100, BasicFacts = 0x7ff, NotThere = 2, NotAFolder = 20, NotAllowed = 13, AskSize = 0x5413;

    [LibraryImport("libc", EntryPoint = "geteuid")]
    internal static partial uint UserId();

    [LibraryImport("libc", EntryPoint = "statvfs", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int ReadSpace(string path, out Space space);

    [LibraryImport("libc", EntryPoint = "statx", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int ReadFacts(int folder, string path, int flags, uint wanted, out Facts facts);

    [LibraryImport("libc", EntryPoint = "ioctl")]
    private static partial int ReadSize(int stream, nuint question, out TerminalSize size);

    [StructLayout(LayoutKind.Sequential)]
    private struct TerminalSize { public ushort Rows, Columns, Width, Height; }

    internal static int ColumnsOf(int stream) => ReadSize(stream, AskSize, out var size) == 0 ? size.Columns : 0;

    // struct statvfs of 64-bit Linux. The tail is reserved space, larger than any C library uses.
    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct Space
    {
        public ulong BlockSize, FragmentSize, Blocks, FreeBlocks, AvailableBlocks, Files, FreeFiles, AvailableFiles;
        public fixed ulong Rest[16];
    }

    // struct statx is the same on every processor.
    [StructLayout(LayoutKind.Explicit, Size = 256)]
    private struct Facts
    {
        [FieldOffset(20)] public uint Owner;
        [FieldOffset(28)] public ushort Mode;
        [FieldOffset(32)] public ulong Inode;
        [FieldOffset(40)] public ulong Size;
        [FieldOffset(112)] public long ModifiedSeconds;
        [FieldOffset(136)] public uint DeviceMajor;
        [FieldOffset(140)] public uint DeviceMinor;
    }

    internal static DiskSpace SpaceOf(string mountPoint)
    {
        if (ReadSpace(mountPoint, out var space) != 0) throw Failed(mountPoint);
        return new(space.Blocks * space.FragmentSize, space.AvailableBlocks * space.FragmentSize, space.Files, space.AvailableFiles) { Free = space.FreeBlocks * space.FragmentSize };
    }

    internal static FileFacts? FactsOf(string path)
    {
        if (ReadFacts(CurrentFolder, path, 0, BasicFacts, out var facts) == 0)
            return new((long)facts.Size, facts.Owner, DateTimeOffset.FromUnixTimeSeconds(facts.ModifiedSeconds)) { Mode = facts.Mode, Inode = facts.Inode, DeviceMajor = facts.DeviceMajor, DeviceMinor = facts.DeviceMinor };
        return Marshal.GetLastPInvokeError() is NotThere or NotAFolder ? null : throw Failed(path);
    }

    private static Exception Failed(string path)
    {
        int code = Marshal.GetLastPInvokeError();
        string text = path + ": " + new Win32Exception(code).Message;
        return code == NotAllowed ? new UnauthorizedAccessException(text) : new IOException(text);
    }
}
