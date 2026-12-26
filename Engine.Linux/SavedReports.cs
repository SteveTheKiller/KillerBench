using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KillerBench.Engine.Linux;

/// <summary>A finished run as it is kept on the disk. It says how things were then, never how they are now.</summary>
/// <param name="Key">The page it belongs to, such as one area or one problem.</param>
/// <param name="Title">In English, as in the raw output.</param>
public sealed record SavedReport(string Key, string Title, ScanResult Scan)
{
    public const int Newest = 1;
    public int Format { get; init; } = Newest;
    /// <summary>The problem that was looked into, when it was one.</summary>
    public string? Problem { get; init; }
    /// <summary>The checks it was to run.</summary>
    public IReadOnlyList<string> Plan { get; init; } = [];
    public bool Stopped { get; init; }
    /// <summary>How the sentences are made, each one as PhraseJson, so another language can say them after a restart.</summary>
    public IReadOnlyList<string> Phrases { get; init; } = [];
}

/// <summary>The finished runs of one person, each in a file that only they can read. The oldest ones make room for new ones.</summary>
public sealed class SavedReports(string folder)
{
    public const int Most = 50;
    private const string Start = "report-", End = ".json";
    private const long Largest = 8 * 1024 * 1024;

    public static string FolderOf(ILinuxSystem system)
    {
        ArgumentNullException.ThrowIfNull(system);
        return system.Home + "/.local/share/KillerBench/Reports";
    }

    public void Save(SavedReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        const UnixFileMode Own = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(folder);
        else Directory.CreateDirectory(folder, Own | UnixFileMode.UserExecute);
        // The time comes first in the name, so the names sort by age and a changed file date moves nothing.
        string path = Path.Combine(folder, Start + report.Scan.StartedUtc.UtcDateTime.ToString("yyyyMMdd'T'HHmmssfff", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N")[..8] + End);
        string beside = path + ".part";
        string[] phrases = [.. Texts(report).OfType<string>().Distinct(StringComparer.Ordinal).Select(Phrase.From).Where(phrase => phrase.Varies).Select(PhraseJson.Write)];
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = Own;
            using (var file = new FileStream(beside, options)) JsonSerializer.Serialize(file, report with { Phrases = phrases }, SavedReportJson.Default.SavedReport);
            File.Move(beside, path);
        }
        catch
        {
            try { File.Delete(beside); } catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
            throw;
        }
        foreach (string old in Files().Skip(Most)) File.Delete(old);
    }

    /// <summary>All that can be read, the newest first. A file that is damaged or from a later version is left out and stays where it is.</summary>
    public IReadOnlyList<SavedReport> Read()
    {
        try { return [.. Files().Take(Most).Select(One).OfType<SavedReport>()]; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return []; }
    }

    private string[] Files() => Directory.Exists(folder)
        ? [.. Directory.GetFiles(folder, Start + "*" + End).OrderByDescending(Path.GetFileName, StringComparer.Ordinal)] : [];

    private static SavedReport? One(string path)
    {
        try
        {
            using var file = File.OpenRead(path);
            if (file.Length > Largest) return null;
            if (JsonSerializer.Deserialize(file, SavedReportJson.Default.SavedReport) is not { Format: SavedReport.Newest } report) return null;
            if (report.Scan.Checks.Any(check => check is null || !Enum.IsDefined(check.Status) || check.Items.Any(item => item is null))) return null;
            foreach (string phrase in report.Phrases) PhraseJson.Read(phrase)?.Remember();
            return report;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    private static IEnumerable<string?> Texts(SavedReport report) =>
        [report.Title, .. report.Scan.Checks.SelectMany(check => (IEnumerable<string?>)[check.Title, check.Detail, check.Next, .. check.Items.SelectMany(item => (string?[])[item.Label, item.Detail])])];
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(SavedReport))]
internal sealed partial class SavedReportJson : JsonSerializerContext;
