using System.Globalization;
using System.Text.Json;

namespace KillerBench.Engine.Linux;

/// <summary>The extensions in the browsers of one person: their names and nothing else. Settings, history and passwords stay closed.</summary>
internal static class BrowserExtensions
{
    private const int NamesOfABrowser = 30;

    // Where each browser keeps its profiles below the home folder, also when it came as a snap or from Flatpak.
    private static readonly (string Browser, Func<ILinuxSystem, string, IEnumerable<string>> Read, string[] Places)[] Browsers =
    [
        ("Firefox", InFirefox, [".mozilla/firefox", ".config/mozilla/firefox", "snap/firefox/common/.mozilla/firefox", ".var/app/org.mozilla.firefox/.mozilla/firefox", ".var/app/org.mozilla.firefox/config/mozilla/firefox"]),
        ("Chrome", InChromium, [".config/google-chrome", ".var/app/com.google.Chrome/config/google-chrome"]),
        ("Chromium", InChromium, [".config/chromium", "snap/chromium/common/chromium", ".var/app/org.chromium.Chromium/config/chromium"]),
        ("Edge", InChromium, [".config/microsoft-edge", ".var/app/com.microsoft.Edge/config/microsoft-edge"]),
        ("Brave", InChromium, [".config/BraveSoftware/Brave-Browser", "snap/brave/current/.config/BraveSoftware/Brave-Browser", ".var/app/com.brave.Browser/config/BraveSoftware/Brave-Browser"]),
        ("Vivaldi", InChromium, [".config/vivaldi", ".var/app/com.vivaldi.Vivaldi/config/vivaldi"])
    ];

    internal static Task<PrimitiveResult> LookAsync(ILinuxSystem system, CancellationToken token)
    {
        if (system.IsRoot) throw new IncompleteException($"This looks at the browsers of one person. Run this check from their account, without sudo.");
        var found = new Evidence();
        var browsers = new List<Phrase>();
        var said = new List<Phrase>();
        foreach (var (browser, read, places) in Browsers)
        {
            var names = new List<string>();
            bool here = false;
            foreach (string profile in places.SelectMany(place => Profiles(system, found, system.Home + "/" + place)))
            {
                token.ThrowIfCancellationRequested();
                found.Read(() =>
                {
                    foreach (string name in read(system, profile)) if (!names.Contains(name, StringComparer.Ordinal)) names.Add(name);
                });
                here = true;
            }
            if (here) browsers.Add(Exact(browser));
            if (names.Count == 0) continue;
            foreach (string name in names) found.Found(name, $"{Exact(name)} ({Exact(browser)})");
            said.Add($"Extensions in {Exact(browser)}: {Evidence.Some([.. names.Select(name => (Phrase)Exact(name))], NamesOfABrowser)}.");
        }
        if (browsers.Count == 0 && !found.Lacks) return Task.FromResult(Evidence.Absent($"No browser that KillerBench knows is set up for this account."));
        return Task.FromResult(found.Listing($"No extension is installed in {List(browsers)}.", () => said.Aggregate((one, more) => Sentences(one, more)), $"Remove what you don't know or need in the browser's own list of extensions."));
    }

    private static IReadOnlyList<string> Profiles(ILinuxSystem system, Evidence found, string folder)
    {
        string[] profiles = [];
        // Both kinds have other things beside their profiles, and those have neither of the two.
        found.Read(() => profiles = [.. system.List(folder).Select(name => folder + "/" + name).Where(profile => system.Exists(profile + "/extensions.json") || system.Exists(profile + "/Extensions") || system.Exists(profile + "/Preferences"))]);
        return profiles;
    }

    private static IEnumerable<string> InFirefox(ILinuxSystem system, string profile)
    {
        string path = profile + "/extensions.json";
        if (!system.Exists(path)) yield break;
        using var file = JsonDocument.Parse(system.ReadText(path));
        foreach (var addon in file.RootElement.GetProperty("addons").EnumerateArray())
        {
            // What comes with Firefox has other places, and themes and dictionaries do nothing.
            if (Word(addon, "type") != "extension" || Word(addon, "location") is not { } place || !place.StartsWith("app-profile", StringComparison.Ordinal) && !place.StartsWith("app-global", StringComparison.Ordinal) && !place.StartsWith("app-system-share", StringComparison.Ordinal)) continue;
            yield return (addon.TryGetProperty("defaultLocale", out var words) && words.ValueKind == JsonValueKind.Object ? Word(words, "name") : null) ?? Word(addon, "id") ?? throw new FormatException("addons");
        }
    }

    private static IEnumerable<string> InChromium(ILinuxSystem system, string profile)
    {
        foreach (string key in system.List(profile + "/Extensions").Where(name => name.Length == 32 && name.All(letter => letter is >= 'a' and <= 'p')))
        {
            string folder = profile + "/Extensions/" + key;
            // An update puts the new version beside the old one, which goes away later.
            if (system.List(folder).Where(version => system.Exists(folder + "/" + version + "/manifest.json")).MaxBy(Order, StringComparer.Ordinal) is not { } newest) continue;
            yield return Name(system, folder + "/" + newest) ?? key;
        }
    }

    // 1.10_0 comes after 1.9_0.
    private static string Order(string version) => string.Join('.', version.Split('.', '_').Select(part => part.PadLeft(12, '0')));

    private static string? Name(ILinuxSystem system, string folder)
    {
        using var about = Read(folder + "/manifest.json");
        string? name = Word(about.RootElement, "name");
        if (name is null || !name.StartsWith("__MSG_", StringComparison.Ordinal) || !name.EndsWith("__", StringComparison.Ordinal) || name.Length <= 8) return name;
        // The name stands in the words of its own language, and there upper and lower case are the same.
        string words = folder + "/_locales/" + Word(about.RootElement, "default_locale") + "/messages.json";
        if (!system.Exists(words)) return null;
        using var texts = Read(words);
        return texts.RootElement.EnumerateObject().Where(text => text.Name.Equals(name[6..^2], StringComparison.OrdinalIgnoreCase)).Select(text => Word(text.Value, "message")).FirstOrDefault();

        // Browsers let these files have comments.
        JsonDocument Read(string path) => JsonDocument.Parse(system.ReadText(path).TrimStart('\uFEFF'), new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
    }

    private static string? Word(JsonElement of, string name) =>
        of.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { } word && !string.IsNullOrWhiteSpace(word) ? Short(word.Trim()) : null;

    private static string Short(string name) => name.Length > 80 ? new StringInfo(name).SubstringByTextElements(0, Math.Min(80, new StringInfo(name).LengthInTextElements)) : name;
}
