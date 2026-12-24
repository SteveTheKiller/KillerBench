using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace KillerBench.Cli.Linux;

/// <summary>Writes whole lines to a terminal and breaks the long ones between words. What goes into a file or to another program never comes through here.</summary>
internal sealed class TerminalWriter(TextWriter plain, Func<int> width) : TextWriter
{
    /// <summary>The same terminal without breaks, for what a program reads.</summary>
    public TextWriter Plain => plain;

    public override Encoding Encoding => plain.Encoding;
    public override void Write(char value) => plain.Write(value);
    public override void Write(string? value) => plain.Write(value);
    public override void WriteLine() => plain.WriteLine();
    public override void WriteLine(string? value) => plain.WriteLine(string.Join(plain.NewLine, (value ?? "").Split('\n').SelectMany(line => TerminalText.Wrap(line.TrimEnd('\r'), width()))));
    public override void Flush() => plain.Flush();
}

/// <summary>Fits a line to the width of a terminal, in every language of KillerBench.</summary>
internal static partial class TerminalText
{
    // Less than this beside a name isn't worth a column, and a terminal that doesn't know its width says 0.
    private const int Narrowest = 20;

    /// <summary>What stays together: a word with the spaces before it, one letter of a writing without spaces, or a whole command.</summary>
    private readonly record struct Piece(string Text, int Gap, bool Command);

    public static IReadOnlyList<string> Wrap(string line, int width)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (width < Narrowest || Columns(line) <= width) return [line];
        int lead = line.Length - line.TrimStart(' ').Length, column = Column(line, lead, width), used = 0;
        List<string> lines = [];
        var now = new StringBuilder();
        bool alone = false;
        foreach (var piece in Pieces(line[lead..]))
        {
            int size = Columns(piece.Text);
            bool below = now.Length > 0 && (alone || used + piece.Gap + size > width);
            if (below) { lines.Add(now.ToString()); now.Clear(); }
            // What is too long for its column moves to the left. What is too long for the terminal stays whole, and the terminal breaks it without a line end, so it can still be copied.
            used = now.Length > 0 ? used + piece.Gap : Math.Clamp(width - size, 0, lines.Count == 0 ? lead : column);
            now.Append(' ', now.Length > 0 ? piece.Gap : used).Append(piece.Text);
            used += size;
            // Nothing stands behind a command that got a line of its own.
            alone = below && piece.Command;
        }
        lines.Add(now.ToString());
        return lines;
    }

    // Where the next lines start: below the text beside a name, below the words of a list, or as far in as the first line.
    private static int Column(string line, int lead, int width)
    {
        int start = line.AsSpan(lead).StartsWith("- ", StringComparison.Ordinal) ? lead + 2 : lead;
        if (Beside().Match(line, start) is { Success: true } space && Columns(line[..(space.Index + space.Length)]) is var column && width - column >= Narrowest) return column;
        return start;
    }

    private static IEnumerable<Piece> Pieces(string text)
    {
        var commands = Command().Matches(text).Select(match => match.Groups["command"]).ToDictionary(command => command.Index, command => command.Length);
        int gap = 0;
        for (int at = 0; at < text.Length;)
        {
            if (text[at] == ' ') { gap++; at++; continue; }
            bool command = commands.TryGetValue(at, out int length);
            if (!command) length = Word(text.AsSpan(at));
            yield return new(text.Substring(at, length), gap, command);
            at += length;
            gap = 0;
        }
    }

    private static int Word(ReadOnlySpan<char> text)
    {
        int end = 0;
        Rune before = default;
        foreach (var letter in text.EnumerateRunes())
        {
            if (letter.Value == ' ' || end > 0 && Columns(letter) > 0 && (IsWithoutSpaces(before) || IsWithoutSpaces(letter)) && !NeverFirst.Contains(letter.ToString(), StringComparison.Ordinal) && !NeverLast.Contains(before.ToString(), StringComparison.Ordinal)) break;
            end += letter.Utf16SequenceLength;
            if (Columns(letter) > 0) before = letter;
        }
        return end;
    }

    // The ends of sentences and brackets, small kana and marks that repeat a letter belong to what stands before them.
    private const string NeverFirst = "、。，．：；？！）」』】〉》〕〗〙〛…‥・ー々〻ゝゞヽヾぁぃぅぇぉっゃゅょゎァィゥェォッャュョヮヵヶ％”’,.:;?!)]}%\"'", NeverLast = "（「『【〈《〔〖〘〚“‘([{\"'";

    // Chinese and Japanese. Korean has spaces.
    private static bool IsWithoutSpaces(Rune letter) => letter.Value is >= 0x2E80 and <= 0x31FF or >= 0x3400 and <= 0x4DBF or >= 0x4E00 and <= 0x9FFF or >= 0xF900 and <= 0xFAFF or >= 0xFF00 and <= 0xFF60 or >= 0x20000 and <= 0x3FFFD;

    private static int Columns(string text)
    {
        int columns = 0;
        foreach (var letter in text.EnumerateRunes()) columns += Columns(letter);
        return columns;
    }

    // As terminals count it: marks take no room, and East Asian letters and pictures take two places.
    private static int Columns(Rune letter) =>
        Rune.GetUnicodeCategory(letter) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark or UnicodeCategory.Format or UnicodeCategory.Control ? 0
        : IsWithoutSpaces(letter) || letter.Value is >= 0x1100 and <= 0x115F or >= 0x3200 and <= 0x33FF or >= 0xA000 and <= 0xA4CF or >= 0xAC00 and <= 0xD7A3 or >= 0xFE30 and <= 0xFE6F or >= 0xFFE0 and <= 0xFFE6 or >= 0x1F300 and <= 0x1F64F or >= 0x1F900 and <= 0x1F9FF ? 2 : 1;

    [GeneratedRegex(" {2,}")]
    private static partial Regex Beside();

    // A command starts behind a colon, or it is the whole line. It ends with its sentence or before the text beside it, and marks for the direction of writing may stand before it.
    [GeneratedRegex(@"(?:^(?=(?:killerbench-cli|sudo) )|: +|：)(?<command>[\u200E\u200F\u2066-\u2069]*(?:apt|apt-get|cancel|cat|configfile|coredumpctl|dnf|dpkg|flatpak|fwupdmgr|journalctl|killerbench-cli|lpstat|mv|rfkill|rpm|snap|sudo|systemctl|systemd-analyze|zypper) .*?(?:(?=  |$)|(?<!\.)[.,;،؛۔।](?= |$)|[。，、；]))")]
    private static partial Regex Command();
}
