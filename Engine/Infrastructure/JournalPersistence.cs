namespace KillerBench.Engine.Infrastructure;

/// <summary>Holds a journal folder so it cannot be renamed or replaced with a redirection while a write runs.</summary>
public interface IJournalDirectoryGuard
{
    /// <summary>Returns the held folder, or null when the folder is outside the guarded anchor.
    /// Throws an IOException when the folder is redirected and a DirectoryNotFoundException when it is missing.</summary>
    IDisposable? Pin(string directory);
}

public static class JournalPersistence
{
    /// <summary>Pins the folder through the registered platform guard. Returns null when no guard applies.</summary>
    public static IDisposable? PinDirectory(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        return PlatformProviders.IsAvailable<IJournalDirectoryGuard>()
            ? PlatformProviders.Create<IJournalDirectoryGuard>().Pin(Path.GetFullPath(directory))
            : null;
    }

    public static async Task WriteAsync(string path, string contents, TimeSpan? timeout = null,
        Func<string, string, CancellationToken, Task>? writeTemporary = null,
        CancellationToken token = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(contents);
        TimeSpan limit = timeout ?? TimeSpan.FromSeconds(10);
        if (limit <= TimeSpan.Zero || limit > TimeSpan.FromSeconds(30))
            throw new ArgumentOutOfRangeException(nameof(timeout));
        token.ThrowIfCancellationRequested();
        string destination = Path.GetFullPath(path);
        string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(limit);
        using var pinned = PinDirectory(Path.GetDirectoryName(destination) ?? throw new IOException("The journal path has no folder."));
        try
        {
            var pending = (writeTemporary ?? File.WriteAllTextAsync)(temporary, contents, deadline.Token)
                ?? throw new InvalidOperationException("Journal storage returned no write task.");
            await pending.WaitAsync(deadline.Token).ConfigureAwait(false);
            deadline.Token.ThrowIfCancellationRequested();
            File.Move(temporary, destination, true);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested && deadline.IsCancellationRequested)
        {
            throw new TimeoutException("Journal save timed out. The previous journal is preserved; an incomplete temporary file may remain. No further repair should run.");
        }
    }
}
