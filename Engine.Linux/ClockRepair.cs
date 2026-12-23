namespace KillerBench.Engine.Linux;

/// <summary>Turns on the time service that is already installed, and waits for a time server to answer.</summary>
internal static class ClockRepair
{
    internal const string Switch = "network.clock-switch";
    private const int Looks = 60;
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(2);

    internal static readonly LinuxCheck Answered = new("network.clock-answered", "Network and clock", "Clock", AnsweredAsync);

    internal static readonly LinuxRepair TurnOn = new("network.clock-sync", "network.clock", "Turn on clock sync",
        "Switches on the time service that is already installed. The clock can jump, which programs with open sessions may notice.", TestedSystems.Debian13 | TestedSystems.Ubuntu2604)
    {
        Undo = "sudo timedatectl set-ntp false",
        Action = Switch,
        Proof = Answered.Id,
        Scope = "a time server answered after the service was switched on"
    };

    // Waiting is counted in looks and not read from the clock, because this repair moves the clock.
    private static async Task<PrimitiveResult> AnsweredAsync(ILinuxSystem system, CancellationToken token)
    {
        for (int look = 0; ; look++)
        {
            if (await HasAnsweredAsync(system, token).ConfigureAwait(false)) return Evidence.Good($"A time server answered, and the clock is right.");
            if (look == Looks) return Evidence.Bad($"The time service is on, but no time server answered within two minutes.", $"Look at the connection and at the check for name lookup first.");
            await system.WaitAsync(Pause, token).ConfigureAwait(false);
        }
    }

    // The kernel's own "synchronized" can be hours old. Both services say what they got since they were started.
    private static async Task<bool> HasAnsweredAsync(ILinuxSystem system, CancellationToken token)
    {
        var clock = ServiceChecks.Blocks((await system.RunAsync(new("timedatectl", "show"), token).ConfigureAwait(false)).Output).FirstOrDefault() ?? throw new FormatException("timedatectl show.");
        if (clock["NTP"] != "yes") return false;
        string shown = (await system.RunAsync(new("systemctl", "show", "systemd-timesyncd.service", "chrony.service", "chronyd.service", "--property=Id,ActiveState"), token).ConfigureAwait(false)).Output;
        string[] active = [.. ServiceChecks.Blocks(shown).Where(service => service["ActiveState"] == "active").Select(service => service["Id"])];
        // systemd takes this file away when the service stops.
        if (active.Contains("systemd-timesyncd.service", StringComparer.Ordinal)) return system.Exists("/run/systemd/timesync/synchronized");
        if (active.Length == 0) throw new IncompleteException("KillerBench doesn't know the time service that is running here, so it can't tell whether a time server answered.");
        // Right after its start, it isn't ready to be asked.
        var tracking = await system.RunAsync(new("chronyc", "-c", "tracking") { Expected = [0, 1] }, token).ConfigureAwait(false);
        return tracking.ExitCode == 0 && tracking.Output.Trim().Split(',')[^1] is "Normal" or "Insert second" or "Delete second";
    }
}
