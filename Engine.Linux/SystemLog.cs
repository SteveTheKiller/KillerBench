namespace KillerBench.Engine.Linux;

/// <summary>
/// The system log. An account outside the log groups can get an empty answer, no hint and exit code 0 from journalctl, which
/// looks exactly like "nothing happened". So the log counts as readable only when this account can open its file.
/// </summary>
internal static class SystemLog
{
    public static Phrase NoAccess => $"Reading the system log needs sudo, or an account in the systemd-journal group.";   // adm and wheel may read it on some systems only, not on openSUSE

    public static bool CanRead(ILinuxSystem system) => Folder(system) is { } folder && system.CanRead(folder + "/system.journal");

    /// <summary>Asks the whole system's log. Throws when this account sees only its own messages.</summary>
    public static Task<ToolText> ReadAsync(ILinuxSystem system, CancellationToken token, params string[] arguments)
    {
        if (Folder(system) is null) throw new IncompleteException($"This computer keeps no system log that KillerBench can read.");
        if (!CanRead(system)) throw new IncompleteException(NoAccess);
        return AskAsync(system, token, arguments);
    }

    /// <summary>Asks for messages that this account can always see, such as those of its own services.</summary>
    public static async Task<ToolText> AskAsync(ILinuxSystem system, CancellationToken token, params string[] arguments)
    {
        var answer = await system.RunAsync(new("journalctl", [.. arguments, "--no-pager", "--quiet"]) { Expected = [0, 1] }, token).ConfigureAwait(false);
        // A search without a match ends with 1 and says nothing. Every real error says something.
        if (answer.ExitCode == 1 && !string.IsNullOrWhiteSpace(answer.Error)) throw new IncompleteException($"journalctl couldn't answer: {Exact(answer.Error.Trim().Split('\n')[0])}");
        return answer;
    }

    // The log is on the disk, or only in memory where the system keeps none.
    private static string? Folder(ILinuxSystem system)
    {
        if (!system.Exists("/etc/machine-id")) return null;
        string id = system.ReadText("/etc/machine-id").Trim();
        return new[] { "/var/log/journal/" + id, "/run/log/journal/" + id }.FirstOrDefault(folder => system.Exists(folder + "/system.journal"));
    }
}
