namespace KillerBench.Engine.Linux;

/// <summary>
/// Collects what one check finds and turns it into its result by one rule: a problem that was found is reported even when
/// another part couldn't be read, and healthy is said only when every part answered. The sentences come in as phrases, so that
/// a window can say them in another language.
/// </summary>
internal sealed class Evidence
{
    internal const string Healthy = "healthy", Problem = "problem", Repairable = "repairable", Information = "information", NotPresent = "not-present";
    private const int NamesInASentence = 5;
    private readonly List<ProbeChoice> items = [];
    private readonly List<Phrase> labels = [], unread = [];

    public int Count => items.Count;
    public IEnumerable<string> Values => items.Select(item => item.Value);

    /// <summary>One thing that was found. Without a label it goes by its value, which is a name then.</summary>
    public void Found(string value, Phrase? label = null, Phrase? detail = null)
    {
        label ??= Exact(value);
        labels.Add(label);
        items.Add(new(value, label) { Detail = detail });
    }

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

    public void Missed(Phrase why)
    {
        if (!unread.Any(known => known.English == why.English)) unread.Add(why);
    }

    /// <summary>The result of a check that looks for problems. The names of what was found go into the sentence about the problem.</summary>
    public PrimitiveResult Result(Phrase healthy, Func<Phrase, Phrase> problem, Phrase? next = null)
    {
        if (items.Count > 0) return Say(Problem, unread.Count == 0 ? problem(Names()) : NotAll(problem(Names()), Unread()), next) with { Choices = items };
        return unread.Count > 0 ? PrimitiveResult.Unavailable(Unread()) : Say(Healthy, healthy);
    }

    /// <summary>The same, when what to do next names the first thing that was found.</summary>
    public PrimitiveResult Result(Phrase healthy, Func<Phrase, Phrase> problem, Func<ProbeChoice, Phrase> next) =>
        Result(healthy, problem, items.Count > 0 ? next(items[0]) : null);

    /// <summary>True when a part couldn't be read.</summary>
    public bool Lacks => unread.Count > 0;

    /// <summary>The result of a check that lists something which is no problem by itself.</summary>
    public PrimitiveResult Listing(Phrase none, Func<Phrase> some, Phrase? next = null)
    {
        if (items.Count > 0) return Say(Information, Lacks ? NotAll(some(), Unread()) : some(), next) with { Choices = items };
        return Lacks ? PrimitiveResult.Unavailable(Unread()) : Say(Healthy, none);
    }

    public static PrimitiveResult Good(Phrase text) => Say(Healthy, text);
    public static PrimitiveResult Bad(Phrase text, Phrase? next = null) => Say(Problem, text, next);
    /// <summary>A problem that one of the repairs is made for.</summary>
    public static PrimitiveResult Fixable(Phrase text, Phrase? next = null) => Say(Repairable, text, next);
    public static PrimitiveResult Fixable(Phrase text, IReadOnlyList<ProbeChoice> choices) => Say(Repairable, text) with { Choices = choices };
    public static PrimitiveResult Info(Phrase text, Phrase? next = null) => Say(Information, text, next);
    /// <summary>The thing to check isn't on this computer.</summary>
    public static PrimitiveResult Absent(Phrase text) => Say(NotPresent, text);

    /// <summary>What was found, and why there can be more.</summary>
    public static Phrase NotAll(Phrase found, Phrase why) => Sentences(found, $"Not everything could be read.", why);

    /// <summary>The first few of many, and how many more there are.</summary>
    public static Phrase Some(IReadOnlyCollection<Phrase> all, int most = NamesInASentence)
    {
        if (all.Count > most) return $"{List(all.Take(most))} and {all.Count - most} more";
        return $"{List(all)}";
    }

    private static PrimitiveResult Say(string value, Phrase detail, Phrase? next = null) =>
        new(true, value, "") { Detail = detail, Next = next };

    private Phrase Names() => Some(labels);

    private Phrase Unread() => unread.Aggregate((said, more) => Sentences(said, more));
}
