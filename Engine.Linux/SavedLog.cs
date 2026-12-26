using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace KillerBench.Engine.Linux;

/// <summary>
/// A log file that somebody opens: plain text, text packed by logrotate, or a file of the system log. It is only read, and what is found in it says
/// how things were then, on whatever computer wrote it. So nothing here leads to a repair.
/// </summary>
/// <param name="Source">The full path.</param>
/// <param name="Cut">True when only the end of it was read.</param>
public sealed partial record SavedLog(string Source, IReadOnlyList<string> Lines, bool Cut)
{
    private const int MostBytes = 4_000_000, MostLine = 4_000, MostJournalLines = 20_000, MostNames = 20;
    private const long MostUnpacked = 1_000_000_000;
    private const string Area = "System health and signing in";

    /// <summary>Reads it. An IncompleteException says why it can't.</summary>
    /// <param name="path">The file.</param>
    /// <param name="system">Asked for files of the system log, which only journalctl can read. Null where it can't be asked.</param>
    /// <param name="token">Stops reading.</param>
    public static async Task<SavedLog> ReadAsync(string path, ILinuxSystem? system, CancellationToken token = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        try { return await OpenAsync(Path.GetFullPath(path), system, token).ConfigureAwait(false); }
        catch (Exception error) when (error is not IncompleteException && IncompleteException.Explain(error) is { } why) { throw new IncompleteException(why); }
    }

    private static async Task<SavedLog> OpenAsync(string path, ILinuxSystem? system, CancellationToken token)
    {
        const uint Kind = 0xF000, NormalFile = 0x8000;
        // Opening a pipe would wait forever, and a device never ends.
        if (system?.Facts(path) is { Mode: > 0 } about && (about.Mode & Kind) != NormalFile) throw new IncompleteException(NoLog);
        byte[] tail;
        bool cut;
        await using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 65536, FileOptions.Asynchronous))
        {
            byte[] start = new byte[8];
            int got = await file.ReadAtLeastAsync(start, start.Length, throwOnEndOfStream: false, token).ConfigureAwait(false);
            if (got == 0) throw new IncompleteException($"There is nothing in this file.");
            if (start.AsSpan().SequenceEqual("LPKSHHRH"u8)) return await JournalAsync(path, system, token).ConfigureAwait(false);
            if (start.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xFD, (byte)'7', (byte)'z']) || start.AsSpan().StartsWith("BZh"u8) || start.AsSpan().StartsWith((ReadOnlySpan<byte>)[0x28, 0xB5, 0x2F, 0xFD]))
                throw new IncompleteException($"This file is packed in a way that KillerBench doesn't read. Unpack it first.");
            bool packed = start.AsSpan().StartsWith((ReadOnlySpan<byte>)[0x1F, 0x8B]);
            file.Position = packed ? 0 : Math.Max(0, file.Length - MostBytes);
            bool later = file.Position > 0;
            try { (tail, cut) = await TailAsync(packed ? new GZipStream(file, CompressionMode.Decompress) : file, token).ConfigureAwait(false); }
            catch (InvalidDataException) { throw new IncompleteException(NoLog); }
            cut |= later;
        }
        return new(path, Text(tail, cut), cut);
    }

    private static Phrase NoLog => $"KillerBench reads text files and system logs. This is something else.";

    // The newest messages stand at the end, so that is what has to be read of a long file.
    private static async Task<(byte[] Tail, bool Cut)> TailAsync(Stream from, CancellationToken token)
    {
        byte[] ring = new byte[MostBytes];
        long all = 0;
        while (true)
        {
            int at = (int)(all % ring.Length), read = await from.ReadAsync(ring.AsMemory(at), token).ConfigureAwait(false);
            if (read == 0) break;
            all += read;
            if (all > MostUnpacked) throw new IncompleteException(NoLog);
        }
        if (all <= ring.Length) return (ring[..(int)all], false);
        int oldest = (int)(all % ring.Length);
        return ([.. ring[oldest..], .. ring[..oldest]], true);
    }

    private static string[] Text(byte[] bytes, bool cut)
    {
        // A power cut leaves zeros in a log, so a few of them don't make it something else.
        if (bytes.Length >= 2 && (bytes[0], bytes[1]) is (0xFF, 0xFE) or (0xFE, 0xFF) || bytes.Count(letter => letter < 32 && letter is not (0 or 9 or 10 or 12 or 13 or 27)) * 50 > bytes.Length || bytes.Count(letter => letter == 0) * 2 > bytes.Length)
            throw new IncompleteException(NoLog);
        string text = Encoding.UTF8.GetString(bytes).Replace("\0", "", StringComparison.Ordinal).TrimStart('\uFEFF').ReplaceLineEndings("\n");
        if (cut) text = text[(text.IndexOf('\n', StringComparison.Ordinal) + 1)..];
        return text.TrimEnd('\n').Split('\n');
    }

    private static async Task<SavedLog> JournalAsync(string path, ILinuxSystem? system, CancellationToken token)
    {
        if (system is null) throw IncompleteException.Missing("journalctl");
        // journalctl takes a pattern here, and a name can hold the signs of one.
        string only = PatternSign().Replace(path, @"\$0");
        var answer = await system.RunAsync(new("journalctl", "--file=" + only, "--output=short-iso", "--lines=" + MostJournalLines, "--no-pager", "--quiet"), token).ConfigureAwait(false);
        string[] lines = answer.Output.TrimEnd('\n').Split('\n');
        if (lines is [""]) throw new IncompleteException($"There is nothing in this file.");
        return new(path, lines, lines.Length >= MostJournalLines);
    }

    /// <summary>What KillerBench knows as trouble in it, in the form that every window and report shows.</summary>
    public ScanResult Look(DateTimeOffset now)
    {
        var found = Rules.Select(_ => new List<(string Name, int Line)>()).ToArray();
        for (int number = 1; number <= Lines.Count; number++)
        {
            string line = Lines[number - 1];
            if (line.Length > MostLine) line = line[..MostLine];
            for (int rule = 0; rule < Rules.Count; rule++)
            {
                var (rows, match) = (found[rule], Rules[rule].Sign.Match(line));
                if (!match.Success || rows.Count >= MostNames) continue;
                string name = match.Groups.Values.Skip(1).FirstOrDefault(group => group.Success)?.Value ?? "";
                if (!rows.Any(row => row.Name == name)) rows.Add((name, number));
            }
        }
        var checks = new List<CheckResult>();
        for (int rule = 0; rule < Rules.Count; rule++)
        {
            if (found[rule].Count == 0) continue;
            var (id, title, noted, _, say, next) = Rules[rule];
            checks.Add(new("log." + id, Area, title, noted ? CheckStatus.Information : CheckStatus.Problem, say(Evidence.Some([.. found[rule].Select(Where)])))
            {
                Items = [.. found[rule].Select(row => new ProbeChoice(row.Line.ToString(System.Globalization.CultureInfo.InvariantCulture), At(row.Line)) { Detail = Short(Lines[row.Line - 1]) })],
                Next = next
            });
        }
        if (checks.Count == 0) checks.Add(new("log.nothing", Area, (Phrase)$"What is in the file", CheckStatus.Information, (Phrase)$"KillerBench found no trouble that it knows. That doesn't prove that all was well."));
        if (Cut) checks.Add(new("log.cut", Area, (Phrase)$"The rest of the file", CheckStatus.Incomplete, (Phrase)$"The file is very long, so only its end was read."));
        return new(Path.GetFileName(Source), now, TimeSpan.Zero, checks);
    }

    private static Phrase At(int line) => $"line {line}";
    private static Phrase Where((string Name, int Line) row) => row.Name.Length == 0 ? At(row.Line) : (Phrase)$"{Exact(row.Name)} ({At(row.Line)})";
    private static string Short(string line) => line.Length > 300 ? line[..300] + "..." : line;

    private sealed record Rule(string Id, string Title, bool Noted, Regex Sign, Func<Phrase, Phrase> Say, Phrase? Next);

    private static readonly IReadOnlyList<Rule> Rules =
    [
        new("memory", "Memory", false, OutOfMemory(), names => $"Memory ran out, and the system ended these programs: {names}.", null),
        new("hardware", "Hardware errors", false, Hardware(), names => $"The hardware reported errors: {names}.", $"Back up what matters. Then check cables, memory and the drive's health."),
        new("file-systems", "File systems", false, FileSystem(), names => $"These file systems recorded errors: {names}.", $"Back up what matters first. Then have the file system checked while it isn't in use, for example from a live USB stick."),
        new("full", "Disk space", false, NoRoom(), names => $"A disk had no room left: {names}.", $"See what takes the room, for example with the program Disk Usage, and empty the trash."),
        new("kernel", "The kernel", false, Kernel(), names => $"The kernel ran into a serious error: {names}.", $"If it happens again, start an older kernel from the boot menu, and test the memory."),
        new("heat", "Battery and temperature", false, Heat(), names => $"The processor got too hot: {names}.", $"Clean the fans and keep the air slots free."),
        new("services", "Services",false, Service(), names => $"These services failed: {names}.", null),
        new("packages", "Unfinished installs",false, Package(), names => $"These packages couldn't be set up: {names}.", null),
        new("crashes", "Program crashes", false, Crash(), names => $"These programs crashed: {names}.", null),
        new("blocked", "Security rules", true, Blocked(), names => $"The security rules (AppArmor or SELinux) blocked something these programs tried: {names}.", null)
    ];

    [GeneratedRegex(@"[*?\[\]\\{}]")]
    private static partial Regex PatternSign();
    // Killed process 4711 (firefox), and what systemd-oomd says: Killed /user.slice/.../app-gnome-firefox-4711.scope due to memory pressure
    [GeneratedRegex(@"\bKilled process \d+ \((.*?)\)|\bKilled (?:\S*/)?(?:app-(?:gnome-|flatpak-|KDE-)?)?(\S+?)(?:-\d+)?(?:@\S*)?\.(?:scope|service|slice) due to memory")]
    private static partial Regex OutOfMemory();
    [GeneratedRegex(@"\b(?:I/O|medium) error, dev ((?:sd|nvme|mmcblk|vd|xvd)[a-z0-9]*)|\[Hardware Error\]")]
    private static partial Regex Hardware();
    [GeneratedRegex(@"\bEXT4-fs (?:error|warning) \(device ([^\s):]+)|\bBTRFS (?:error|critical) \(device ([^\s):]+)|\bXFS \(([^\s)]+)\): (?:Corruption|Metadata (?:I/O error|corruption)|Internal error)|\bRemounting filesystem read-only")]
    private static partial Regex FileSystem();
    [GeneratedRegex(@"\bNo space left on device\b")]
    private static partial Regex NoRoom();
    [GeneratedRegex(@"\bKernel panic - not syncing|\bBUG: (?:unable to handle|kernel NULL pointer|soft lockup)|\bOops: |\bhard LOCKUP\b")]
    private static partial Regex Kernel();
    [GeneratedRegex(@"\btemperature (?:is )?above threshold", RegexOptions.IgnoreCase)]
    private static partial Regex Heat();
    [GeneratedRegex(@"([A-Za-z0-9:_.\\@-]+\.(?:service|mount)): Failed with result ")]
    private static partial Regex Service();
    [GeneratedRegex(@"\bdpkg: error processing (?:package|archive) (\S+)")]
    private static partial Regex Package();
    // systemd-coredump: Process 4711 (gimp-3.0) of user 1000 dumped core. The kernel: gimp-3.0[4711]: segfault at 0
    [GeneratedRegex(@"\bProcess \d+ \((.*?)\) of user \d+ .*\bdumped core|(\S+)\[\d+\]: segfault at ")]
    private static partial Regex Crash();
    [GeneratedRegex(@"(?:apparmor=""DENIED""|avc: +denied).*?\bcomm=""([^""]*)""")]
    private static partial Regex Blocked();
}
