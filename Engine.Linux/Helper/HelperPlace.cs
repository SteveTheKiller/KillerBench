namespace KillerBench.Engine.Linux;

/// <summary>Where the helper has to lie. A program that a normal account could change, or a folder in which it could be swapped, must never run as root.</summary>
public static class HelperPlace
{
    public const string Program = "/usr/libexec/killerbench/killerbench-helper";
    /// <summary>The records, the journal and what a repair keeps. Only root can look inside.</summary>
    public const string Records = "/var/lib/killerbench";
    private const uint OthersMayWrite = 0b000_010_010;

    /// <summary>True when the package is installed and everything about it is as the package left it.</summary>
    public static bool IsInstalled(ILinuxSystem system) => Weakness(system) is null;

    /// <summary>For the helper itself: it runs as root, from its own place, and nobody else could have changed it.</summary>
    public static void Require(ILinuxSystem system)
    {
        ArgumentNullException.ThrowIfNull(system);
        if (!system.IsRoot) throw new HelperRefusedException(Exact("The helper needs root. KillerBench starts it by itself."));
        // The kernel names the real file here, whatever name it was started by.
        if (system.LinkTarget("/proc/self/exe") != Program) throw new HelperRefusedException(Exact("The helper works only from " + Program + ", where its package puts it."));
        if (Weakness(system) is { } weak) throw new HelperRefusedException($"The helper doesn't work, because others can change {Exact(weak)}. Install the package again.");
    }

    /// <summary>The one line that installs KillerBench's package, for a copy that came without one. It sets up the Killer Tools repo first where that isn't there yet,
    /// so the updates come with those of the system. Null on a system that comes as one image, and on one without a package manager that KillerBench knows.</summary>
    public static string? InstallCommand(ILinuxSystem system)
    {
        ArgumentNullException.ThrowIfNull(system);
        const string Repo = "https://packages.killertools.net/killertools";
        if (system.Exists("/run/ostree-booted")) return null;
        return PackageManager.Of(system) switch
        {
            // wget, because a fresh Ubuntu desktop has no curl.
            PackageKind.Apt => (system.Exists("/etc/apt/sources.list.d/killertools.sources") ? "" : $"sudo wget -nv -NP /usr/share/keyrings {Repo}.gpg && sudo wget -nv -NP /etc/apt/sources.list.d {Repo}.sources && ")
                + "sudo apt update && sudo apt install killerbench",
            PackageKind.Dnf => (system.Exists("/etc/yum.repos.d/killertools.repo") ? "" : $"sudo curl -fsSL -o /etc/yum.repos.d/killertools.repo {Repo}.repo && ") + "sudo dnf install killerbench",
            PackageKind.Zypper => (system.Exists("/etc/zypp/repos.d/killertools.repo") ? "" : $"sudo zypper addrepo -f {Repo}.repo && ") + "sudo zypper refresh && sudo zypper install killerbench",
            _ => null
        };
    }

    private static string? Weakness(ILinuxSystem system)
    {
        for (string path = Program; ; path = path[..Math.Max(1, path.LastIndexOf('/'))])
        {
            if (system.Facts(path) is not { Owner: 0 } about || (about.Mode & OthersMayWrite) != 0) return path;
            if (path == "/") return null;
        }
    }
}
