using System.Globalization;
using System.IO;
using System.Xml.Linq;
using KillerBench.Services;

// A language is a Strings\<code>.xaml file plus the places that have to know about it: the loader,
// the culture it formats with, the first-run pick from the Windows display language, the language
// menu and the installer. These read the real Strings folder, so a new file fails here until every
// one of them has it. Opens no window.
internal static class LocaleWiringChecks
{
    internal static void Run()
    {
        string root = FindRoot();
        string[] shipped = [.. Directory.GetFiles(Path.Combine(root, "Strings"), "*.xaml")
            .Select(file => Path.GetFileNameWithoutExtension(file)!).OrderBy(name => name, StringComparer.Ordinal)];
        var locales = Enum.GetValues<Locale>();
        Require(locales.Length == shipped.Length, "Every Strings file has one Locale, and every Locale one file");
        foreach (string code in shipped.Where(code => code != "en-US"))
        {
            var locale = locales.SingleOrDefault(item => LocaleManager.FileFor(item) == code);
            Require(locale != Locale.EnUS, code + " loads its own Strings file");
            var culture = LocaleManager.CultureFor(locale);
            Require(culture.Name == code || culture.Name.StartsWith(code + "-", StringComparison.Ordinal), code + " formats with its own culture");
            Require(LocaleManager.LocaleForCulture(culture) == locale, code + " is picked on a first start in that Windows language");
        }

        // A text the window asks for and nobody has shows nothing at all, without an error.
        var texts = XDocument.Load(Path.Combine(root, "Strings", "en-US.xaml")).Root!.Elements().SelectMany(text => text.Attributes()).Select(name => name.Value).ToHashSet(StringComparer.Ordinal);
        foreach (string file in new[] { "Shell", "Controls", "Themes" }.SelectMany(folder => Directory.GetFiles(Path.Combine(root, folder), "*.xaml", SearchOption.AllDirectories)))
            foreach (System.Text.RegularExpressions.Match used in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(file), @"\{DynamicResource (Str_\w+)\}"))
                Require(texts.Contains(used.Groups[1].Value), used.Groups[1].Value + " in " + Path.GetFileName(file) + " is a text that exists");

        string menu = File.ReadAllText(Path.Combine(root, "Shell", "FamilyMenus.cs"));
        foreach (string code in shipped)
            Require(menu.Contains("\"" + code + "\"),", StringComparison.Ordinal), code + " is in the language menu");

        var installer = XDocument.Load(Path.Combine(root, "Packaging", "KillerLauncher", "Strings.xml"));
        var installerLocales = installer.Root!.Elements("locale").Select(element => (string?)element.Attribute("name")).ToHashSet(StringComparer.Ordinal);
        foreach (string code in shipped)
            Require(installerLocales.Contains(code), code + " has installer strings");

        // Arabic, Hebrew, Persian and Urdu ship and turn the interface around; the rest stay left to right.
        string[] rightToLeft = ["ar", "fa-IR", "he-IL", "ur-PK"];
        foreach (string code in rightToLeft)
            Require(shipped.Contains(code), code + " ships a Strings file");
        foreach (var locale in locales)
        {
            string code = LocaleManager.FileFor(locale) ?? "en-US";
            var expected = rightToLeft.Contains(code) ? System.Windows.FlowDirection.RightToLeft : System.Windows.FlowDirection.LeftToRight;
            Require(LayoutDirection.For(LocaleManager.CultureFor(locale)) == expected, code + " reads " + expected);
        }
        Require(UiFontStack.For("ko-KR") == "./Fonts/#Killer Sans UI, Segoe UI, Malgun Gothic, Microsoft JhengHei UI, Nirmala UI", "Korean draws in Malgun Gothic");
        Require(UiFontStack.For("sv-SE") == UiFontStack.For("en-US"), "Swedish keeps the Latin stack");
        Console.WriteLine("PASS: " + shipped.Length + " locales wired through the loader, culture, first-run pick, language menu and installer strings; Korean falls back to Malgun Gothic.");
    }

    private static string FindRoot()
    {
        foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            for (var directory = new DirectoryInfo(start); directory is not null; directory = directory.Parent)
                if (File.Exists(Path.Combine(directory.FullName, "KillerBench.csproj"))) return directory.FullName;
        throw new DirectoryNotFoundException("Run locale wiring checks from the KillerBench checkout or its build output.");
    }

    private static void Require(bool condition, string message)
    { if (!condition) throw new InvalidOperationException(message); }
}
