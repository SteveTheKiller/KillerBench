using System.Globalization;
using System.Net;
using System.Text;

namespace KillerBench.Engine.Core.Checks;

/// <summary>A scan as one page that needs nothing from outside: no script, no font and no picture.</summary>
public static class ScanHtml
{
    private const string Style = """
        :root{--back:#1c1c1c;--pane:#3a3a3a;--line:#555;--text:#e0e0e0;--quiet:#a8a8a8;--accent:#e8962c;--bad:#ff8080;--good:#6fd08c;--open:#ffc861}
        @media (prefers-color-scheme:light),print{:root{--back:#fff;--pane:#f0f0f0;--line:#b0b0b0;--text:#1a1a1a;--quiet:#555;--accent:#1b5e20;--bad:#a31515;--good:#1b5e20;--open:#7a4a00}}
        *{box-sizing:border-box}
        body{margin:0;padding:24px;background:var(--back);color:var(--text);font:15px/1.5 "Segoe UI",Ubuntu,Cantarell,"Noto Sans",sans-serif}
        main{max-width:1000px;margin:auto}
        h1{margin:0;font:700 26px Consolas,"Ubuntu Mono","DejaVu Sans Mono",monospace}
        h1 b{color:var(--accent)}
        h2{margin:28px 0 8px;font-size:17px;color:var(--accent)}
        p{margin:6px 0}
        .quiet{color:var(--quiet)}
        table{width:100%;border-collapse:collapse;background:var(--pane)}
        th,td{padding:8px 12px;border:1px solid var(--line);text-align:left;vertical-align:top;overflow-wrap:anywhere}
        th{width:190px;font-weight:600}
        td.state{width:115px;font-weight:600}
        .problem{color:var(--bad)}.healthy{color:var(--good)}.incomplete{color:var(--open)}
        ul{margin:6px 0;padding-left:20px}
        """;

    public static string Write(ScanResult result, string version, ScanSubject? subject = null)
    {
        ArgumentNullException.ThrowIfNull(result);
        var page = new StringBuilder("<!DOCTYPE html>\n<html lang=\"en\">\n<head>\n<meta charset=\"utf-8\">\n<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">\n<title>KillerBench report</title>\n<style>\n")
            .Append(Style).Append("\n</style>\n</head>\n<body>\n<main>\n<h1>Killer<b>Bench</b></h1>\n<p>").Append(Text(result.System)).Append("<br>").Append(result.StartedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture))
            .Append("</p>\n");
        if (subject is not null) page.Append("<h2>").Append(Text(subject.Title)).Append("</h2>\n");
        page.Append("<p>").Append(Text(ScanText.Summary(result))).Append("</p>\n");
        if (subject?.Stopped == true) page.Append("<p class=\"incomplete\">").Append(Text(ScanText.CutOff)).Append("</p>\n");
        foreach (var area in result.Checks.GroupBy(check => check.Area))
        {
            page.Append("<h2>").Append(Text(area.Key)).Append("</h2>\n<table>\n");
            foreach (var check in area)
            {
                page.Append("<tr><th scope=\"row\">").Append(Text(check.Title)).Append("</th><td class=\"state ").Append(check.Status.ToString().ToLowerInvariant()).Append("\">").Append(Text(ScanText.Name(check.Status))).Append("</td><td>").Append(Text(check.Detail));
                // A page has room for all of them.
                if (check.Items.Any(item => item.Detail is not null))
                    page.Append("<ul>").AppendJoin("", check.Items.Select(item => "<li>" + Text(item.Label + (item.Detail is null ? "" : ": " + item.Detail)) + "</li>")).Append("</ul>");
                if (check.Next is not null) page.Append("<p>Next: ").Append(Text(check.Next)).Append("</p>");
                page.Append("</td></tr>\n");
            }
            page.Append("</table>\n");
        }
        if (subject?.Advice is { } advice) page.Append("<p>Next: ").Append(Text(advice)).Append("</p>\n");
        return page.Append("<p class=\"quiet\">Made on this computer by KillerBench ").Append(Text(version)).Append(subject?.Changed == true ? ". Nothing was sent." : ". Nothing was changed and nothing was sent.").Append("</p>\n</main>\n</body>\n</html>\n").ToString();
    }

    private static string Text(string text) => WebUtility.HtmlEncode(text);
}
