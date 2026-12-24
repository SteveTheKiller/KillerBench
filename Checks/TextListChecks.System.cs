using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

/// <summary>
/// What a Linux desktop shows for KillerBench before its window is there: the box that asks for the password (Helper.Linux/net.thekiller.killerbench.policy) and the
/// entry in the start menu (Linux/Package/KillerBench.desktop). The system picks the language, so both files have all of them.
/// In the translators' folders these texts are called policy.look.message or desktop.Comment.
/// </summary>
internal static partial class TextListChecks
{
    private static readonly string[] Permissions = ["look", "repair"], Asked = ["description", "message"], Listed = ["GenericName", "Comment", "Keywords"];
    private static readonly XNamespace Id = "net.thekiller.killerbench.";

    /// <summary>The languages by their file's name and by the system's, such as de-DE and de, or pt-BR and pt_BR.</summary>
    private static (string File, string System)[] Languages() =>
    [
        .. Enum.GetValues<KillerBench.Services.Locale>().Select(KillerBench.Services.LocaleManager.FileFor).OfType<string>().Order(StringComparer.Ordinal)
            .Select(file => (file, file is "pt-BR" or "zh-CN" or "zh-TW" ? file.Replace('-', '_') : file.Split('-')[0]))
    ];

    private static string PolicyFile() => Path.Combine(FindRoot(), "Helper.Linux", "net.thekiller.killerbench.policy");
    private static string MenuFile() => Path.Combine(FindRoot(), "Linux", "Package", "KillerBench.desktop");

    private static void TakeSystem(string from)
    {
        var said = new Dictionary<(string Language, string Name), string>();
        foreach (var (file, system) in Languages())
        {
            string folder = Path.Combine(from, file);
            if (!Directory.Exists(folder)) continue;
            foreach (string part in Directory.EnumerateFiles(folder, "*.json").Order(StringComparer.Ordinal))
            {
                using var json = JsonDocument.Parse(File.ReadAllBytes(part));
                foreach (var entry in json.RootElement.EnumerateObject().Where(entry => entry.Name.StartsWith("policy.", StringComparison.Ordinal) || entry.Name.StartsWith("desktop.", StringComparison.Ordinal)))
                    said[(system, entry.Name)] = entry.Value.GetString() ?? "";
            }
        }
        // Each text goes behind the English one, in the order of the languages. A language that nobody wrote anew keeps what it has.
        var lines = new List<string>();
        string action = "";
        var before = Policy();
        foreach (string line in File.ReadAllLines(PolicyFile()))
        {
            if (line.Contains(" xml:lang=\"", StringComparison.Ordinal)) continue;
            if (ActionLine().Match(line) is { Success: true } begins) action = begins.Groups[1].Value;
            lines.Add(line);
            if (EnglishLine().Match(line) is not { Success: true } english) continue;
            string kind = english.Groups[2].Value, name = "policy." + action + "." + kind;
            foreach (var (_, system) in Languages())
                if ((said.GetValueOrDefault((system, name)) ?? before.GetValueOrDefault((system, name))) is { } text)
                    lines.Add(english.Groups[1].Value + new XElement(kind, new XAttribute(XNamespace.Xml + "lang", system), text).ToString(SaveOptions.DisableFormatting));
        }
        Write(PolicyFile(), lines);

        var menu = Menu();
        lines.Clear();
        foreach (string line in File.ReadAllLines(MenuFile()))
        {
            if (TranslatedLine().IsMatch(line)) continue;
            lines.Add(line);
            string key = line.Split('=')[0], name = "desktop." + key;
            if (Listed.Contains(key, StringComparer.Ordinal))
                foreach (var (_, system) in Languages())
                    if ((said.GetValueOrDefault((system, name)) ?? menu.GetValueOrDefault((system, name))) is { } text) lines.Add(key + "[" + system + "]=" + text);
        }
        Write(MenuFile(), lines);

        static void Write(string file, List<string> lines)
        {
            string text = string.Join('\n', lines) + "\n";
            if (File.ReadAllText(file) != text) File.WriteAllText(file, text);
        }
    }

    private static void CompareSystem(List<string> problems)
    {
        var said = Policy().Concat(Menu()).ToDictionary(one => one.Key, one => one.Value);
        string[] names = [.. Permissions.SelectMany(permission => Asked.Select(kind => "policy." + permission + "." + kind)), .. Listed.Select(key => "desktop." + key)];
        foreach (string name in names)
        {
            string english = said.GetValueOrDefault(("", name)) ?? "";
            if (english.Length == 0) problems.Add("The English " + name + " isn't there.");
            foreach (var (_, system) in Languages().Where(language => language.File != "en-US"))
            {
                string text = said.GetValueOrDefault((system, name)) ?? "";
                if (text.Length == 0) problems.Add(name + " isn't there in " + system + ".");
                else if (text == english || text != text.Trim() || text.Any(c => c is '\u2013' or '\u2014' or '{' or '}' or '\n')) problems.Add(name + " isn't right in " + system + ": " + text);
                else if (name == "desktop.Keywords" && !Keywords().IsMatch(text)) problems.Add(name + " needs words with a ; behind each in " + system + ": " + text);
            }
        }
        foreach (var strange in said.Keys.Select(key => key.Item1).Distinct().Except(Languages().Select(language => language.System).Append(""), StringComparer.Ordinal)) problems.Add("KillerBench doesn't speak " + strange + ", and the system files do.");
    }

    /// <summary>The texts of the password box by language and name. English has no language there.</summary>
    private static Dictionary<(string, string), string> Policy() => XDocument.Load(PolicyFile()).Descendants("action").SelectMany(action => action.Elements().Where(one => Asked.Contains(one.Name.LocalName, StringComparer.Ordinal))
        .Select(one => (((string?)one.Attribute(XNamespace.Xml + "lang") ?? "", "policy." + ((string?)action.Attribute("id") ?? "").Replace(Id.NamespaceName, "", StringComparison.Ordinal) + "." + one.Name.LocalName), one.Value))).ToDictionary(one => one.Item1, one => one.Value);

    private static Dictionary<(string, string), string> Menu() => File.ReadAllLines(MenuFile()).Select(line => MenuLine().Match(line)).Where(line => line.Success && Listed.Contains(line.Groups[1].Value, StringComparer.Ordinal))
        .ToDictionary(line => (line.Groups[2].Value, "desktop." + line.Groups[1].Value), line => line.Groups[3].Value);

    [GeneratedRegex("<action id=\"net\\.thekiller\\.killerbench\\.([a-z]+)\">")]
    private static partial Regex ActionLine();
    [GeneratedRegex("^(\\s*)<(description|message)>")]
    private static partial Regex EnglishLine();
    [GeneratedRegex(@"^[A-Za-z]+\[")]
    private static partial Regex TranslatedLine();
    [GeneratedRegex(@"^([A-Za-z]+)(?:\[([^\]]+)\])?=(.*)$")]
    private static partial Regex MenuLine();
    [GeneratedRegex("^(?:[^; ][^;]*;)+$")]
    private static partial Regex Keywords();
}
