using System.Text;

namespace KillerBench.Engine.Linux;

/// <summary>One mounted file system. Options are what was asked for. DiskOptions are what the file system does now.</summary>
internal sealed record Mount(string Point, string Type, string Source, IReadOnlyList<string> Options, IReadOnlyList<string> DiskOptions)
{
    public bool Has(string option) => Options.Contains(option, StringComparer.Ordinal) || DiskOptions.Contains(option, StringComparer.Ordinal);
}

/// <summary>What is mounted, straight from the kernel.</summary>
internal static class Mounts
{
    // Packed programs and discs are full by design.
    private static readonly string[] Images = ["squashfs", "erofs", "iso9660", "udf", "cramfs"];

    public static IReadOnlyList<Mount> Read(ILinuxSystem system)
    {
        var mounts = new List<Mount>();
        foreach (string line in system.ReadText("/proc/self/mountinfo").Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            // 80 65 8:48 / /home rw,relatime shared:3 - ext4 /dev/sdd rw,errors=remount-ro. The part before the dash has no fixed length.
            if (line.Split(" - ", 2) is not [var left, var right] || left.Split(' ') is not [_, _, _, _, var point, var options, ..] || right.Split(' ') is not [var type, var source, ..])
                throw new FormatException("the list of mounts.");
            mounts.Add(new(Unescape(point), type, Unescape(source), options.Split(','), right.Split(' ') is [_, _, var own, ..] ? own.Split(',') : []));
        }
        return mounts;
    }

    /// <summary>The disks of this computer, each one once. No network shares, no packed programs and nothing that only lives in memory.</summary>
    public static IReadOnlyList<Mount> Disks(ILinuxSystem system) =>
        [.. Read(system).Where(mount => (mount.Source.StartsWith("/dev/", StringComparison.Ordinal) && !mount.Type.StartsWith("fuse", StringComparison.Ordinal) || mount.Type == "zfs") && !Images.Contains(mount.Type, StringComparer.Ordinal))
            .GroupBy(mount => mount.Type == "zfs" ? mount.Source.Split('/')[0] : mount.Source, StringComparer.Ordinal).Select(same => same.OrderByDescending(mount => mount.Point == "/").First())];

    /// <summary>The kernel and the mount list write a space as \040.</summary>
    public static string Unescape(string text)
    {
        if (!text.Contains('\\')) return text;
        var result = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '\\' && i + 3 < text.Length && text.AsSpan(i + 1, 3).IndexOfAnyExceptInRange('0', '7') < 0)
            {
                result.Append((char)Convert.ToInt32(text.Substring(i + 1, 3), 8));
                i += 3;
            }
            else result.Append(text[i]);
        }
        return result.ToString();
    }
}
