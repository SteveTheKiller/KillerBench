using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace KillerBench.Engine.Core.Texts;

/// <summary>
/// The engine's sentences in one language. The English text of a sentence isn't in it. Its key stands for it, so the languages stay small,
/// and a sentence that changes in English loses its old translation by itself.
/// </summary>
public sealed class PhraseBook
{
    private readonly Dictionary<string, Dictionary<string, string>> entries = new(StringComparer.Ordinal);

    private PhraseBook(string language) => Language = language;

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

    /// <summary>What to show for an English text of the engine. Text without a translation comes back as it is.</summary>
    public string Say(string english) => Phrase.From(english).In(this);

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
        "ja" or "ko" or "vi" or "zh" or "id" => [Other],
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
            "ja" or "ko" or "vi" or "zh" or "id" => Other,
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
