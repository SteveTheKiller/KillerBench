using System.IO;
using KillerBench.Engine.Core.Texts;
using KillerBench.Engine.Linux;

/// <summary>A Linux computer made of recorded files and answers, so a check can be tested on any system. Anything that wasn't recorded ends the test.</summary>
internal sealed class RecordedLinux : ILinuxSystem
{
    private readonly Dictionary<string, string> texts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> links = new(StringComparer.Ordinal);
    private readonly Dictionary<string, FileFacts> facts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DiskSpace> spaces = new(StringComparer.Ordinal);
    private readonly HashSet<string> denied = new(StringComparer.Ordinal);
    private readonly HashSet<string> lost = new(StringComparer.Ordinal);
    private readonly HashSet<string> tools = new(StringComparer.Ordinal);
    private readonly HashSet<string> changes = new(StringComparer.Ordinal);
    private readonly List<(int Waits, Action<RecordedLinux> Effect)> later = [];
    private readonly Dictionary<string, Func<ToolText>> answers = new(StringComparer.Ordinal);

    public bool IsRoot { get; set; }
    public uint UserId { get; set; } = 1000;
    public string Home { get; set; } = "/home/person";
    public DateTimeOffset Now { get; init; } = new(2026, 12, 23, 18, 0, 0, TimeSpan.Zero);
    /// <summary>Every command that was asked for, in order.</summary>
    public List<string> Asked { get; } = [];
    /// <summary>What was asked for and isn't recorded, for a test in which something in between shows every mistake as "unknown".</summary>
    public List<string> Missing { get; } = [];
    /// <summary>What the last tool that changed something got in its environment.</summary>
    public IReadOnlyDictionary<string, string>? Settings { get; private set; }

    public RecordedLinux File(string path, string text) { texts[path] = text; return this; }
    public RecordedLinux Link(string path, string target) { links[path] = target; return this; }
    /// <summary>A link to something that isn't there.</summary>
    public RecordedLinux LostLink(string path, string target) { lost.Add(path); return Link(path, target); }
    public RecordedLinux Fact(string path, FileFacts about) { facts[path] = about; return this; }
    public RecordedLinux Gone(string path) { texts.Remove(path); links.Remove(path); facts.Remove(path); lost.Remove(path); return this; }
    public RecordedLinux Space(string mount, DiskSpace space) { spaces[mount] = space; return this; }
    public RecordedLinux Deny(string path) { denied.Add(path); return this; }
    /// <summary>The tool is installed. Asking it something that wasn't recorded still ends the test.</summary>
    public RecordedLinux Tool(params string[] names) { tools.UnionWith(names); return this; }
    public RecordedLinux Answer(string command, string output, int exit = 0, string error = "")
    {
        tools.Add(command.Split(' ')[0]);
        answers[command] = () => new(exit, output, error);
        return this;
    }
    public RecordedLinux Fail(string command, string why)
    {
        tools.Add(command.Split(' ')[0]);
        answers[command] = () => throw new IncompleteException(Phrase.From(why));
        return this;
    }

    /// <summary>A tool that changes the computer. The checks may not ask for it, only a repair.</summary>
    public RecordedLinux Change(string command, Action<RecordedLinux> effect, int exit = 0, string error = "")
    {
        tools.Add(command.Split(' ')[0]);
        changes.Add(command);
        answers[command] = () => { effect(this); return new(exit, "", error); };
        return this;
    }
    /// <summary>A change that ends in another way than with an exit code.</summary>
    public RecordedLinux Stop(string command, IncompleteException how)
    {
        tools.Add(command.Split(' ')[0]);
        changes.Add(command);
        answers[command] = () => throw how;
        return this;
    }
    /// <summary>Something that happens by itself after this many waits.</summary>
    public RecordedLinux AfterWaiting(int waits, Action<RecordedLinux> effect) { later.Add((waits, effect)); return this; }
    public TimeSpan Waited { get; private set; }

    public Task WaitAsync(TimeSpan time, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Waited += time;
        for (int i = later.Count - 1; i >= 0; i--)
        {
            var (waits, effect) = later[i];
            if (waits > 1) { later[i] = (waits - 1, effect); continue; }
            later.RemoveAt(i);
            effect(this);
        }
        return Task.CompletedTask;
    }

    public bool HasTool(string name) => tools.Contains(name);

    public Task<ToolText> RunAsync(ToolCall call, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!HasTool(call.Tool)) throw IncompleteException.Missing(call.Tool);
        string command = (call.Tool + " " + string.Join(' ', call.Arguments)).TrimEnd();
        Asked.Add(command);
        if (!answers.TryGetValue(command, out var answer)) throw NotRecorded(command);
        if (call.Changes != changes.Contains(command)) throw NotRecorded(command + (call.Changes ? " as a change" : " as a question"));
        if (call.Changes) Settings = call.Settings;
        return Task.FromResult(call.Accept(answer()));
    }

    public string ReadText(string path)
    {
        Allow(path);
        return texts.TryGetValue(path, out string? text) ? text : throw new FileNotFoundException("Not there.", path);
    }

    public bool CanRead(string path) => !denied.Contains(path) && texts.ContainsKey(path);

    public bool Exists(string path) => !lost.Contains(path) && (texts.ContainsKey(path) || links.ContainsKey(path) || facts.ContainsKey(path) || List(path).Count > 0);

    public IReadOnlyList<string> List(string folder)
    {
        Allow(folder);
        string prefix = folder.TrimEnd('/') + "/";
        return [.. texts.Keys.Concat(links.Keys).Concat(facts.Keys).Where(path => path.StartsWith(prefix, StringComparison.Ordinal))
            .Select(path => path[prefix.Length..].Split('/')[0]).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
    }

    public FileFacts? Facts(string path) => facts.TryGetValue(path, out var about) ? about
        : texts.TryGetValue(path, out string? text) ? new(text.Length, 0, Now) : null;

    public string? LinkTarget(string path) => links.GetValueOrDefault(path);

    public DiskSpace Space(string mountPoint) => spaces.TryGetValue(mountPoint, out var space) ? space : throw NotRecorded("space of " + mountPoint);

    private void Allow(string path)
    {
        if (denied.Contains(path)) throw new UnauthorizedAccessException(path);
    }

    private NotRecordedException NotRecorded(string what)
    {
        Missing.Add(what);
        return new(what);
    }

    /// <summary>Not caught by the checks on purpose: a test that forgot a recording must not pass as "Incomplete".</summary>
    private sealed class NotRecordedException(string what) : Exception("Not recorded: " + what);
}
