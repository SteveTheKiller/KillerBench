using System.Globalization;

namespace KillerBench.Engine.Linux;

internal enum PackageKind { Apt, Dnf, Zypper }

/// <summary>The program that holds the package list, and for how long. For is null when it belongs to another container.</summary>
internal sealed record PackageWork(Phrase Program, int Process, TimeSpan? For);

/// <summary>What a package manager would do: the packages it would install as NAME=VERSION, and those it would remove.</summary>
internal sealed record PackagePlan(IReadOnlyList<ProbeChoice> Installs, IReadOnlyList<string> Removes, string Output)
{
    /// <summary>True when something that is already there only has to be set up. Only apt has that.</summary>
    public bool SetsUp { get; init; }
    /// <summary>Those among the installs that would become older, or come from another vendor or for another architecture. Only zypper says so.</summary>
    public IReadOnlyList<string> Switched { get; init; } = [];
    /// <summary>Why it would do nothing.</summary>
    public Phrase? Refusal { get; init; }
}

/// <summary>Which package manager this system has, and whether it is working right now.</summary>
internal static class PackageManager
{
    private static readonly string[] Locks =
    [
        "/var/lib/dpkg/lock-frontend", "/var/lib/dpkg/lock", "/var/lib/apt/lists/lock", "/var/cache/apt/archives/lock",
        // dnf takes its own lock before it downloads, and the one of rpm only when it installs.
        "/usr/lib/sysimage/libdnf5/system-repo.lock", "/usr/lib/sysimage/rpm/.rpm.lock", "/var/lib/rpm/.rpm.lock"
    ];
    private static readonly string[] Programs = ["apt", "aptitude", "aptd", "dpkg", "unattended-upgr", "synaptic", "packagekitd", "dnf", "rpm", "zypper", "y2", "mintupdate"];

    public static PrimitiveResult Unknown => Evidence.Absent($"KillerBench knows apt, dnf and zypper. This system has none of them.");

    /// <summary>By what is really there. A system can have a second package tool installed, so the one with a package list wins.</summary>
    public static PackageKind? Of(ILinuxSystem system) =>
        system.HasTool("apt-get") && system.HasTool("dpkg") && system.Exists("/var/lib/dpkg/status") ? PackageKind.Apt
        : system.HasTool("zypper") ? PackageKind.Zypper
        : system.HasTool("dnf") ? PackageKind.Dnf : null;

    /// <summary>In the middle of its work, a healthy package manager looks like a broken one.</summary>
    public static void RequireIdle(ILinuxSystem system)
    {
        if (AtWork(system) is { } work) throw new IncompleteException($"{work.Program} is working on packages right now. Check again when it is finished.");
    }

    public static PackageWork? AtWork(ILinuxSystem system)
    {
        // 1: POSIX  ADVISORY  WRITE 4711 08:30:27318 0 EOF. A second line with an arrow is a program that waits for the lock.
        string[][] held = [.. system.ReadText("/proc/locks").Split('\n').Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Where(words => words.Length >= 6 && words[1] != "->")];
        foreach (string path in Locks)
        {
            if (system.Facts(path) is not { } file) continue;
            foreach (string[] words in held)
            {
                if (words[5].Split(':') is not [var major, var minor, var inode] || ulong.Parse(inode, CultureInfo.InvariantCulture) != file.Inode) continue;
                int process = int.Parse(words[4], CultureInfo.InvariantCulture);
                bool sameDisk = Convert.ToUInt32(major, 16) == file.DeviceMajor && Convert.ToUInt32(minor, 16) == file.DeviceMinor;
                // On Btrfs the lock list has another disk number than the file. Then the program's name decides.
                if (sameDisk || Programs.Any(name => Name(system, process)?.StartsWith(name, StringComparison.Ordinal) == true)) return Work(system, process);
            }
        }
        // zypper writes its process number into a file, and can leave the file behind.
        if (system.Exists("/run/zypp.pid") && int.TryParse(system.ReadText("/run/zypp.pid").Trim(), CultureInfo.InvariantCulture, out int zypper) && Name(system, zypper) is not null) return Work(system, zypper);
        return null;
    }

    private static string? Name(ILinuxSystem system, int process)
    {
        string file = "/proc/" + process.ToString(CultureInfo.InvariantCulture) + "/comm";
        return system.Exists(file) ? system.ReadText(file).Trim() : null;
    }

    private static PackageWork Work(ILinuxSystem system, int process)
    {
        if (Name(system, process) is not { } name) return new($"Another program", process, null);
        // The name in this file can hold spaces and brackets, so counting starts behind the last bracket. The kernel counts in hundredths.
        string text = system.ReadText("/proc/" + process.ToString(CultureInfo.InvariantCulture) + "/stat");
        string[] words = text[(text.LastIndexOf(')') + 2)..].Split(' ');
        double started = double.Parse(words[19], CultureInfo.InvariantCulture) / 100, now = double.Parse(system.ReadText("/proc/uptime").Split(' ')[0], CultureInfo.InvariantCulture);
        return new(Exact(name), process, TimeSpan.FromSeconds(Math.Max(0, now - started)));
    }
}

/// <summary>The kernels that packages brought.</summary>
internal static class Kernels
{
    /// <summary>Oldest first. Empty where the kernel comes from outside, as in WSL and in containers.</summary>
    public static IReadOnlyList<string> Installed(ILinuxSystem system) =>
        [.. system.List("/lib/modules").Where(version => system.Exists("/boot/vmlinuz-" + version) || system.Exists("/lib/modules/" + version + "/vmlinuz")).Order(Comparer<string>.Create(Compare))];

    /// <summary>Where the startup file (initramfs) of a kernel can be: Debian and Ubuntu, Fedora, openSUSE.</summary>
    public static IReadOnlyList<string> StartupFiles(string version) => ["/boot/initrd.img-" + version, "/boot/initramfs-" + version + ".img", "/boot/initrd-" + version];

    public static string Running(ILinuxSystem system) => system.ReadText("/proc/sys/kernel/osrelease").Trim();

    /// <summary>The smallest startup file has a few megabytes. Less than this was cut off while it was written.</summary>
    private const long SmallestStartupFile = 100_000;

    /// <summary>The startup file of this kernel, and whether it can be complete. Null when there is none.</summary>
    public static (string Path, bool Whole)? StartupFile(ILinuxSystem system, string version)
    {
        foreach (string path in StartupFiles(version)) if (system.Facts(path) is { } file) return (path, file.Size >= SmallestStartupFile);
        return null;
    }

    /// <summary>Whether one more startup file fits where they are kept. It will be about as large as the largest one. True when there is none to compare with.</summary>
    public static bool HasRoomForStartupFile(ILinuxSystem system)
    {
        ulong largest = (ulong)Installed(system).SelectMany(StartupFiles).Max(file => system.Facts(file)?.Size ?? 0);
        return largest == 0 || system.Space(Mounts.Read(system).Any(mount => mount.Point == "/boot") ? "/boot" : "/").Available >= largest + largest / 10;
    }

    /// <summary>Compares the numbers in a version as numbers, so 7.0.0-9 comes before 7.0.0-56.</summary>
    public static int Compare(string left, string right)
    {
        int i = 0, j = 0;
        while (i < left.Length && j < right.Length)
        {
            if (char.IsAsciiDigit(left[i]) && char.IsAsciiDigit(right[j]))
            {
                string a = Number(left, ref i), b = Number(right, ref j);
                int order = a.Length != b.Length ? a.Length.CompareTo(b.Length) : string.CompareOrdinal(a, b);
                if (order != 0) return order;
            }
            else
            {
                if (left[i] != right[j]) return left[i].CompareTo(right[j]);
                i++;
                j++;
            }
        }
        return (left.Length - i).CompareTo(right.Length - j);
    }

    private static string Number(string text, ref int at)
    {
        int start = at;
        while (at < text.Length && char.IsAsciiDigit(text[at])) at++;
        return text[start..at].TrimStart('0');
    }
}
