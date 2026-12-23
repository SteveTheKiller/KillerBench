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
        if (!system.IsRoot) throw new HelperRefusedException("The helper needs root. KillerBench starts it by itself.");
        // The kernel names the real file here, whatever name it was started by.
        if (system.LinkTarget("/proc/self/exe") != Program) throw new HelperRefusedException("The helper works only from " + Program + ", where its package puts it.");
        if (Weakness(system) is { } weak) throw new HelperRefusedException("The helper doesn't work, because others can change " + weak + ". Install the package again.");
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
