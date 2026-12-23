namespace KillerBench.Engine.Linux;

/// <summary>Reads .desktop files, which say what a desktop shows and starts.</summary>
internal static class DesktopEntry
{
    /// <summary>The values of the main section, without translations.</summary>
    public static IReadOnlyDictionary<string, string> Read(string text)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        bool main = false;
        foreach (string line in text.Split('\n', StringSplitOptions.TrimEntries))
        {
            if (line.StartsWith('[')) main = line == "[Desktop Entry]";
            else if (main && !line.StartsWith('#') && line.Split('=', 2) is [var name, var value]) values.TryAdd(name.TrimEnd(), value.TrimStart());
        }
        return values;
    }

    /// <summary>The program that an Exec line starts, looking past "env NAME=VALUE". Null when the line is empty.</summary>
    public static string? Program(string command)
    {
        var words = Words(command);
        int first = 0;
        if (words.Count > 0 && words[0] is "env" or "/usr/bin/env")
            for (first = 1; first < words.Count && (words[first].Contains('=') || words[first].StartsWith('-')); first++) { }
        return first < words.Count ? words[first] : null;
    }

    private static List<string> Words(string command)
    {
        var words = new List<string>();
        var word = new System.Text.StringBuilder();
        bool quoted = false, any = false;
        for (int i = 0; i < command.Length; i++)
        {
            char c = command[i];
            if (c == '\\' && i + 1 < command.Length) { word.Append(command[++i]); any = true; }
            else if (c == '"') { quoted = !quoted; any = true; }
            else if (c == ' ' && !quoted) { if (any) { words.Add(word.ToString()); word.Clear(); any = false; } }
            else { word.Append(c); any = true; }
        }
        if (any) words.Add(word.ToString());
        return words;
    }
}

/// <summary>Finds programs the way a desktop session does.</summary>
internal static class Programs
{
    public static bool Exists(ILinuxSystem system, string program) => program.StartsWith('/') ? system.Exists(program)
        : new[] { "/usr/bin", "/usr/local/bin", "/usr/sbin", "/bin", "/sbin", "/usr/local/sbin", "/usr/games", "/usr/local/games", "/snap/bin", "/var/lib/flatpak/exports/bin",
            system.Home + "/.local/bin", system.Home + "/bin", system.Home + "/.local/share/flatpak/exports/bin" }.Any(folder => system.Exists(folder + "/" + program));
}
