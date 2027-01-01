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

        // Sepulchre changes its window and its accent with the color, and is teal as it always was when nobody says one.
        Require(Look(report("Sepulchre", null)) == "theme-sepulchre sepulchre-teal", "Sepulchre is teal when nobody says a color");
        Require(Look(report("Sepulchre", "Yellow")) == "theme-sepulchre sepulchre-yellow", "A report in Sepulchre has the color the window has");
        const string shared = ";--surface:#454039;--pane:#3a352f;--accent:{1};--text:#f4f4f0;--muted:#d7d7cf;--border:#4d3d2b", window = "--bg:linear-gradient(90deg,#25282b,{0})";
        foreach (var (color, to, accent) in new[] { ("teal", "#2c5458", "#4faaa8"), ("red", "#713a39", "#ec7c7a"), ("yellow", "#5f4900", "#e2c200"), ("magenta", "#683c56", "#de7db7") })
            Require(Style(page, color, "sepulchre") == string.Format(CultureInfo.InvariantCulture, window + shared, to, accent), $"Sepulchre in {color} has the app's own colors");

        string list = Regex.Match(page, @"var T=(\[.*?\]);var A=").Groups[1].Value;
        string order = string.Join(" ", Regex.Matches(list, @"\[['""]([a-z0-9]+)['""],").Select(one => one.Groups[1].Value));
        Require(order == "dark light black se98 trashpolka exposure bruised mourning sepulchre ectoplasm decay malaise delirium", "A report lists the themes in the order of the theme menu, and not as " + order);
    }

    private static string Look(string html) => Regex.Match(html, "<html[^>]* class='([^']*)'").Groups[1].Value;
    private static string Style(string html, string color, string theme = "bruised") => Regex.Match(html, Regex.Escape($"html.theme-{theme}.{theme}-{color}") + @"\{([^}]*)\}").Groups[1].Value;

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
