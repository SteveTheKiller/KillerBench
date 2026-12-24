using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;

namespace KillerBench.Engine.Linux;

/// <summary>How asking the helper ended. After GoesOn and Lost, only the record tells what happened.</summary>
public enum HelperEnd { Answered, NotInstalled, NoPasswordBox, Dismissed, NotAllowed, GoesOn, Lost }

public sealed record HelperAnswer(HelperEnd Kind)
{
    public HelperReply? Reply { get; init; }
    /// <summary>What the system said when there is no reply.</summary>
    public string? Said { get; init; }
    /// <summary>The command that gets the part that is missing. Null when none is known for this system.</summary>
    public string? Install { get; init; }

    /// <summary>What a person reads when there is no reply.</summary>
    public Phrase Explain() => Kind switch
    {
        HelperEnd.NotInstalled => Sentences($"The part of KillerBench that works as root isn't installed. It comes with KillerBench's package.", Install is { } command ? (Phrase)$"To install it, run this in a terminal:\n{Exact(command)}" : null, SystemSaid),
        HelperEnd.NoPasswordBox => Sentences($"This system has no pkexec, which asks for the password. Run the command line with sudo instead.", SystemSaid),
        // A click on Cancel is no error, so the words of the system about it say nothing new.
        HelperEnd.Dismissed => $"No password was entered, so nothing was changed.",
        HelperEnd.NotAllowed => Sentences($"The system didn't give the permission, so nothing was changed.", SystemSaid),
        HelperEnd.GoesOn => Sentences($"KillerBench isn't waiting any longer. The repair goes on by itself, and its record tells how it ended.", SystemSaid),
        HelperEnd.Lost => Sentences($"The answer got lost, so it isn't known whether anything was changed. A repair that had started has a record.", SystemSaid),
        _ => Sentences(Exact(""), SystemSaid)
    };

    /// <summary>The same after a look. That changes nothing, so losing its answer leaves no question open.</summary>
    public Phrase ExplainLook() => Kind switch
    {
        HelperEnd.GoesOn => $"The look was stopped. It changes nothing.",
        HelperEnd.Lost => Sentences($"The answer got lost. A look changes nothing, so you can start it again.", SystemSaid),
        _ => Explain()
    };

    private Phrase? SystemSaid => Said is { } words ? (Phrase)$"The system said: {Exact(words)}" : null;
}

/// <summary>Whoever carries out what needs root.</summary>
public interface IHelper
{
    /// <summary>Why it can't be asked on this computer. Null when it can be. Nobody has to enter a password to find that out.</summary>
    HelperAnswer? Missing() => null;
    Task<HelperAnswer> AskAsync(HelperRequest request, IProgress<HelperReply>? progress = null, CancellationToken token = default);
}

/// <summary>Asks the installed helper, as the person who uses KillerBench. The password box belongs to the system, and KillerBench never sees what is typed there.</summary>
public sealed class HelperClient(ILinuxSystem system) : IHelper
{
    private const string PasswordProgram = "/usr/bin/pkexec";
    private const int Dismissed = 126, NotAllowed = 127;

    public HelperAnswer? Missing() => !HelperPlace.IsInstalled(system) ? new(HelperEnd.NotInstalled)
        : !system.IsRoot && !system.Exists(PasswordProgram) ? new(HelperEnd.NoPasswordBox) : null;

    public async Task<HelperAnswer> AskAsync(HelperRequest request, IProgress<HelperReply>? progress = null, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        token.ThrowIfCancellationRequested();
        if (Missing() is { } missing) return missing;
        string mode = HelperRequest.ModeOf(request.Task);
        // pkexec finds the desktop's password box through the session, or asks in the terminal, so it keeps this program's environment.
        var start = system.IsRoot ? new ProcessStartInfo(HelperPlace.Program, [mode]) : new ProcessStartInfo(PasswordProgram, [HelperPlace.Program, mode]);
        try
        {
            var talk = await HelperTalk.RunAsync(start, request, progress, passwordBox: !system.IsRoot, token).ConfigureAwait(false);
            return (talk.GoesOn ? new(HelperEnd.GoesOn) : Understand(talk.Replies, talk.ExitCode)) with { Said = talk.Said.Length == 0 ? null : talk.Said };
        }
        catch (Win32Exception error) { return new(HelperEnd.NoPasswordBox) { Said = error.Message }; }
    }

    /// <summary>"Nothing was changed" is said only when the helper never said that it started.</summary>
    public static HelperAnswer Understand(IReadOnlyList<HelperReply> replies, int exitCode)
    {
        ArgumentNullException.ThrowIfNull(replies);
        if (new HelperTalk(replies, exitCode, "").Last is { } last) return new(HelperEnd.Answered) { Reply = last };
        return new(replies.Count > 0 ? HelperEnd.Lost : exitCode switch { Dismissed => HelperEnd.Dismissed, NotAllowed => HelperEnd.NotAllowed, _ => HelperEnd.Lost });
    }

    /// <summary>Reads one line. Null for everything that isn't a reply. From here on its sentences can be said in every language. One that can't be read only stays English.</summary>
    public static HelperReply? Reply(string line)
    {
        HelperReply? reply;
        try { reply = JsonSerializer.Deserialize(line, HelperJson.Default.HelperReply); }
        catch (JsonException) { return null; }
        foreach (string phrase in reply?.Phrases ?? []) PhraseJson.Read(phrase)?.Remember();
        return reply;
    }
}
