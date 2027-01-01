using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

/// <summary>Bruised is one theme in eight colors in an exported report too, and the names of the three themes it replaces still give their color.</summary>
internal static class BruisedReportChecks
{
    private static readonly string[] Colors = ["red", "orange", "yellow", "green", "teal", "blue", "purple", "magenta"];

    internal static void Run(Func<string, string?, string> report)
    {
        foreach (var (old, color) in new[] { ("Blood", "red"), ("Greed", "green"), ("Cyanotic", "blue") })
        {
            Require(Look(report(old, null)) == "theme-bruised bruised-" + color, $"A report asked for in {old} is Bruised in {color}");
            Require(Look(report(old, "Purple")) == "theme-bruised bruised-" + color, $"The name {old} says its color by itself");
            Require(!report("Dark", null).Contains(old, StringComparison.Ordinal), $"{old} can't be picked in a report anymore");
        }
        Require(Look(report("Bruised", null)) == "theme-bruised bruised-red", "Bruised is red when nobody says a color");
        string page = report("Bruised", "Teal");
        Require(Look(page) == "theme-bruised bruised-teal", "A report has the color the window has");
        // The colors of the three themes before they became one. People keep exactly what they had.
        Require(Style(page, "red") == "--bg:#240c0d;--surface:#2c1012;--pane:#4c2328;--accent:#e8485a;--text:#fffde8;--muted:#f8c99e;--border:#723838", "Red is what Blood was");
        Require(Style(page, "green") == "--bg:#002115;--surface:#002e1c;--pane:#00462d;--accent:#3fbf6f;--text:#fffde8;--muted:#e0d49a;--border:#1a6444", "Green is what Greed was");
        Require(Style(page, "blue") == "--bg:#001a28;--surface:#00263a;--pane:#003a5a;--accent:#3aa0d8;--text:#fffde8;--muted:#e0d49a;--border:#2c5a86", "Blue is what Cyanotic was");
        foreach (string color in Colors) Require(Style(page, color) == InTheApp(color), $"A report in {color} has the app's own colors");
    }

    private static string Look(string html) => Regex.Match(html, "<html[^>]* class='([^']*)'").Groups[1].Value;
    private static string Style(string html, string color) => Regex.Match(html, Regex.Escape("html.theme-bruised.bruised-" + color) + @"\{([^}]*)\}").Groups[1].Value;

    private static string InTheApp(string color)
    {
        string themes = Path.Combine(Directory.GetCurrentDirectory(), "Themes"), name = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(color);
        string own = File.ReadAllText(color == "red" ? Path.Combine(themes, "Bruised.xaml") : Path.Combine(themes, "Accents", "Bruised", name + ".xaml")), shared = File.ReadAllText(Path.Combine(themes, "Bruised.xaml"));
        string Of(string key)
        {
            string pattern = "x:Key=\"" + key + "\"[^>]*?Color=\"(#[0-9A-Fa-f]{6})\"";
            var found = Regex.Match(own, pattern);
            return (found.Success ? found : Regex.Match(shared, pattern)).Groups[1].Value.ToLowerInvariant();
        }
        return $"--bg:{Of("BackgroundBrush")};--surface:{Of("SurfaceBrush")};--pane:{Of("PaneBrush")};--accent:{Of("HeaderLineBrush")};--text:{Of("TextBrush")};--muted:{Of("MutedTextBrush")};--border:{Of("PaneBorderBrush")}";
    }

    private static void Require(bool so, string what) { if (!so) throw new Exception("Not so: " + what); }
}
