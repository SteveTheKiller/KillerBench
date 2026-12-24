namespace KillerBench.Engine.Linux;

/// <summary>
/// Collects what one check finds and turns it into its result by one rule: a problem that was found is reported even when
/// another part couldn't be read, and healthy is said only when every part answered. The sentences come in as a fixed text
/// with values, so that they can be translated later.
/// </summary>
internal sealed class Evidence
{
    internal const string Healthy = "healthy", Problem = "problem", Repairable = "repairable", Information = "information", NotPresent = "not-present";
    private const int NamesInASentence = 5;
    private readonly List<ProbeChoice> items = [];
    private readonly List<string> unread = [];

    public int Count => items.Count;
    public IEnumerable<string> Values => items.Select(item => item.Value);

    public void Found(string value, string? label = null, string? detail = null) => items.Add(new(value, label ?? value) { Detail = detail });

    /// <summary>Reads one part. When it can't be read, the others still count.</summary>
    public async Task ReadAsync(Func<Task> part)
    {
        try { await part().ConfigureAwait(false); }
        catch (Exception error) when (IncompleteException.Explain(error) is { } why) { Missed(why); }
    }

    public void Read(Action part)
    {
        try { part(); }
        catch (Exception error) when (IncompleteException.Explain(error) is { } why) { Missed(why); }
    }

    public void Missed(string why)
    {
        if (!unread.Contains(why, StringComparer.Ordinal)) unread.Add(why);
    }

    /// <summary>The result of a check that looks for problems.</summary>
    public PrimitiveResult Result(FormattableString healthy, Func<string, FormattableString> problem, FormattableString? next = null)
    {
        if (items.Count > 0)
            return Say(Problem, Text(problem(Names())) + (unread.Count == 0 ? "" : " Not everything could be read. " + string.Join(" ", unread)), next) with { Choices = items };
        return unread.Count > 0 ? PrimitiveResult.Unavailable(string.Join(" ", unread)) : Say(Healthy, Text(healthy));
    }

    /// <summary>The same, when what to do next names the first thing that was found.</summary>
    public PrimitiveResult Result(FormattableString healthy, Func<string, FormattableString> problem, Func<ProbeChoice, FormattableString> next) =>
        Result(healthy, problem, items.Count > 0 ? next(items[0]) : null);

    public static PrimitiveResult Good(FormattableString text) => Say(Healthy, Text(text));
    public static PrimitiveResult Bad(FormattableString text, FormattableString? next = null) => Say(Problem, Text(text), next);
    /// <summary>A problem that one of the repairs is made for.</summary>
    public static PrimitiveResult Fixable(FormattableString text, FormattableString? next = null) => Say(Repairable, Text(text), next);
    public static PrimitiveResult Fixable(FormattableString text, IReadOnlyList<ProbeChoice> choices) => Say(Repairable, Text(text)) with { Choices = choices };
    public static PrimitiveResult Info(FormattableString text, FormattableString? next = null) => Say(Information, Text(text), next);
    /// <summary>The thing to check isn't on this computer.</summary>
    public static PrimitiveResult Absent(FormattableString text) => Say(NotPresent, Text(text));

    private static PrimitiveResult Say(string value, string detail, FormattableString? next = null) =>
        new(true, value, "") { Detail = detail, Next = next is null ? null : Text(next) };

    private string Names() => string.Join(", ", items.Take(NamesInASentence).Select(item => item.Label)) +
        (items.Count > NamesInASentence ? " and " + (items.Count - NamesInASentence) + " more" : "");

    private static string Text(FormattableString text) => FormattableString.Invariant(text);
}
