using System.IO;
using System.Xml.Linq;

// Arabic, Hebrew, Persian and Urdu turn the interface around (Services/LayoutDirection.cs), while
// what a technician types or reads as machine text keeps reading left to right, as File Explorer's
// address bar and a console do: paths, commands and their arguments, host names and ports, product
// and error codes, times and counts, raw logs, the repair command preview and the version. Reads the
// real XAML and startup source; opens no window.
internal static class RightToLeftPinChecks
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    // Shell\MainWindow.xaml elements that stay left to right in every language.
    private static readonly string[] Pinned =
    [
        "PathBox", "KnowledgeCode", "RepairPreview", "ActivityLog",
        "InstallerProductCode", "TimePeers", "ProfileBackupPath", "BitLockerVolume", "BitLockerBackupPath",
        "TaskDraftFolder", "TaskDraftExecutable", "TaskDraftArguments", "TaskDraftDirectory", "TaskDraftUser",
        "TaskDraftTime", "TaskDraftMinutes", "TaskDraftStartDate",
        "NetworkLookupHost", "NetworkTcpHost", "NetworkTcpPort", "FileReviewFolder", "ProposedComputerName",
        "ThemeStatus", "FooterCopyright",
    ];

    internal static void Run()
    {
        string root = FindRoot();
        Require(File.ReadAllText(Path.Combine(root, "App.xaml.cs")).Contains("Services.LayoutDirection.Install();", StringComparison.Ordinal),
            "Startup installs the language direction");
        var window = XDocument.Load(Path.Combine(root, "Shell", "MainWindow.xaml"));
        foreach (string name in Pinned)
        {
            var element = window.Descendants().SingleOrDefault(item => (string?)item.Attribute(X + "Name") == name);
            Require(element is not null, name + " exists in the main window");
            Require((string?)element!.Attribute("FlowDirection") == "LeftToRight", name + " stays left to right");
        }
        Require(File.ReadAllText(Path.Combine(root, "Shell", "FamilyMenus.cs")).Contains(
            "nameBlock.FlowDirection = LayoutDirection.For(new System.Globalization.CultureInfo(code));", StringComparison.Ordinal),
            "Each language name reads in its own direction");
        Console.WriteLine("PASS: startup turns windows with the language, " + Pinned.Length + " machine-text fields stay left to right, and language names read in their own direction.");
    }

    private static string FindRoot()
    {
        foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            for (var directory = new DirectoryInfo(start); directory is not null; directory = directory.Parent)
                if (File.Exists(Path.Combine(directory.FullName, "KillerBench.csproj"))) return directory.FullName;
        throw new DirectoryNotFoundException("Run right-to-left pin checks from the KillerBench checkout or its build output.");
    }

    private static void Require(bool condition, string message)
    { if (!condition) throw new InvalidOperationException(message); }
}
