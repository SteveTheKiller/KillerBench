using System.Globalization;
using System.Net;
using System.Text;
using KillerBench.Engine.Core.Texts;

namespace KillerBench.Engine.Core.Checks;

/// <summary>The language that a report is saved in. A window gives its own, and the command line writes English.</summary>
/// <param name="Tag">Such as de-DE, for the page.</param>
/// <param name="Say">What to write for an English text of the engine. What has no translation stays as it is.</param>
public sealed record ReportLanguage(string Tag, Func<string, string> Say)
{
    // PhraseBook puts these around names and commands among words that read from right to left. Nobody sees them, but in a copied command they would break it.
    private const char LeftToRight = '\u200E', RightToLeft = '\u200F';
    // A Thai translation has this between its words. Thai is written without spaces, and a window wouldn't know where a line may break.
    private const char WordEnd = '\u200B';

    public static ReportLanguage English { get; } = new("en", english => english);

    /// <summary>What to say about answers that are there in English only. Null when there are none.</summary>
    public string? Note { get; init; }

    /// <summary>The language and the direction, for the page's first tag.</summary>
    public string Attributes => "lang=\"" + Tag + "\"" + (Tag.Split('-')[0] is "ar" or "he" or "fa" or "ur" ? " dir=\"rtl\"" : "");
    /// <summary>For what may be there in English only: it then reads from left to right by itself.</summary>
    public string Auto => Tag.Split('-')[0] == "en" ? "" : " dir=\"auto\"";

    /// <summary>A heading of a text file, in capitals as this language writes them.</summary>
    public string Loud(string heading) => Plain(heading).ToUpper(CultureInfo.GetCultureInfo(Tag));

    /// <summary>A sentence of the report itself, for a page.</summary>
    public string Html(Phrase sentence) => Encode(Say(sentence));
    /// <summary>A sentence of the report itself, for plain text.</summary>
    public string Text(Phrase sentence) => Plain(Say(sentence));

    /// <summary>The same for a text that came from a check or a list.</summary>
    public string Page(string english) => Encode(Say(english));
    public string Plainly(string english) => Plain(Say(english));

    /// <summary>What was said already, for plain text and for finding what somebody typed.</summary>
    public static string Plain(string said) => said is null ? "" : said.AsSpan().IndexOfAny(LeftToRight, RightToLeft, WordEnd) < 0 ? said
        : string.Concat(said.Where(letter => letter is not (LeftToRight or RightToLeft or WordEnd)));

    /// <summary>What was said already, for a page. A name or a command gets a tag that keeps its direction, instead of the marks.</summary>
    public static string Encode(string? said)
    {
        if (said is null || !said.Contains(LeftToRight, StringComparison.Ordinal)) return WebUtility.HtmlEncode(said is null ? "" : Plain(said));
        var page = new StringBuilder();
        bool inside = false;
        int start = 0;
        for (int at = 0; at <= said.Length; at++)
        {
            if (at < said.Length && said[at] != LeftToRight) continue;
            page.Append(WebUtility.HtmlEncode(Plain(said[start..at])));
            start = at + 1;
            if (at == said.Length) break;
            // The one behind a bracket stands alone. A browser puts the bracket right by itself.
            if (!inside && at > 0 && said[at - 1] == ')') continue;
            inside = !inside;
            page.Append(inside ? "<bdi dir=\"ltr\">" : "</bdi>");
        }
        return page.Append(inside ? "</bdi>" : "").ToString();
    }
}
