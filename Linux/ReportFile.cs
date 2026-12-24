using System.IO;

namespace KillerBench;

/// <summary>Saves a report. The file is written beside its place first, so a full disk never leaves half a report under the name that was picked.</summary>
internal static class ReportFile
{
    internal static async Task SaveAsync(string path, string text)
    {
        string full = Path.GetFullPath(path);
        string beside = full + "." + Guid.NewGuid().ToString("N")[..8] + ".part";
        try
        {
            await File.WriteAllTextAsync(beside, text).ConfigureAwait(false);
            File.Move(beside, full, overwrite: true);
        }
        catch
        {
            try { File.Delete(beside); } catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
            throw;
        }
    }

    /// <summary>Why nothing was saved, about the folder somebody picked. The system's own sentence names the file beside it.</summary>
    internal static string Why(Exception error, string path) => (error, error.HResult) switch
    {
        (UnauthorizedAccessException, _) => About("Str_Export_NotAllowed", path),
        (IOException, NoSpace) => About("Str_Export_Full", path),
        (IOException, ReadOnlyDisk) => About("Str_Export_ReadOnly", path),
        _ => error.Message,
    };

    // Linux' own numbers, ENOSPC and EROFS. .NET hands them on as they are.
    private const int NoSpace = 28, ReadOnlyDisk = 30;

    private static string About(string text, string path) => Controls.LocalizedText.Format(text, Path.GetDirectoryName(Path.GetFullPath(path)) ?? path);
}
