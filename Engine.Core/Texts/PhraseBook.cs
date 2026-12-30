using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace KillerBench.Engine.Core.Texts;

/// <summary>
/// The engine's sentences in one language. The English text of a sentence isn't in it. Its key stands for it, so the languages stay small,
/// and a sentence that changes in English loses its old translation by itself.
/// </summary>
public sealed partial class PhraseBook
{
    private readonly Dictionary<string, Dictionary<string, string>> entries = new(StringComparer.Ordinal);

    private const string LeftToRightMark = "\u200E", RightToLeftMark = "\u200F";
    private readonly bool rightToLeft;

    private PhraseBook(string language) => (Language, rightToLeft) = (language, language.Split('-')[0] is "ar" or "he" or "fa" or "ur");

    /// <summary>Such as de-DE.</summary>
    public string Language { get; }
    internal char DecimalMark { get; private set; } = '.';
    internal string ListSeparator { get; private set; } = ", ";

    public static string Key(string pattern) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(pattern)).AsSpan(0, 4));

    /// <summary>Reads the files of one language, wherever they come from. A later one adds to those before it.</summary>
    /// <exception cref="JsonException">A file isn't one of these.</exception>
    public static PhraseBook Read(string language, params ReadOnlySpan<Stream> files)
    {
        var book = new PhraseBook(language);
        foreach (var file in files)
        {
            using var json = JsonDocument.Parse(file);
            if (json.RootElement.ValueKind != JsonValueKind.Object) throw new JsonException("A file of sentences is one object.");
            foreach (var entry in json.RootElement.EnumerateObject())
                book.entries[entry.Name] = entry.Value.ValueKind == JsonValueKind.Object
                    ? entry.Value.EnumerateObject().ToDictionary(form => form.Name, form => Text(form.Value), StringComparer.Ordinal)
                    : new(StringComparer.Ordinal) { [PluralForm.Other] = Text(entry.Value) };
        }
        // Written like sentences, so that a translator says them the same way.
        if (book.Find("1.5") is { Length: 3 } number) book.DecimalMark = number[1];
        if (book.Find("{0}, {1}") is { } list && list.IndexOf("{1}", StringComparison.Ordinal) is > 3 and var end) book.ListSeparator = list[3..end];
        return book;

        static string Text(JsonElement value) => value.ValueKind == JsonValueKind.String && value.GetString() is { } text ? text : throw new JsonException("A sentence is a text, or one text for each plural form.");
    }

    /// <summary>True when there is a translation for an English text of the engine, or when it needs none.</summary>
    public bool Has(string english) => Phrase.From(english).Pattern is var pattern && (!Phrase.HasWords(pattern) || Find(pattern) is not null);

    /// <summary>What to show for an English text of the engine. Text without a translation comes back as it is.</summary>
    public string Say(string english)
    {
        string said = Phrase.From(english).In(this);
        if (!rightToLeft) return said;
        // WPF gives the end of a bracket the direction of the sentence, so "SSD (TRIM)" would lose it to the other side.
        said = NameWithBracket().Replace(said, "$0" + LeftToRightMark);
        // Avalonia puts a period that ends a paragraph behind a name or a number on its right, also where the sentence reads from right to left.
        return EndsAfterLeftToRight(said) ? said + RightToLeftMark : said;
    }

    // A bracket that goes with the name in front of it, where the sentence goes on from right to left or ends.
    [GeneratedRegex(@"(?<=[A-Za-z0-9\u200E] ?)\([^()\u0590-\u08FF\uFB1D-\uFDFF\uFE70-\uFEFC]*[A-Za-z0-9\u200E]\)(?=[^\w\u200E]*(?:$|[\u0590-\u08FF\uFB1D-\uFDFF\uFE70-\uFEFC]))", RegexOptions.CultureInvariant)]
    private static partial Regex NameWithBracket();

    private static bool EndsAfterLeftToRight(string text)
    {
        int last = text.Length - 1;
        while (last >= 0 && char.IsPunctuation(text[last])) last--;
        return last >= 0 && last < text.Length - 1 && (text[last] == LeftToRightMark[0] || char.IsAsciiLetterOrDigit(text[last]));
    }

    /// <summary>A name, a command or an English sentence as it is shown in this language. Among words that read from right to left it gets the marks that
    /// keep its own order. They can't be seen, and what is copied or saved is never taken from here.</summary>
    internal string AsItIs(string text) => !rightToLeft || text.Length == 0 || text.FirstOrDefault(char.IsLetter) is >= '\u0590' and <= '\u08FF' or >= '\uFB1D' and <= '\uFDFF' or >= '\uFE70' and <= '\uFEFF' ? text : LeftToRightMark + text + LeftToRightMark;

    /// <summary>The translated pattern. Null when there is none.</summary>
    internal string? Find(string pattern, long? number = null)
    {
        if (!entries.TryGetValue(Key(pattern), out var forms)) return null;
        return forms.GetValueOrDefault(number is { } counted ? PluralForm.Of(Language, counted) : PluralForm.Other) ?? forms.GetValueOrDefault(PluralForm.Other) ?? forms.Values.FirstOrDefault();
    }
}

/// <summary>Which form of a word goes with a number, by the rules of Unicode's CLDR for whole numbers.</summary>
public static class PluralForm
{
    public const string One = "one", Two = "two", Few = "few", Many = "many", Other = "other";

    /// <summary>The forms a translation has to have, in this order.</summary>
    public static IReadOnlyList<string> All(string language) => Tongue(language) switch
    {
        "ja" or "ko" or "vi" or "zh" or "id" or "th" => [Other],
        "cs" => [One, Few, Other],
        "pl" or "ru" or "uk" => [One, Few, Many],
        "sl" => [One, Two, Few, Other],
        "ar" => [One, Two, Few, Many, Other],
        "he" => [One, Two, Other],
        _ => [One, Other]
    };

    public static string Of(string language, long number)
    {
        long count = Math.Abs(number), ten = count % 10, hundred = count % 100;
        return Tongue(language) switch
        {
            "ja" or "ko" or "vi" or "zh" or "id" or "th" => Other,
            "fr" or "pt" or "hi" or "bn" or "fa" => count <= 1 ? One : Other,
            "cs" => count == 1 ? One : count is >= 2 and <= 4 ? Few : Other,
            "pl" => count == 1 ? One : ten is >= 2 and <= 4 && hundred is not (>= 12 and <= 14) ? Few : Many,
            "ru" or "uk" => ten == 1 && hundred != 11 ? One : ten is >= 2 and <= 4 && hundred is not (>= 12 and <= 14) ? Few : Many,
            "sl" => hundred switch { 1 => One, 2 => Two, 3 or 4 => Few, _ => Other },
            "ar" => count == 1 ? One : count == 2 ? Two : hundred is >= 3 and <= 10 ? Few : hundred >= 11 ? Many : Other,
            "he" => count == 1 ? One : count == 2 ? Two : Other,
            _ => count == 1 ? One : Other
        };
    }

    private static string Tongue(string language) => language.Split('-')[0].ToLowerInvariant();
}
