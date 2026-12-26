using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using KillerBench.Engine.Debloat;

/// <summary>The power settings that Declutter Windows reads are the ones Windows itself names with powercfg. It only reads.</summary>
internal static partial class PowerReaderChecks
{
    internal static async Task RunAsync()
    {
        var read = await new WindowsDebloatPowerReader().ReadAsync(CancellationToken.None);
        string plan = PlanId().Match(PowerCfg("/getactivescheme")).Value;
        var (sleepAc, sleepDc) = Seconds("SUB_SLEEP STANDBYIDLE");
        var (displayAc, displayDc) = Seconds("SUB_VIDEO VIDEOIDLE");
        string windows = plan + ", sleep " + sleepAc + " and " + sleepDc + ", display " + displayAc + " and " + displayDc;
        string bench = read.ActiveSchemeId + ", sleep " + read.SleepAcSeconds + " and " + read.SleepDcSeconds + ", display " + read.DisplayAcSeconds + " and " + read.DisplayDcSeconds;
        if (windows != bench || !read.Complete)
            throw new InvalidOperationException("FAILED: Windows says   " + windows + Environment.NewLine + "KillerBench reads " + bench + ", complete: " + read.Complete);
        Console.WriteLine("PASS: the power plan and its sleep and display timers are read as Windows has them.");
    }

    // The two values stand last, whatever language Windows speaks.
    private static (uint Ac, uint Dc) Seconds(string setting)
    {
        var values = Value().Matches(PowerCfg("/query SCHEME_CURRENT " + setting)).Select(match => uint.Parse(match.Groups[1].ValueSpan, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToArray();
        return (values[^2], values[^1]);
    }

    private static string PowerCfg(string arguments)
    {
        using var process = Process.Start(new ProcessStartInfo("powercfg.exe", arguments) { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true })
            ?? throw new InvalidOperationException("powercfg didn't start.");
        string said = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return said;
    }

    [GeneratedRegex("0x([0-9a-fA-F]{8})")]
    private static partial Regex Value();
    [GeneratedRegex("[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}")]
    private static partial Regex PlanId();
}
