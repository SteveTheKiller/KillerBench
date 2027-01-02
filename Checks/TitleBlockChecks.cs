using System.IO;
using System.Text.RegularExpressions;
using System.Xml.Linq;

// KillerPDF 1.9.7's title block on its 29px bar: logo margin 4,0 with a 3px logo shift, file name
// margin 16,3 and a 1px drop. The logo row takes TitleLogoMargin and TitleLogoTransform, the wordmark
// keeps KillerPDF's 5px lift, and every theme but 98SE draws the 29px bar. The About body sits 8px
// from the card's sides and foot, and the What's new notes 4px in, the family gutter. Source-level;
// opens no window.
internal static class TitleBlockChecks
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    internal static void Run()
    {
        string manager = File.ReadAllText(CheckSource.Find("Services/ThemeManager.cs"));
        foreach (string line in new[]
        {
            "SetIfAbsent(\"TitleBarHeight\", 29.0);",
            "? combined[\"TitleBarPadding\"] : new Thickness(4, 0, 0, 0));",
            "new TranslateTransform(0, captionLogo ? 0 : 3);",
            "new TranslateTransform(0, flatTitle ? 0 : 3);",
            "SetIfAbsent(\"FileNameMargin\", new Thickness(flatTitle ? 16 : 8, flatTitle ? 0 : 3, 12, 0));",
        })
            if (!manager.Contains(line)) throw new InvalidDataException("ThemeManager.cs is missing: " + line);

        var window = XDocument.Load(CheckSource.Find("Shell/MainWindow.xaml"));
        var logo = window.Descendants().Single(e => (string?)e.Attribute(X + "Name") == "LogoBar");
        // The icon and the name in one piece stand around the row of icon and letters, which 98SE and contrast themes show.
        foreach (string row in new[] { "LogoBar", "WhatsNewLogo" })
        {
            var plain = window.Descendants().Single(e => (string?)e.Attribute(X + "Name") == row);
            if (plain.Parent is not { Name.LocalName: "AppMark" } mark || !plain.Attributes().Any(a => a.Name.LocalName == "AppMark.Plain" && a.Value == "True"))
                throw new InvalidDataException(row + " is not the plain row of an AppMark.");
            if ((string?)mark.Attribute("Margin") != "{DynamicResource TitleLogoMargin}" || plain.Attribute("Margin") is not null
                || (string?)plain.Attribute("RenderTransform") != "{DynamicResource TitleLogoTransform}")
                throw new InvalidDataException(row + " does not take TitleLogoMargin on its AppMark and TitleLogoTransform on itself.");
        }
        var lift = logo.Descendants().First(e => e.Name.LocalName == "TranslateTransform");
        if ((string?)lift.Attribute("Y") != "-5") throw new InvalidDataException("The wordmark lift is not KillerPDF's -5.");
        var bar = window.Descendants().Single(e => (string?)e.Attribute(X + "Name") == "CaptionBar");
        if ((string?)bar.Attribute("Height") != "{DynamicResource TitleBarHeight}")
            throw new InvalidDataException("CaptionBar does not take TitleBarHeight.");

        string markup = File.ReadAllText(CheckSource.Find("Shell/MainWindow.xaml"));
        foreach (string margin in new[] { "<StackPanel Margin=\"8,10,8,18\">", "<Grid x:Name=\"WhatsNewNotes\" Grid.Row=\"1\" Margin=\"4,0,4,4\">" })
            if (!markup.Contains(margin)) throw new InvalidDataException("MainWindow.xaml is missing the 4px gutter: " + margin);

        string themes = Path.GetDirectoryName(CheckSource.Find("Themes/Black.xaml"))!;
        foreach (string theme in Directory.GetFiles(themes, "*.xaml"))
        {
            var height = Regex.Match(File.ReadAllText(theme), "x:Key=\"TitleBarHeight\"[^>]*>([0-9.]+)<");
            if (height.Success && Path.GetFileName(theme) != "98SE.xaml" && height.Groups[1].Value != "29")
                throw new InvalidDataException(Path.GetFileName(theme) + " sets TitleBarHeight " + height.Groups[1].Value);
        }
        Console.WriteLine("PASS: the title block is KillerPDF's on its 29px bar.");
    }
}
