using KillerBench.Engine.Workflows;

/// <summary>A request that nobody saw the end of can only be over for certain once Windows has really started again.</summary>
internal static class FreshStartChecks
{
    internal static void Run()
    {
        var asked = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
        var noted = new BootStamp(100, asked.AddHours(-5));
        var later = new BootStamp(250, asked.AddHours(1));
        void Expect(bool expected, BootStamp? before, BootStamp? now, TimeSpan uptime, string what)
        {
            if (FreshStart.Since(before, asked, now, asked.AddHours(2), uptime) != expected) throw new Exception("CHECK FAILED: " + what);
        }
        var oneHour = TimeSpan.FromHours(1);
        Expect(true, noted, later, oneHour, "Another start with a later time is a new start");
        Expect(false, noted, noted, oneHour, "The same start is none, which is also what a shutdown with fast startup leaves");
        Expect(false, noted, null, oneHour, "Without evidence of a start nothing is released");
        Expect(false, noted, new BootStamp(250, noted.StartedUtc.AddHours(-1)), oneHour, "A start with an earlier time doesn't count after a clock change");
        Expect(true, null, later, oneHour, "A record from an older version is over when Windows started and ran only since then");
        Expect(false, null, later, TimeSpan.FromHours(7), "A record from an older version stays when Windows has been running longer than that");
        Expect(false, null, noted, oneHour, "A record from an older version stays when the last start was before it");
        Console.WriteLine("PASS: an unfinished request is released only after a new start of Windows.");
    }
}
