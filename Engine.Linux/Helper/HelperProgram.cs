namespace KillerBench.Engine.Linux;

/// <summary>
/// The program that runs as root. The word it is started with is the permission that the person gave: "look" or "repair". A repair
/// is then handed to a job of the system, which starts this program again with the word "job".
/// </summary>
public static class HelperProgram
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    /// <summary>Returns 0 when it had a last word, and 1 when it can't say how something ended that had started. It never returns
    /// 126 or 127, which the password box uses for "canceled" and "not allowed".</summary>
    public static async Task<int> RunAsync(string[] args, ILinuxSystem system, Stream input, TextWriter output, string folder, Func<HelperRequest, IProgress<HelperReply>, Task<HelperReply?>> startJob)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(startJob);
        var said = new HelperOutput(output);
        HelperReply? last;
        try
        {
            if (args is not ["look" or "repair" or "job"]) throw new HelperRefusedException(Exact("KillerBench starts this program by itself. It can't be used by hand."));
            HelperPlace.Require(system);
            bool job = args[0] == "job";
            var request = HelperRequest.Read(job ? "repair" : args[0], await ReadAsync(input).ConfigureAwait(false));
            if (job && request.Task != HelperTask.Repair) throw new HelperRefusedException(Exact("Only a repair runs as a job."));
            last = request.Task == HelperTask.Repair && !job ? await startJob(request, said).ConfigureAwait(false)
                : await new HelperTasks(system, folder).RunAsync(request, said).ConfigureAwait(false);
        }
        catch (HelperRefusedException refused) { last = HelperReply.Refused(Phrase.From(refused.Message)); }
        // Once something had started, only its record knows how it ended.
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException) { last = said.Started ? null : HelperReply.Refused(Phrase.From(error.Message)); }
        if (last is null) return 1;
        said.Report(last);
        return 0;
    }

    private static async Task<byte[]> ReadAsync(Stream input)
    {
        byte[] text = new byte[HelperRequest.MostBytes + 1];
        using var limit = new CancellationTokenSource(Patience);
        try { return text[..await input.ReadAtLeastAsync(text, text.Length, throwOnEndOfStream: false, limit.Token).AsTask().WaitAsync(limit.Token).ConfigureAwait(false)]; }
        catch (OperationCanceledException) { throw new HelperRefusedException(Exact("No request came in.")); }
    }
}
