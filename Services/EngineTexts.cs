using System.IO;
using System.IO.Compression;
using System.Reflection;
using KillerBench.Engine.Core.Texts;

namespace KillerBench.Services;

/// <summary>
/// The engine writes its sentences in English, and here they get the window's language. Both windows bring the translations along, one zip for each part of
/// the engine (Texts/Texts.targets). What a language doesn't have stays English. Called by LocalizedText.Of, from the window's own thread.
/// </summary>
internal static class EngineTexts
{
    private const string Prefix = "Texts.";
    private static Locale read = Locale.EnUS;
    private static PhraseBook? book;

    /// <summary>A language of their own for the checks.</summary>
    internal static PhraseBook? Instead { get; set; }

    internal static string Of(string english) => Book()?.Say(english) ?? english;

    /// <summary>False when this text would stand in English in a window that isn't.</summary>
    internal static bool CanSay(string english) => Book()?.Has(english) ?? true;

    private static PhraseBook? Book()
    {
        if (read != LocaleManager.Current) (read, book) = (LocaleManager.Current, Read(LocaleManager.Current));
        return Instead ?? book;
    }

    /// <summary>True when the engine has sentences in this language.</summary>
    internal static bool Has(Locale locale) => Read(locale) is not null;

    private static PhraseBook? Read(Locale locale)
    {
        if (LocaleManager.FileFor(locale) is not { } language) return null;
        var app = typeof(EngineTexts).Assembly;
        var files = new List<Stream>();
        foreach (string part in app.GetManifestResourceNames().Where(name => name.StartsWith(Prefix, StringComparison.Ordinal)))
        {
            if (app.GetManifestResourceStream(part) is not { } packed) continue;
            using var zip = new ZipArchive(packed);
            if (zip.GetEntry(language + ".json") is not { } entry) continue;
            var text = new MemoryStream();
            using (var words = entry.Open()) words.CopyTo(text);
            text.Position = 0;
            files.Add(text);
        }
        return files.Count == 0 ? null : PhraseBook.Read(language, [.. files]);
    }
}
