using System.Text.RegularExpressions;

namespace KillerBench.Engine.Security;

public enum PrivacyUndoState
{
    /// <summary>KillerBench has no change of this setting on record, or the newest one was already taken back.</summary>
    Nothing,
    Ready,
    /// <summary>Somebody or something changed the setting again, and that later value stays.</summary>
    ChangedSince,
    /// <summary>A policy or a rule for the whole computer decides now.</summary>
    Managed,
    /// <summary>A change was interrupted and has to be looked at first.</summary>
    Unfinished,
    /// <summary>The setting or its record can't be read, so nobody can say whether it's safe.</summary>
    Unreadable
}

/// <summary>Whether the newest recorded change of one privacy setting can be taken back. It is only for showing: the undo itself checks everything again.</summary>
/// <param name="RequestedEnabled">What the change turned the setting to.</param>
/// <param name="Before">What was there before the change, or null when nothing was set.</param>
public sealed partial record PrivacyUndoOffer(PrivacyUndoState State, string? JournalPath = null, bool RequestedEnabled = false,
    bool? Before = null, DateTime ChangedUtc = default)
{
    /// <summary>What an offer needs from a record: whether it proves its change, and whether that is enough to take it back.</summary>
    internal sealed record Entry(bool Verified, bool Usable, bool RequestedEnabled, bool? Before);

    [GeneratedRegex("^-(undo-)?[0-9a-f]{32}\\.json$")]
    private static partial Regex RecordEnding();

    internal static async Task<PrivacyUndoOffer> FindAsync(string journalFolder, string key, Func<string, Task<Entry>> read, Func<Entry, Task<PrivacyUndoState>> inspect)
    {
        string root = Path.GetFullPath(journalFolder);
        try
        {
            if (!Directory.Exists(root)) return new(PrivacyUndoState.Nothing);
            var records = new DirectoryInfo(root).EnumerateFiles(key + "-*.json").Where(file => RecordEnding().IsMatch(file.Name[key.Length..]))
                .OrderByDescending(file => file.LastWriteTimeUtc);
            foreach (var file in records)
            {
                var entry = await read(file.FullName).ConfigureAwait(false);
                // An attempt that changed nothing is on record too. One that wasn't proven left its pending record behind.
                if (!entry.Verified) continue;
                if (file.Name.StartsWith(key + "-undo-", StringComparison.Ordinal)) return new(PrivacyUndoState.Nothing);
                if (!entry.Usable) return new(PrivacyUndoState.Unreadable);
                var offer = new PrivacyUndoOffer(PrivacyUndoState.Ready, file.FullName, entry.RequestedEnabled, entry.Before, file.LastWriteTimeUtc);
                return File.Exists(Path.Combine(root, key + ".pending.json")) ? offer with { State = PrivacyUndoState.Unfinished }
                    : offer with { State = await inspect(entry).ConfigureAwait(false) };
            }
            return new(PrivacyUndoState.Nothing);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException or TimeoutException or System.Security.SecurityException)
        { return new(PrivacyUndoState.Unreadable); }
    }
}
