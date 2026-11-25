namespace KillerBench.Engine.Windows.Primitives;

/// <summary>
/// Pins journal folders beneath a known-folder anchor with handles that block rename and delete,
/// and refuses any redirection between the anchor and the folder. Folders outside the anchor are not guarded.
/// </summary>
public sealed class WindowsJournalDirectoryGuard(string anchor) : IJournalDirectoryGuard
{
    public WindowsJournalDirectoryGuard()
        : this(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)) { }

    public IDisposable? Pin(string directory)
    {
        if (string.IsNullOrWhiteSpace(anchor)) return null;
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(anchor));
        string target = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        if (!target.Equals(root, StringComparison.OrdinalIgnoreCase) &&
            !target.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return null;
        var scope = MaintenanceDirectoryScope.Open(root, target);
        if (scope.Exists) return scope;
        scope.Dispose();
        throw new DirectoryNotFoundException("The journal folder does not exist.");
    }
}
