using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace KillerBench.Engine.Core.Texts;

/// <summary>A name, a command or the words of a tool: it stays as it is in every language.</summary>
public readonly record struct Exact(string Text)
{
    public override string ToString() => Text;
}

/// <summary>A number as it is written in English. Whole is set for a number without decimals, which can decide the plural.</summary>
internal readonly record struct Number(string Text, long? Whole);

/// <summary>
/// A sentence for a person, as an English pattern and the values in it. It is written as an interpolated string: Phrase text = $"{count} files are gone.";
/// A plain string in a hole doesn't compile, because it could be a piece of English that nobody can translate. A name or a command says that it is one: Exact(name).
/// Wherever a string is wanted, the phrase gives its English text, and From finds the way back. So results, records and files keep plain English strings,
/// and only what shows them to a person needs to know about phrases.
/// </summary>
[InterpolatedStringHandler]
public sealed class Phrase
{
    /// <summary>Far more than a window shows in a day. What was made first is forgotten first, and then only shows in English.</summary>
    private const int MostRemembered = 50_000;
    private static readonly ConcurrentDictionary<string, Phrase> Known = new(StringComparer.Ordinal);
    private static readonly ConcurrentQueue<string> Order = new();

    private readonly StringBuilder pattern;
    private readonly List<object> values;
    private string? english;

    public Phrase(int literalLength, int formattedCount)
    {
        pattern = new(literalLength + formattedCount * 3);
        values = new(formattedCount);
    }

    internal Phrase(string pattern, IEnumerable<object> values) => (this.pattern, this.values) = (new(pattern), [.. values]);

    /// <summary>The English text with {0}, {1} and so on for the values. This is what gets translated.</summary>
    public string Pattern => pattern.ToString();
    /// <summary>Exact, Number, Phrase, or a list of phrases.</summary>
    internal IReadOnlyList<object> Values => values;
    /// <summary>The number that decides the plural, and the English sentence for one of them. Null for a sentence that doesn't count.</summary>
    internal (long Number, string One)? Counted { get; init; }

    public string English => english ??= Counted is { Number: 1, One: var one } ? one : With(Pattern, null);

    public void AppendLiteral(string text) => pattern.Append(Escape(text));
    public void AppendFormatted(Exact text) => Append(text);
    public void AppendFormatted(Phrase phrase) => Append(phrase ?? throw new ArgumentNullException(nameof(phrase)));
    public void AppendFormatted(IReadOnlyList<Phrase> list) => Append(list.ToArray());
    public void AppendFormatted(long number) => Append(new Number(number.ToString(CultureInfo.InvariantCulture), number));
    public void AppendFormatted(ulong number) => Append(new Number(number.ToString(CultureInfo.InvariantCulture), number <= long.MaxValue ? (long)number : null));
    public void AppendFormatted(double number, string format) => Append(new Number(number.ToString(format, CultureInfo.InvariantCulture), null));

    /// <summary>The sentence in the language of a book. What has no translation there stays English.</summary>
    public string In(PhraseBook book)
    {
        ArgumentNullException.ThrowIfNull(book);
        long? number = Counted?.Number ?? values.OfType<Number>().Select(value => value.Whole).FirstOrDefault();
        return (book.Find(Pattern, number) ?? (HasWords(Pattern) ? null : Pattern)) is { } translated ? With(translated, book) : book.AsItIs(English);
    }

    /// <summary>False for a pattern that only puts its values together, such as "{0}: {1}". It needs no translation.</summary>
    public static bool HasWords(string pattern) => pattern?.Any(char.IsLetter) == true;

    /// <summary>The phrase that has this English text. Text that isn't known becomes a phrase without values, which still finds a translation when there is one for exactly this text.</summary>
    public static Phrase From(string english)
    {
        ArgumentNullException.ThrowIfNull(english);
        return Known.TryGetValue(english, out var phrase) ? phrase : new(Escape(english), []);
    }

    /// <summary>False when the English text alone says it all: it has no value and no plural, or it is only a name.</summary>
    public bool Varies => Counted is not null || values.Count > 1 || values.Count == 1 && !(values[0] is Exact && Pattern == "{0}");

    /// <summary>Makes From find it. Everything that turns into a string does this by itself.</summary>
    public Phrase Remember()
    {
        if (!Varies || !Known.TryAdd(English, this)) return this;
        Order.Enqueue(English);
        if (Order.Count > MostRemembered && Order.TryDequeue(out string? oldest)) Known.TryRemove(oldest, out _);
        return this;
    }

    public override string ToString() => Remember().English;
    [return: NotNullIfNotNull(nameof(phrase))]
    public static implicit operator string?(Phrase? phrase) => phrase?.ToString();
    public static implicit operator Phrase(Exact text) => new("{0}", [text]);

    // The pieces would each get their translation, but what was glued together wouldn't.
    [Obsolete("Write it as one phrase, or it can't be translated.", error: true)]
    public static string operator +(Phrase first, string second) => first.English + second;
    [Obsolete("Write it as one phrase, or it can't be translated.", error: true)]
    public static string operator +(string first, Phrase second) => first + second.English;

    internal static string Escape(string text) => text.Replace("{", "{{", StringComparison.Ordinal).Replace("}", "}}", StringComparison.Ordinal);

    /// <summary>The places in a pattern. Null when it isn't written right.</summary>
    public static IReadOnlyList<int>? Places(string pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        var places = new List<int>();
        try { Fill(pattern, place => { places.Add(place); return ""; }); }
        catch (FormatException) { return null; }
        return places;
    }

    private void Append(object value)
    {
        pattern.Append('{').Append(CultureInfo.InvariantCulture, $"{values.Count}").Append('}');
        values.Add(value);
    }

    private string With(string text, PhraseBook? book) => Fill(text, place => place < values.Count ? Text(values[place], book) : "");

    private static string Fill(string text, Func<int, string> say)
    {
        var filled = new StringBuilder(text.Length + 32);
        for (int at = 0; at < text.Length; at++)
        {
            char letter = text[at];
            if (letter is not ('{' or '}')) { filled.Append(letter); continue; }
            if (at + 1 < text.Length && text[at + 1] == letter) { filled.Append(letter); at++; continue; }
            int end = letter == '{' ? text.IndexOf('}', at) : -1;
            if (end < 0 || !int.TryParse(text.AsSpan(at + 1, end - at - 1), NumberStyles.None, CultureInfo.InvariantCulture, out int place)) throw new FormatException("A pattern has a brace that doesn't belong to a place: " + text);
            filled.Append(say(place));
            at = end;
        }
        return filled.ToString();
    }

    private static string Text(object value, PhraseBook? book) => value switch
    {
        Exact exact => book is null ? exact.Text : book.AsItIs(exact.Text),
        Number number => book is null ? number.Text : number.Text.Replace('.', book.DecimalMark),
        Phrase phrase => book is null ? phrase.English : phrase.In(book),
        IReadOnlyList<Phrase> list => List(list, book),
        _ => throw new InvalidOperationException("A phrase holds something it doesn't know.")
    };

    private static string List(IReadOnlyList<Phrase> list, PhraseBook? book)
    {
        string between = book?.ListSeparator ?? ", ";
        return string.Join(between, list.Select(item => Text(item, book)));
    }
}

/// <summary>What goes into a phrase. Meant for "using static".</summary>
public static class Wording
{
    public static Exact Exact(string text) => new(text ?? throw new ArgumentNullException(nameof(text)));

    /// <summary>Names, one after the other.</summary>
    public static IReadOnlyList<Phrase> List(IEnumerable<string> names) => [.. names.Select(name => (Phrase)new Exact(name))];
    public static IReadOnlyList<Phrase> List(IEnumerable<Phrase> items) => [.. items];

    /// <summary>A sentence that counts. Both are needed in English, and a translation has as many forms as its language.</summary>
    /// <param name="one">What it says for exactly one.</param>
    /// <param name="many">What it says for every other number. Its values are the ones a translation can use.</param>
    public static Phrase Plural(long number, Phrase one, Phrase many)
    {
        ArgumentNullException.ThrowIfNull(one);
        ArgumentNullException.ThrowIfNull(many);
        return new(many.Pattern, many.Values) { Counted = (number, one.English) };
    }

    /// <summary>Said before something that neither KillerBench nor the system can bring back.</summary>
    public const string NoWayBack = "This can't be undone.";

    /// <summary>Whole sentences, one after the other. What is null is left out.</summary>
    public static Phrase Sentences(Phrase? first, Phrase? second, Phrase? third = null)
    {
        Phrase? said = null;
        foreach (var next in (Phrase?[])[first, second, third])
            if (said is null) said = next;
            else if (next is not null) said = (Phrase)$"{said} {next}";
        return said ?? throw new ArgumentException("There has to be a sentence.");
    }

    /// <summary>The same for texts that came as strings.</summary>
    public static Phrase Sentences(IEnumerable<string> texts) => texts.Select(Phrase.From).Aggregate((said, next) => Sentences(said, next));
}
