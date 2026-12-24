using System.Text.Json;

namespace KillerBench.Engine.Linux;

/// <summary>What the helper says. Started comes before anything can change, and everything but Started and Progress is the last word.</summary>
public enum HelperReplyKind { Refused, Started, Progress, Scan, Records, Review, Preview, Repair, Closed }

public sealed record RepairAnswer(string Id, RecipeRunOutcome Outcome, string Detail, bool Uncertain)
{
    /// <summary>True when the same repair was started before and nothing has confirmed it. Then nothing was changed this time.</summary>
    public bool OpenBefore { get; init; }
}

/// <summary>A repair that was started and never confirmed. Repair is null when the record is damaged.</summary>
public sealed record RecordAnswer(string Id, OpenRepairState State, string Fingerprint, bool InUse)
{
    public string? Repair { get; init; }
    /// <summary>What was picked for it, such as one service. Null when there was nothing to pick.</summary>
    public string? Target { get; init; }
    public DateTimeOffset? StartedUtc { get; init; }
}

public sealed record HelperReply(HelperReplyKind Kind)
{
    public string? Text { get; init; }
    public ScanResult? Scan { get; init; }
    public IReadOnlyList<RecordAnswer>? Records { get; init; }
    public RepairPreview? Preview { get; init; }
    public RepairAnswer? Repair { get; init; }
    public CloseRepairOutcome? Closed { get; init; }
    /// <summary>How the thing that was repaired stands now, for a review.</summary>
    public CheckStatus? Status { get; init; }
    /// <summary>How the sentences in here are made, each one as PhraseJson. The helper only knows English, and with this the window can say them in its language.</summary>
    public IReadOnlyList<string>? Phrases { get; init; }

    public static HelperReply Refused(Phrase why) => new(HelperReplyKind.Refused) { Text = why };
}

/// <summary>Writes each reply as one line. A window that is gone must never stop a repair, so a broken pipe only ends the writing.</summary>
public sealed class HelperOutput(TextWriter output) : IProgress<HelperReply>
{
    private readonly Lock gate = new();
    private bool gone;

    /// <summary>True as soon as something could have changed, even when nobody heard it.</summary>
    public bool Started { get; private set; }

    public static string Line(HelperReply reply)
    {
        ArgumentNullException.ThrowIfNull(reply);
        string[] phrases = [.. Texts(reply).OfType<string>().Distinct(StringComparer.Ordinal).Select(Phrase.From).Where(phrase => phrase.Varies).Select(PhraseJson.Write)];
        return JsonSerializer.Serialize(reply with { Phrases = phrases.Length > 0 ? phrases : null }, HelperJson.Default.HelperReply);
    }

    /// <summary>Every sentence for a person in a reply.</summary>
    private static IEnumerable<string?> Texts(HelperReply reply) =>
        [reply.Text, reply.Repair?.Detail, reply.Preview?.Detail, reply.Preview?.Next, .. Texts(reply.Preview?.Choices), .. Texts(reply.Preview?.Changes),
            .. (reply.Scan?.Checks ?? []).SelectMany(check => (IEnumerable<string?>)[check.Detail, check.Next, .. Texts(check.Items)])];

    private static IEnumerable<string?> Texts(IReadOnlyList<ProbeChoice>? items) => (items ?? []).SelectMany(item => (string?[])[item.Label, item.Detail]);

    public void Report(HelperReply value)
    {
        string line = Line(value);
        lock (gate)
        {
            Started |= value.Kind == HelperReplyKind.Started;
            if (gone) return;
            try { output.WriteLine(line); output.Flush(); }
            catch (Exception error) when (error is IOException or ObjectDisposedException) { gone = true; }
        }
    }
}
