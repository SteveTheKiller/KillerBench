namespace KillerBench.Engine.Workflows;

/// <summary>Says whether Windows has started again since a request whose end nobody saw. Part of such a request can go on in a Windows
/// service after its command is gone, so only a new start proves that nothing of it runs anymore.</summary>
public static class FreshStart
{
    /// <param name="noted">The start of Windows that was noted with the request, or null in a record from an older version.</param>
    /// <param name="now">The latest start that Windows has on record, or null when it can't be read. Nothing is released then.</param>
    public static bool Since(BootStamp? noted, DateTimeOffset requestedUtc, BootStamp? now, DateTimeOffset utcNow, TimeSpan uptime)
    {
        if (now is null) return false;
        // The time alone isn't enough, because a corrected clock can make the same start look newer. A shutdown with fast startup records no new one.
        if (noted is not null) return now.RecordId != noted.RecordId && now.StartedUtc > noted.StartedUtc;
        return requestedUtc < now.StartedUtc && requestedUtc < utcNow - uptime;
    }

    internal static async Task<bool> SinceAsync(BootStamp? noted, DateTimeOffset requestedUtc, Func<CancellationToken, Task<BootStamp?>> read, CancellationToken token) =>
        Since(noted, requestedUtc, await ReadAsync(read, token).ConfigureAwait(false), DateTimeOffset.UtcNow, TimeSpan.FromMilliseconds(Environment.TickCount64));

    /// <summary>The latest start of Windows, or null when it can't be read.</summary>
    internal static async Task<BootStamp?> ReadAsync(Func<CancellationToken, Task<BootStamp?>> read, CancellationToken token)
    {
        try { return await read(token).WaitAsync(TimeSpan.FromSeconds(15), token).ConfigureAwait(false); }
        catch (Exception error) when (!token.IsCancellationRequested && error is (IOException or UnauthorizedAccessException or InvalidOperationException or
            InvalidDataException or NotSupportedException or TimeoutException or System.ComponentModel.Win32Exception or OperationCanceledException)) { return null; }
    }
}
