using System.ComponentModel;
using System.Diagnostics;

namespace KillerBench.Engine.Linux;

/// <summary>One conversation with the helper: the request goes in, and its replies come out line by line.</summary>
public sealed record HelperTalk(IReadOnlyList<HelperReply> Replies, int ExitCode, string Said)
{
    private static readonly TimeSpan Moment = TimeSpan.FromSeconds(5);

    /// <summary>True when nobody waited for the end, although it had started or could still start.</summary>
    public bool GoesOn { get; init; }
    /// <summary>The last word. Null when the helper ended without one.</summary>
    public HelperReply? Last => Replies.LastOrDefault() is { Kind: not (HelperReplyKind.Started or HelperReplyKind.Progress) } last ? last : null;

    /// <summary>Canceling is reported as such only when it is certain that nothing had started. Otherwise it just ends the waiting.</summary>
    /// <param name="passwordBox">The program asks for a password first. Until it has one, it can be ended.</param>
    public static async Task<HelperTalk> RunAsync(ProcessStartInfo start, HelperRequest request, IProgress<HelperReply>? progress, bool passwordBox, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(request);
        start.RedirectStandardInput = start.RedirectStandardOutput = start.RedirectStandardError = true;
        var over = new TaskCompletionSource();
        var process = await StartAsync(start, over.Task).ConfigureAwait(false);
        try
        {
            await process.StandardInput.BaseStream.WriteAsync(request.Write(), CancellationToken.None).ConfigureAwait(false);
            process.StandardInput.Close();
        }
        // It ended before it read anything. Its exit code says why.
        catch (IOException) { }
        var error = process.StandardError.ReadToEndAsync(CancellationToken.None);
        var replies = new List<HelperReply>();
        // Reading goes on when the waiting stops, so the helper never writes to a pipe that nobody holds.
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var end = ReadAsync();
        try { await end.WaitAsync(token).ConfigureAwait(false); }
        catch (OperationCanceledException)
        {
            if (!started.Task.IsCompleted)
            {
                // Once the password was right, the program belongs to root and can't be ended from here.
                bool ended = passwordBox && Ended(process);
                await Task.WhenAny(started.Task, end, Task.Delay(Moment, CancellationToken.None)).ConfigureAwait(false);
                if (!started.Task.IsCompleted)
                {
                    // Closing a record is done without saying that it starts, and its answer can be here already.
                    lock (replies) if (new HelperTalk(replies, 0, "").Last is not null) return new([.. replies], 0, "");
                    if (ended || end.IsCompleted) throw;
                }
            }
            lock (replies) return new([.. replies], 0, "") { GoesOn = true };
        }
        var (code, said) = await end.ConfigureAwait(false);
        return new(replies, code, said);

        async Task<(int, string)> ReadAsync()
        {
            using (process)
            try
            {
                while (await process.StandardOutput.ReadLineAsync(CancellationToken.None).ConfigureAwait(false) is { } line)
                {
                    if (HelperClient.Reply(line) is not { } reply) continue;
                    lock (replies) replies.Add(reply);
                    if (reply.Kind == HelperReplyKind.Started) started.TrySetResult();
                    if (reply.Kind is HelperReplyKind.Started or HelperReplyKind.Progress) progress?.Report(reply);
                }
                await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
                return (process.ExitCode, (await error.ConfigureAwait(false)).Trim());
            }
            finally { over.SetResult(); }
        }
    }

    /// <summary>pkexec ends when the thread that started it does, and an idle thread of the pool ends after 20 seconds, with the password box still open. So it gets a thread of its own that stays until the talk is over.</summary>
    private static Task<Process> StartAsync(ProcessStartInfo start, Task over)
    {
        var begun = new TaskCompletionSource<Process>(TaskCreationOptions.RunContinuationsAsynchronously);
        new Thread(() =>
        {
            try { begun.SetResult(Process.Start(start) ?? throw new Win32Exception()); }
            catch (Exception error) { begun.SetException(error); return; }
            over.Wait();
        }) { IsBackground = true, Name = "Helper" }.Start();
        return begun.Task;
    }

    private static bool Ended(Process process)
    {
        try { process.Kill(); return true; }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException) { return false; }
    }
}
