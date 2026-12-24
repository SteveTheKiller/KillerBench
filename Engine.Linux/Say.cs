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
public static class Say
{
    /// <summary>In thousands, as file managers and disk makers count.</summary>
    public static Phrase Size(ulong bytes)
    {
        double size = bytes;
        int unit = 0;
        while (size >= 1000 && unit < 5) { size /= 1000; unit++; }
        if (unit == 0) return $"{bytes} bytes";
        size = size >= 100 ? Math.Floor(size) : Math.Floor(size * 10) / 10;
        return unit switch
        {
            1 => $"{size:0.#} kB",
            2 => $"{size:0.#} MB",
            3 => $"{size:0.#} GB",
            4 => $"{size:0.#} TB",
            _ => $"{size:0.#} PB"
        };
    }

    /// <summary>The largest whole unit, which is precise enough for a person.</summary>
    public static Phrase Time(TimeSpan time)
    {
        int days = (int)time.TotalDays, hours = (int)time.TotalHours, minutes = (int)time.TotalMinutes, seconds = (int)time.TotalSeconds;
        return days >= 1 ? Plural(days, $"{1} day", $"{days} days") : hours >= 1 ? Plural(hours, $"{1} hour", $"{hours} hours")
            : minutes >= 1 ? Plural(minutes, $"{1} minute", $"{minutes} minutes") : Seconds(seconds);
    }

    /// <summary>Always seconds, also when there are many, for times that somebody compares.</summary>
    public static Phrase Seconds(double time)
    {
        long seconds = (long)Math.Round(time, MidpointRounding.AwayFromZero);
        return Plural(seconds, $"{1} second", $"{seconds} seconds");
    }
}
