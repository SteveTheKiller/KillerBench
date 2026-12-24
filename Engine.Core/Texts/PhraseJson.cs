using System.Buffers;
using System.Text;
using System.Text.Json;

namespace KillerBench.Engine.Core.Texts;

/// <summary>
/// A phrase as JSON: a list with its pattern and its values. A text is a name, a number is a number, a list that begins with a text is a phrase,
/// and {"list":[...]} is a list of phrases. A phrase that counts ends with {"count":2,"one":"..."}. Nothing else is read.
/// </summary>
public static class PhraseJson
{
    public static string Write(Phrase phrase)
    {
        ArgumentNullException.ThrowIfNull(phrase);
        var text = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(text)) Write(writer, phrase);
        return Encoding.UTF8.GetString(text.WrittenSpan);
    }

    /// <summary>Null for everything that isn't a whole phrase.</summary>
    public static Phrase? Read(string text)
    {
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(text));
        try
        {
            if (!reader.Read()) return null;
            var phrase = Read(ref reader);
            return reader.Read() ? null : phrase;
        }
        catch (JsonException) { return null; }
    }

    private static void Write(Utf8JsonWriter writer, Phrase phrase)
    {
        writer.WriteStartArray();
        writer.WriteStringValue(phrase.Pattern);
        foreach (object part in phrase.Values)
            switch (part)
            {
                case Exact exact: writer.WriteStringValue(exact.Text); break;
                case Number number: writer.WriteRawValue(number.Text); break;
                case Phrase inner: Write(writer, inner); break;
                case IReadOnlyList<Phrase> list:
                    writer.WriteStartObject();
                    writer.WriteStartArray("list");
                    foreach (var item in list) Write(writer, item);
                    writer.WriteEndArray();
                    writer.WriteEndObject();
                    break;
            }
        if (phrase.Counted is { } counted)
        {
            writer.WriteStartObject();
            writer.WriteNumber("count", counted.Number);
            writer.WriteString("one", counted.One);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }

    private static Phrase Read(ref Utf8JsonReader reader)
    {
        if (reader.TokenType != JsonTokenType.StartArray) throw new JsonException("A phrase is a list.");
        string pattern = Text(ref reader);
        var values = new List<object>();
        (long, string)? counted = null;
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            if (counted is not null) throw new JsonException("The count of a phrase comes last.");
            switch (reader.TokenType)
            {
                case JsonTokenType.String: values.Add(new Exact(reader.GetString() ?? "")); break;
                case JsonTokenType.Number: values.Add(new Number(Encoding.UTF8.GetString(reader.ValueSpan), reader.TryGetInt64(out long whole) ? whole : null)); break;
                case JsonTokenType.StartArray: values.Add(Read(ref reader)); break;
                case JsonTokenType.StartObject:
                    if (!reader.Read() || reader.TokenType != JsonTokenType.PropertyName) throw new JsonException("A phrase holds something it doesn't know.");
                    if (reader.ValueTextEquals("list")) values.Add(List(ref reader));
                    else counted = Count(ref reader);
                    if (!reader.Read() || reader.TokenType != JsonTokenType.EndObject) throw new JsonException("A phrase holds something it doesn't know.");
                    break;
                default: throw new JsonException("A phrase holds something it doesn't know.");
            }
        }
        if (Phrase.Places(pattern) is not { } places || places.Any(place => place >= values.Count)) throw new JsonException("The pattern of a phrase doesn't fit its values.");
        return new(pattern, values) { Counted = counted };
    }

    private static Phrase[] List(ref Utf8JsonReader reader)
    {
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartArray) throw new JsonException("A list in a phrase is a list.");
        var items = new List<Phrase>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray) items.Add(Read(ref reader));
        return [.. items];
    }

    private static (long, string) Count(ref Utf8JsonReader reader)
    {
        if (!reader.ValueTextEquals("count") || !reader.Read() || reader.TokenType != JsonTokenType.Number || !reader.TryGetInt64(out long number)
            || !reader.Read() || reader.TokenType != JsonTokenType.PropertyName || !reader.ValueTextEquals("one")) throw new JsonException("The count of a phrase has a number and the sentence for one.");
        return (number, Text(ref reader));
    }

    private static string Text(ref Utf8JsonReader reader) =>
        reader.Read() && reader.TokenType == JsonTokenType.String && reader.GetString() is { } text ? text : throw new JsonException("Here a text is missing.");
}
