using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

namespace KillerBench.Engine.Linux;

/// <summary>The computer's own batteries. A mouse and a headset have one too, and those don't count.</summary>
internal static class Battery
{
    private const int Enough = 20;

    /// <summary>What the kernel says about this battery. Null when it isn't one of the computer.</summary>
    public static IReadOnlyDictionary<string, string>? Read(ILinuxSystem system, string name)
    {
        var values = ServiceChecks.Blocks(system.ReadText("/sys/class/power_supply/" + name + "/uevent")).FirstOrDefault();
        return values is null || values.GetValueOrDefault("POWER_SUPPLY_TYPE") != "Battery" || values.GetValueOrDefault("POWER_SUPPLY_SCOPE") == "Device" ? null : values;
    }

    /// <summary>Why something that must not stop in the middle shouldn't start now. Null when there is power enough, or when nobody knows.</summary>
    public static Phrase? NearlyEmpty(ILinuxSystem system)
    {
        int? most = null;
        try
        {
            foreach (string name in system.List("/sys/class/power_supply"))
            {
                if (Read(system, name) is not { } battery || !int.TryParse(battery.GetValueOrDefault("POWER_SUPPLY_CAPACITY"), CultureInfo.InvariantCulture, out int percent)) continue;
                if (battery.GetValueOrDefault("POWER_SUPPLY_STATUS") != "Discharging" || percent >= Enough) return null;
                most = Math.Max(most ?? 0, percent);
            }
        }
        catch (Exception error) when (IncompleteException.Explain(error) is not null) { return null; }
        return most is { } left ? (Phrase)$"The battery has only {left} percent left. Plug the computer in first, because this must not stop in the middle." : null;
    }
}

/// <summary>
/// Holds off sleep and shutdown while a repair works. It is a small program beside the helper that waits for the end of its
/// input, so the lock ends with the helper, however that ends. Where the system has no such lock, the repair works without it.
/// </summary>
public sealed class SleepLock : IDisposable
{
    private readonly Process? holder;

    private SleepLock(Process? holder) => this.holder = holder;

    public static SleepLock Take(string starter = "/usr/bin/systemd-inhibit")
    {
        // Its output must not get between the answers of the helper.
        var start = new ProcessStartInfo(starter, ["--what=shutdown:sleep:idle:handle-lid-switch", "--mode=block", "--who=KillerBench", "--why=A repair is running", "--", "/usr/bin/cat"])
        {
            WorkingDirectory = "/", RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        try { return new(Process.Start(start)); }
        catch (Win32Exception) { return new(null); }
    }

    public void Dispose()
    {
        if (holder is null) return;
        try { holder.StandardInput.Close(); }
        // It had already ended, for example because this account may not hold the lock.
        catch (IOException) { }
        holder.WaitForExit(TimeSpan.FromSeconds(5));
        holder.Dispose();
    }
}
