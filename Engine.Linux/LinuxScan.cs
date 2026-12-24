using System.Diagnostics;

namespace KillerBench.Engine.Linux;

/// <summary>Runs checks and puts their results into the form that every window and report shows. Reading only.</summary>
public static class LinuxScan
{
    /// <summary>The checks mostly wait for other programs, so a few of them run side by side.</summary>
    private const int AtOnce = 6;

    public static async Task<ScanResult> RunAsync(IReadOnlyList<LinuxCheck> checks, ILinuxSystem system, IProgress<CheckResult>? progress = null, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(checks);
        ArgumentNullException.ThrowIfNull(system);
        var watch = Stopwatch.StartNew();
        var started = system.Now;
        var results = new CheckResult?[checks.Count];
        await Parallel.ForEachAsync(Enumerable.Range(0, checks.Count), new ParallelOptions { MaxDegreeOfParallelism = AtOnce, CancellationToken = token }, async (index, stop) =>
        {
            var result = await CheckAsync(checks[index], system, stop).ConfigureAwait(false);
            results[index] = result;
            progress?.Report(result);
        }).ConfigureAwait(false);
        return new(SystemName(system), started, watch.Elapsed, [.. results.OfType<CheckResult>()]);
    }

    public static async Task<CheckResult> CheckAsync(LinuxCheck check, ILinuxSystem system, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(check);
        ArgumentNullException.ThrowIfNull(system);
        var found = await new LinuxProbe(check, system).ObserveAsync(new Dictionary<string, string>(), Timeout.InfiniteTimeSpan, token).ConfigureAwait(false);
        return await ResultAsync(check, system, found, Expectation.Evaluate(LinuxCheck.Expect(), found), token).ConfigureAwait(false);
    }

    /// <summary>What a check found and how it was judged, in the form that every window and report shows.</summary>
    internal static async Task<CheckResult> ResultAsync(LinuxCheck check, ILinuxSystem system, PrimitiveResult found, Expectation.Evaluation evaluation, CancellationToken token)
    {
        var row = Row(check, found, evaluation);
        // What someone may have switched off on purpose is only noted, and can still be switched on again.
        return row.Status is CheckStatus.Problem or CheckStatus.Information ? row with { Repairs = await LinuxRepairs.FittingAsync(check.Id, system, token).ConfigureAwait(false) } : row;
    }

    /// <summary>The same without asking which repairs fit, for a look that was stopped.</summary>
    internal static CheckResult Row(LinuxCheck check, PrimitiveResult found, Expectation.Evaluation evaluation)
    {
        var status = StatusOf(found, evaluation);
        return new(check.Id, check.Area, check.Title, status, status == CheckStatus.Incomplete ? found.Error ?? evaluation.Detail : evaluation.Detail)
        {
            Items = found.Choices ?? [],
            Disks = found.Disks,
            Next = found.Next
        };
    }

    internal static CheckStatus StatusOf(PrimitiveResult found, Expectation.Evaluation evaluation) => evaluation.Verdict switch
    {
        ProbeVerdict.Clear => CheckStatus.Healthy,
        ProbeVerdict.Attention or ProbeVerdict.Repairable => CheckStatus.Problem,
        ProbeVerdict.Information => found.Value == Evidence.NotPresent ? CheckStatus.NotPresent : CheckStatus.Information,
        _ => CheckStatus.Incomplete
    };

    /// <summary>The name the system gives itself, such as "Debian GNU/Linux 13 (trixie)".</summary>
    public static string SystemName(ILinuxSystem system)
    {
        ArgumentNullException.ThrowIfNull(system);
        try { return OsRelease.Read(system).GetValueOrDefault("PRETTY_NAME", "Linux"); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return "Linux"; }
    }
}

/// <summary>/etc/os-release: the system's name, version and end date.</summary>
internal static class OsRelease
{
    public static IReadOnlyDictionary<string, string> Read(ILinuxSystem system)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string line in system.ReadText(system.Exists("/etc/os-release") ? "/etc/os-release" : "/usr/lib/os-release").Split('\n', StringSplitOptions.TrimEntries))
            if (line.Split('=', 2) is [{ Length: > 0 } name, var value] && name[0] != '#') values[name] = value.Trim('"', '\'');
        return values;
    }
}
