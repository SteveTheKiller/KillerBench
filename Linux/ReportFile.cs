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
}
