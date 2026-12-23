namespace KillerBench.Engine.Linux;

/// <summary>What the system runs on. WSL and containers borrow the kernel and the clock of another computer.</summary>
public enum HostKind { Computer, Container, Wsl }

/// <summary>The systems on which repairs were tried out. Mint counts as the Ubuntu it is made from.</summary>
[Flags]
public enum TestedSystems
{
    None = 0,
    Debian13 = 1,
    Ubuntu2604 = 2,
    Ubuntu2404 = 4,
    Fedora44 = 8,
    Leap16 = 16
}

/// <summary>Which system this is. Every repair is offered by this answer, in the window and again in the helper.</summary>
public static class LinuxHost
{
    public static HostKind Kind(ILinuxSystem system)
    {
        ArgumentNullException.ThrowIfNull(system);
        const string Kernel = "/proc/sys/kernel/osrelease";
        // Containers inside WSL have its kernel too, and nothing is repaired there either.
        if (system.Exists(Kernel) && system.ReadText(Kernel).Contains("microsoft", StringComparison.OrdinalIgnoreCase)) return HostKind.Wsl;
        return new[] { "/run/systemd/container", "/run/.containerenv", "/.dockerenv" }.Any(system.Exists) ? HostKind.Container : HostKind.Computer;
    }

    /// <summary>None for every system and every version that repairs weren't tried on, newer ones included.</summary>
    public static TestedSystems Tested(ILinuxSystem system)
    {
        ArgumentNullException.ThrowIfNull(system);
        // A system that comes as one image, such as Fedora Silverblue, has the same name as the one that was tested and works differently.
        if (Kind(system) == HostKind.Wsl || system.Exists("/run/ostree-booted")) return TestedSystems.None;
        var about = OsRelease.Read(system);
        string version = about.GetValueOrDefault("VERSION_ID", "");
        return about.GetValueOrDefault("ID", "") switch
        {
            "debian" when version == "13" => TestedSystems.Debian13,
            "ubuntu" when version == "26.04" => TestedSystems.Ubuntu2604,
            "ubuntu" when version == "24.04" => TestedSystems.Ubuntu2404,
            "linuxmint" when version == "22" || version.StartsWith("22.", StringComparison.Ordinal) => TestedSystems.Ubuntu2404,
            "fedora" when version == "44" => TestedSystems.Fedora44,
            "opensuse-leap" when version.StartsWith("16.", StringComparison.Ordinal) => TestedSystems.Leap16,
            _ => TestedSystems.None
        };
    }
}
