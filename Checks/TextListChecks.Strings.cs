using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>
/// The window's own texts in Strings, which have a name such as Str_Sys_Move and stand in one XAML file for each language. With KILLERBENCH_TAKE_TEXTS set to a folder,
/// what the translators wrote for them goes into those files too. In the folder en-US stands the English that changes, and an empty one there takes the text away. Only the named lines change, and a new one goes
/// where the English file has it. How the file ends its lines and how it begins stays as it is.
/// </summary>
internal static partial class TextListChecks
{
    [GeneratedRegex("^(\\s*<sys:String x:Key=\"([^\"]+)\"[^>]*>)([^<]*)(</sys:String>)\\s*$")]
    private static partial Regex StringLine();
    [GeneratedRegex(@"\{\d+[^{}]*\}")]
    private static partial Regex Place();

    private static void TakeStrings(string from, string root)
    {
        string english = Path.Combine(root, "en-US.xaml");
        if (Directory.Exists(Path.Combine(from, "en-US"))) TakeStrings(Path.Combine(from, "en-US"), english, null);
        string[] order = [.. Lines(english).Select(Key).OfType<string>()];
        var places = Lines(english).Where(line => Key(line) is not null).ToDictionary(line => Key(line) ?? "", line => Places(StringLine().Match(line).Groups[3].Value), StringComparer.Ordinal);
        foreach (string file in Directory.EnumerateFiles(root, "*.xaml").Where(file => file != english))
        {
            string folder = Path.Combine(from, Path.GetFileNameWithoutExtension(file));
            if (Directory.Exists(folder)) TakeStrings(folder, file, order, places);
        }
    }

    private static void TakeStrings(string from, string file, string[]? order, Dictionary<string, string>? places = null)
    {
        var said = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string part in Directory.EnumerateFiles(from, "*.json").Order(StringComparer.Ordinal))
        {
            using var json = JsonDocument.Parse(File.ReadAllBytes(part));
            foreach (var entry in json.RootElement.EnumerateObject().Where(entry => entry.Name.StartsWith("Str_", StringComparison.Ordinal))) said[entry.Name] = entry.Value.GetString() ?? "";
        }
        if (said.Count == 0) return;
        byte[] bytes = File.ReadAllBytes(file);
        bool marked = bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble);
        string before = File.ReadAllText(file), end = before.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = Lines(file).ToList();
        // A text that English doesn't have anymore goes from every language.
        lines.RemoveAll(line => Key(line) is { } key && (order is null ? said.TryGetValue(key, out string? text) && text.Length == 0 : !order.Contains(key)));
        foreach (var (key, text) in said.Where(entry => order is not null || entry.Value.Length > 0))
        {
            if (text.Length == 0 || text.Contains('\n', StringComparison.Ordinal)) throw new InvalidOperationException(file + ": " + key + " is empty or has a line break.");
            if (places is not null && (!places.TryGetValue(key, out string? wanted) || wanted != Places(text))) throw new InvalidOperationException(file + ": " + key + " isn't an English text, or has other places: " + text);
            string escaped = text.Replace("&", "&amp;", StringComparison.Ordinal).Replace("<", "&lt;", StringComparison.Ordinal).Replace(">", "&gt;", StringComparison.Ordinal);
            int at = lines.FindIndex(line => Key(line) == key);
            if (at >= 0) { lines[at] = StringLine().Replace(lines[at], match => match.Groups[1].Value + escaped + match.Groups[4].Value); continue; }
            // Behind the one that stands before it in English, or the nearest one before that.
            if (order is null) throw new InvalidOperationException("English has no " + key + ". A new text gets its place by hand.");
            int own = Array.IndexOf(order, key);
            int behind = Enumerable.Range(1, own).Select(back => lines.FindIndex(line => Key(line) == order[own - back])).FirstOrDefault(line => line >= 0, -1);
            if (behind < 0) throw new InvalidOperationException(file + " has no place for " + key + ".");
            lines.Insert(behind + 1, "  <sys:String x:Key=\"" + key + "\">" + escaped + "</sys:String>");
        }
        string after = string.Join(end, lines);
        if (after != before) File.WriteAllText(file, after, new UTF8Encoding(marked));
    }

    private static string[] Lines(string file) => File.ReadAllText(file).Split(["\r\n", "\n"], StringSplitOptions.None);
    private static string? Key(string line) => StringLine().Match(line) is { Success: true } match ? match.Groups[2].Value : null;
    private static string Places(string text) => string.Join(' ', Place().Matches(text).Select(place => place.Value).Order(StringComparer.Ordinal));
}
