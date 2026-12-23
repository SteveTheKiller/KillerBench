namespace KillerBench.Engine.Linux;

/// <summary>dnf and zypper for the repairs: started so that they never wait for an answer that nobody can give, and with what they say when they stopped before a change.</summary>
internal static class Rpm
{
    // dnf looks at the whole plan, downloads everything and checks it before it starts rpm.
    private static readonly string[] Stops =
    [
        "Cache-only enabled but no cache", "Failed to download ", "Failed to resolve the transaction", "Failed to obtain ", "Rpm transaction check failed", "Signature verification failed", "is configured to be read-only"
    ];
    // Its own numbers: an error before it touched a package, no root, no source, another program has the lock, no such package.
    private static readonly int[] StoppedBefore = [4, 5, 6, 7, 104];

    public static ToolCall Dnf(params string[] arguments) =>
        new("dnf", arguments) { Untouched = answer => Stops.Any(sign => answer.Error.Contains(sign, StringComparison.Ordinal)) };

    /// <summary>It ends with 102 or 103 when everything worked and something should be started again.</summary>
    public static ToolCall Zypper(params string[] arguments) =>
        new("zypper", ["--non-interactive", .. arguments]) { Works = [0, 102, 103], Untouched = answer => StoppedBefore.Contains(answer.ExitCode) };
}
