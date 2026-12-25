using System.Text.Json;

namespace KillerBench.Engine.Linux;

/// <summary>Everything a check can ask the computer. Only a repair's tool, which says so, changes anything. Whatever couldn't be answered is an exception, so a check can't mistake it for a healthy answer.</summary>
public interface ILinuxSystem
{
    bool IsRoot { get; }
    uint UserId { get; }
    string Home { get; }
    DateTimeOffset Now { get; }

    bool HasTool(string name);
    /// <summary>Runs a tool to its end. Throws when it is missing, too slow, too talkative or ends with an exit code the call doesn't expect.</summary>
    Task<ToolText> RunAsync(ToolCall call, CancellationToken token);
    /// <summary>Waits between two looks at something that takes a while.</summary>
    Task WaitAsync(TimeSpan time, CancellationToken token);

    /// <summary>Throws when the file is missing or this account may not read it.</summary>
    string ReadText(string path);
    /// <summary>True only when this account can really open the file.</summary>
    bool CanRead(string path);
    /// <summary>Follows links, so a link to nothing doesn't exist.</summary>
    bool Exists(string path);
    /// <summary>The names in a folder, sorted. Empty when the folder doesn't exist.</summary>
    IReadOnlyList<string> List(string folder);
    /// <summary>Follows links. Null when nothing is there.</summary>
    FileFacts? Facts(string path);
    /// <summary>Where a link points, as it is written. Null when it isn't a link.</summary>
    string? LinkTarget(string path);
    DiskSpace Space(string mountPoint);
}

/// <summary>One question to a tool, by its bare name. The tool runs in English, without a terminal and without a shell.</summary>
public sealed record ToolCall(string Tool, params string[] Arguments)
{
    private static readonly string[] Reasons = ["E: ", "dpkg: error", "Failed to ", "Transaction failed", "Cache-only enabled", "Problem"];

    public TimeSpan Limit { get; init; } = TimeSpan.FromSeconds(30);
    /// <summary>The exit codes that come with a usable answer. Empty for a tool that counts what it found, so the check has to look at the answer.</summary>
    public IReadOnlyList<int> Expected { get; init; } = [0];
    /// <summary>For a tool that writes a log or a cache even when it only reads. It gets a folder of its own, which is deleted afterwards.</summary>
    public bool LeavesNothing { get; init; }
    /// <summary>True for a tool that changes something. Once it runs, it is waited for to its end, because half a change is worse
    /// than a slow one. Neither the limit nor canceling stops it.</summary>
    public bool Changes { get; init; }
    /// <summary>Called once when a tool that changes something is still working after its limit.</summary>
    public Action? TakesLong { get; init; }

    /// <summary>Goes into the tool's environment. Only fixed words of KillerBench belong here, never anything that a request brought.</summary>
    public IReadOnlyDictionary<string, string>? Settings { get; init; }
    /// <summary>The exit codes with which a tool that changes something says that it did its work.</summary>
    public IReadOnlyList<int> Works { get; init; } = [0];
    /// <summary>True for an answer which says that a tool that changes something stopped before it did anything.</summary>
    public Func<ToolText, bool>? Untouched { get; init; }
    /// <summary>True for a tool that changes something and can do a part of it before it fails, without any harm in doing it again.</summary>
    public bool Repeatable { get; init; }

    /// <summary>Hands the answer on, or says why it can't be used.</summary>
    public ToolText Accept(ToolText answer)
    {
        if (Expected.Count == 0 || Expected.Contains(answer.ExitCode)) return answer;
        throw new IncompleteException(Failure(answer));
    }

    /// <summary>What the tool itself says about its failure, in one line.</summary>
    internal Phrase Failure(ToolText answer)
    {
        string[] lines = (answer.Error + "\n" + answer.Output).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        // Package managers say harmless things first, and GRUB names the settings files that it reads.
        int at = Array.FindIndex(lines, line => Reasons.Any(sign => line.StartsWith(sign, StringComparison.Ordinal)));
        if (at < 0) at = Math.Max(0, Array.FindIndex(lines, line => !line.StartsWith("Sourcing file ", StringComparison.Ordinal)));
        // Some only announce the reason and give it a line of its own.
        string? said = lines.Length == 0 ? null : lines[at].EndsWith(':') && at + 1 < lines.Length ? lines[at] + " " + lines[at + 1] : lines[at];
        if (said is null) return Changes ? (Phrase)$"{Exact(Tool)} failed (exit code {answer.ExitCode})." : (Phrase)$"{Exact(Tool)} couldn't answer (exit code {answer.ExitCode}).";
        // Another sentence can follow.
        var words = Exact((said.Length > 300 ? said[..300] : said) + (said[^1] is '.' or '!' or '?' ? "" : "."));
        return Changes ? (Phrase)$"{Exact(Tool)} failed (exit code {answer.ExitCode}): {words}" : (Phrase)$"{Exact(Tool)} couldn't answer (exit code {answer.ExitCode}): {words}";
    }
}

public sealed record ToolText(int ExitCode, string Output, string Error)
{
    public IEnumerable<string> Lines => Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

public sealed record FileFacts(long Size, uint Owner, DateTimeOffset Modified)
{
    /// <summary>What it is and who may do what with it, as the kernel keeps it.</summary>
    public uint Mode { get; init; }
    public ulong Inode { get; init; }
    public uint DeviceMajor { get; init; }
    public uint DeviceMinor { get; init; }
}

/// <summary>Room on a file system. Available is what a normal account can still use. FileEntries is 0 where the file system has no limit.</summary>
public sealed record DiskSpace(ulong Total, ulong Available, ulong FileEntries, ulong FreeFileEntries)
{
    /// <summary>What no file uses. It is more than what is available where the disk keeps some of it for root.</summary>
    public ulong Free { get => Math.Max(field, Available); init; }
}

/// <summary>A question that couldn't be answered. The message is shown to the person.</summary>
public sealed class IncompleteException(Phrase message) : Exception(message)
{
    /// <summary>False when the tool certainly never ran, so it can't have changed anything.</summary>
    public bool Started { get; private init; } = true;

    public static IncompleteException Missing(string tool) => NotStarted($"{Exact(tool)} isn't installed, so this couldn't be checked.");
    public static IncompleteException NotStarted(Phrase message) => new(message) { Started = false };

    /// <summary>The reason to show when an answer is missing or can't be read. Null for anything else, which is a mistake in KillerBench and must be seen.</summary>
    internal static Phrase? Explain(Exception error) => error switch
    {
        IncompleteException => Phrase.From(error.Message),
        // How to get further is said by the command line and the window, because both can ask for the password.
        UnauthorizedAccessException => Closed(error.Message),
        FileNotFoundException missing => $"A file that is needed isn't there: {Exact(missing.FileName ?? missing.Message)}",
        IOException => $"Reading failed: {Phrase.From(error.Message)}",
        JsonException or FormatException or OverflowException or KeyNotFoundException or InvalidOperationException => $"The answer has a form that KillerBench doesn't know: {Phrase.From(error.Message)}",
        _ => null
    };

    // .NET says "Access to the path '/boot/grub/grub.cfg' is denied.", and the calls to the kernel say "/boot/grub/grub.cfg: Permission denied".
    private static Phrase Closed(string message)
    {
        int start = message.IndexOf('/');
        if (start < 0) return $"This account may not read everything that is needed.";
        int end = start > 0 && message[start - 1] == '\'' ? message.LastIndexOf('\'') : message.LastIndexOf(": ", StringComparison.Ordinal);
        return $"This account may not read {Exact(end > start ? message[start..end] : message[start..])}.";
    }
}
