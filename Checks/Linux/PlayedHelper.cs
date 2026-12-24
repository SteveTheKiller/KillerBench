using System.IO;
using KillerBench.Engine.Linux;

/// <summary>Runs both stages of the real helper here, on the recorded computer as root sees it. Only the password box and the system's job are played.</summary>
internal sealed class PlayedHelper(RecordedLinux root, string folder) : IHelper
{
    /// <summary>Where the person's own records are, apart from those of root.</summary>
    public string Own => Path.Combine(folder, "own");
    /// <summary>The permission of every request, so each of these is one question for the password.</summary>
    public List<string> Asked { get; } = [];
    public HelperEnd End { get; set; } = HelperEnd.Answered;
    /// <summary>The words of pkexec, when there is no answer.</summary>
    public string? Said { get; init; }
    public CancellationTokenSource? Stop { get; init; }
    public bool StopAfterStart { get; init; }
    /// <summary>What keeps this system from asking for a password at all.</summary>
    public HelperEnd? Hindrance { get; init; }
    /// <summary>While this isn't done, the password box is open and nothing has started.</summary>
    public Task PasswordBox { get; set; } = Task.CompletedTask;
    /// <summary>Something that nobody expected.</summary>
    public Exception? Breaks { get; set; }

    public HelperAnswer? Missing() => Hindrance is { } why ? new(why) : null;

    public async Task<HelperAnswer> AskAsync(HelperRequest request, IProgress<HelperReply>? progress = null, CancellationToken token = default)
    {
        Asked.Add(HelperRequest.ModeOf(request.Task));
        await PasswordBox.WaitAsync(token);
        if (Breaks is not null) throw Breaks;
        if (StopAfterStart) progress?.Report(new(HelperReplyKind.Started));
        if (Stop is not null) { await Stop.CancelAsync(); if (StopAfterStart) return new(HelperEnd.GoesOn); token.ThrowIfCancellationRequested(); }
        if (End != HelperEnd.Answered) return new(End) { Said = Said };
        Placed(root);
        var (code, replies) = await StageAsync(HelperRequest.ModeOf(request.Task));
        return HelperClient.Understand(replies, code);

        async Task<(int, HelperReply[])> StageAsync(string word)
        {
            var output = new StringWriter();
            int code = await HelperProgram.RunAsync([word], root, new MemoryStream(request.Write()), output, folder, async (_, said) =>
            {
                var (_, job) = await StageAsync("job");
                foreach (var reply in job[..^1]) said.Report(reply);
                return job[^1];
            });
            return (code, [.. output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => HelperClient.Reply(line.TrimEnd('\r')) ?? throw new Exception("The window can't read this line: " + line))]);
        }
    }

    /// <summary>The computer has the helper where its package puts it, and nobody but root could have changed it.</summary>
    internal static RecordedLinux Placed(RecordedLinux computer)
    {
        foreach (string above in new[] { "/", "/usr", "/usr/libexec", "/usr/libexec/killerbench" }) computer.Fact(above, new(0, 0, default) { Mode = 0x41ED });
        return computer.Link("/proc/self/exe", HelperPlace.Program).Fact(HelperPlace.Program, new(1, 0, default) { Mode = 0x81ED });
    }
}
