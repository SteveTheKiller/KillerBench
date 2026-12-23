namespace KillerBench.Engine.Linux;

/// <summary>Commands that a person can copy into a terminal as they are.</summary>
public static class ShellText
{
    public static string Quote(string word)
    {
        ArgumentNullException.ThrowIfNull(word);
        return word.Length > 0 && word.All(letter => char.IsAsciiLetterOrDigit(letter) || "-_.,:/@=+%".Contains(letter)) ? word : "'" + word.Replace("'", @"'\''", StringComparison.Ordinal) + "'";
    }
}

/// <summary>Sizes and lengths of time in words.</summary>
internal static class Say
{
    /// <summary>In thousands, as file managers and disk makers count.</summary>
    public static string Size(ulong bytes)
    {
        string[] units = ["bytes", "kB", "MB", "GB", "TB", "PB"];
        double size = bytes;
        int unit = 0;
        while (size >= 1000 && unit < units.Length - 1) { size /= 1000; unit++; }
        return FormattableString.Invariant($"{(unit == 0 || size >= 100 ? Math.Floor(size) : Math.Floor(size * 10) / 10):0.#} {units[unit]}");
    }

    /// <summary>The largest whole unit, which is precise enough for a person.</summary>
    public static string Time(TimeSpan time) => time.TotalDays >= 1 ? Count((int)time.TotalDays, "day") : time.TotalHours >= 1 ? Count((int)time.TotalHours, "hour")
        : time.TotalMinutes >= 1 ? Count((int)time.TotalMinutes, "minute") : Count((int)time.TotalSeconds, "second");

    private static string Count(int number, string unit) => FormattableString.Invariant($"{number} {unit}{(number == 1 ? "" : "s")}");
}
