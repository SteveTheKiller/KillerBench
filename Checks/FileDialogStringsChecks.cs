using System.IO;
using System.Text.RegularExpressions;

// Every string the family file dialog names a control with exists in every language, so a screen
// reader never announces an empty name or a raw resource key.
internal static class FileDialogStringsChecks
{
    public static void Run()
    {
        string dialog = File.ReadAllText(CheckSource.Find("Controls/FileDialog.xaml"));
        var keys = Regex.Matches(dialog, @"\{DynamicResource (Str_[A-Za-z0-9_]+)\}")
            .Select(match => match.Groups[1].Value).Distinct().ToArray();
        foreach (string required in new[] { "Str_FD_Location", "Str_FD_Sort", "Str_FD_Files" })
            if (!keys.Contains(required))
                throw new InvalidDataException("The file dialog does not name a control with " + required + ".");

        string strings = Path.GetDirectoryName(CheckSource.Find("Strings/en-US.xaml"))!;
        var files = Directory.GetFiles(strings, "*.xaml");
        var missing = new List<string>();
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string key in keys)
                if (!text.Contains("x:Key=\"" + key + "\""))
                    missing.Add(Path.GetFileName(file) + " " + key);
        }
        if (missing.Count > 0)
            throw new InvalidDataException("File dialog strings missing: " + string.Join(", ", missing));
        Console.WriteLine($"PASS: the file dialog's {keys.Length} strings are in all {files.Length} languages.");
    }
}
