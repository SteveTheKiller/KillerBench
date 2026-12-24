using System.ComponentModel;
using System.Diagnostics;

namespace KillerBench.Engine.Linux;

/// <summary>
/// Runs a repair as a job of the system. Closing the window, the terminal or the session ends this program and everything it
/// started, but never the job. Its fixed name also lets only one repair run at a time.
/// </summary>
public static class HelperJob
{
    private const string Starter = "/usr/bin/systemd-run", Name = "killerbench-repair";

    /// <summary>Null means that the repair had started and its last word is missing.</summary>
    public static async Task<HelperReply?> RunAsync(HelperRequest request, IProgress<HelperReply> progress)
    {
        ArgumentNullException.ThrowIfNull(request);
        // The helper waits for its tools. If it dies itself, they are left alone and not ended with it.
        var start = new ProcessStartInfo(Starter, ["--quiet", "--wait", "--pipe", "--collect", "--unit=" + Name, "--description=KillerBench repair", "--property=KillMode=process", "--", HelperPlace.Program, "job"]) { WorkingDirectory = "/" };
        HelperTalk talk;
        try { talk = await HelperTalk.RunAsync(start, request, progress, passwordBox: false, CancellationToken.None).ConfigureAwait(false); }
        catch (Win32Exception) { return Refusal("This system has no systemd-run."); }
        return talk.Last ?? (talk.Replies.Count > 0 ? null : Refusal(talk.Said));
    }

    /// <summary>What a person is told when the system started nothing.</summary>
    public static HelperReply Refusal(string said)
    {
        ArgumentNullException.ThrowIfNull(said);
        return HelperReply.Refused(said.Contains("already loaded", StringComparison.Ordinal) || said.Contains("already exists", StringComparison.Ordinal) ? Busy
            : Sentences($"The system didn't start the repair, so nothing was changed.", said.Length == 0 ? null : (Phrase)$"It said: {Exact(said)}"));
    }

    internal static Phrase Busy => $"Another repair is running. Wait until it is finished.";
}
