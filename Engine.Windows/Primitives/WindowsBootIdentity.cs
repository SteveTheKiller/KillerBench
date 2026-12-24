using System.Runtime.InteropServices;

namespace KillerBench.Engine.Windows.Primitives;

/// <summary>Names this boot independently of wall-clock corrections: the boot entry, a slash and the number of the boot.
/// The entry alone, which is all a record up to 1.2.1 has, is the same after every restart.</summary>
public static class WindowsBootIdentity
{
    // KUSER_SHARED_DATA.BootId: the loader counts it up at every boot. Windows maps this page, read-only, at the same address in every process.
    // The copy in the registry isn't used, because it is one behind for a while after a start.
    private const nint BootNumber = 0x7FFE0000 + 0x2C4;

    public static string? Read()
    {
        if (!OperatingSystem.IsWindows()) return null;
        try
        {
            int status = NtQuerySystemInformation(90, out var info, Marshal.SizeOf<BootEnvironment>(), out int returned);
            uint boot = (uint)Marshal.ReadInt32(BootNumber);
            return status == 0 && returned >= 16 && info.Identifier != Guid.Empty && boot != 0
                ? info.Identifier.ToString("D") + "/" + boot.ToString(System.Globalization.CultureInfo.InvariantCulture) : null;
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        { return null; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BootEnvironment
    {
        public Guid Identifier;
        public int FirmwareType;
        public ulong BootFlags;
    }

    [DllImport("ntdll.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int NtQuerySystemInformation(int informationClass, out BootEnvironment information, int length, out int returnedLength);
}
