using System.Globalization;
using System.Text.RegularExpressions;

namespace KillerBench.Engine.Windows.Primitives;

/// <summary>
/// The lists that a person picks a repair's target from, where no pack has a check that already lists them. They only read, and no
/// recipe can name them, so they stand beside the library that recipes are written against.
/// </summary>
public static class WindowsRepairLists
{
    private const string Quiet = "$ErrorActionPreference='Stop';$ProgressPreference='SilentlyContinue';";

    public static PrimitiveLibrary Create() => new PrimitiveLibrary(WindowsPrimitiveLibrary.Platform) { SystemName = "Windows" }
        // 1 and 9 are the two kinds of wireless medium. An adapter that is turned off has no power setting to read.
        .AddProbe(new WindowsListProbe("list.wireless", "Get-NetAdapter", @"[^|]+\|[A-Za-z]+\|.*", token => WindowsNetAdapterPrimitives.RunAsync(Quiet +
            "Get-NetAdapter -Physical|Where-Object{$_.NdisPhysicalMedium -in 1,9 -and [string]$_.AdminStatus -eq 'Up'}|ForEach-Object{" +
            "$p=@(Get-NetAdapterPowerManagement -Name $_.Name -ErrorAction SilentlyContinue);$_.Name+'|'+$(if($p.Count -eq 1){[string]$p[0].AllowComputerToTurnOffDevice}else{'Unreadable'})+'|'+$_.InterfaceDescription}", token)))
        // Interface 1 is the loopback, which has no MTU of its own.
        .AddProbe(new WindowsListProbe("list.interfaces", "Get-NetIPInterface", @"[^|]+\|IPv[46]\|[0-9]+", token => WindowsNetAdapterPrimitives.RunAsync(Quiet +
            "Get-NetIPInterface|Where-Object{$_.InterfaceIndex -ne 1 -and [string]$_.ConnectionState -eq 'Connected'}|Sort-Object InterfaceAlias,AddressFamily|ForEach-Object{$_.InterfaceAlias+'|'+$_.AddressFamily+'|'+$_.NlMtu}", token)))
        .AddProbe(new WindowsListProbe("list.packages", "Get-AppxPackage", @"[^|]+\|[^|]+\|[A-Za-z, ]+", token => WindowsNetAdapterPrimitives.RunAsync(Quiet +
            "Get-AppxPackage -PackageTypeFilter Main|Sort-Object Name|ForEach-Object{$_.Name+'|'+$_.PackageFullName+'|'+$_.Status}", token)))
        // Everything a cut-off repair could have been working on, whatever its state is now.
        .AddProbe(new WindowsListProbe("list.devices", "Get-PnpDevice", @"[^|]+\|.*", token => WindowsNetAdapterPrimitives.RunAsync(Quiet +
            "Get-PnpDevice -PresentOnly -ErrorAction Stop|ForEach-Object{$_.InstanceId+'|'+$_.FriendlyName}", token)))
        .AddProbe(new WindowsListProbe("list.volumes", "Get-Partition", @"[0-9]+\|[0-9]+\|[0-9A-F]{12}", token => WindowsNetAdapterPrimitives.RunAsync(Quiet + PartitionScript.Functions +
            "Get-Partition -ErrorAction Stop|Where-Object{Eligible $_}|ForEach-Object{$_.DiskNumber.ToString()+'|'+$_.PartitionNumber.ToString()+'|'+(Fingerprint $_.UniqueId)}", token)))
        .AddProbe(new WindowsListProbe("list.free-letters", "The drive list", "[D-Z]", _ => Task.FromResult(new ToolResult(0, FreeLetters(Environment.GetLogicalDrives()), "", false))));

    public static string FreeLetters(IReadOnlyList<string> used) =>
        string.Join("\n", Enumerable.Range('D', 'Z' - 'D' + 1).Select(letter => ((char)letter).ToString()).Where(letter => !used.Any(drive => drive.StartsWith(letter, StringComparison.OrdinalIgnoreCase))));
}

/// <summary>Reads one list. Value is the number of lines and Raw has them. A single line that looks different makes the whole list unreadable.</summary>
public sealed class WindowsListProbe(string name, string tool, string line, Func<CancellationToken, Task<ToolResult>> read) : IProbePrimitive
{
    private readonly Regex pattern = new("^(?:" + line + ")$", RegexOptions.CultureInvariant);

    public string Name => name;
    public IReadOnlyList<PrimitiveParameter> Parameters { get; } = [];

    public async Task<PrimitiveResult> ObserveAsync(IReadOnlyDictionary<string, string> parameters, TimeSpan timeout, CancellationToken token)
    {
        if (!OperatingSystem.IsWindows()) return PrimitiveResult.Unavailable("This list can only be read on Windows.");
        return Interpret(await read(token).ConfigureAwait(false));
    }

    public PrimitiveResult Interpret(ToolResult result) => WindowsNetAdapterPrimitives.Lines(result, tool, lines =>
        lines.All(pattern.IsMatch) ? new PrimitiveResult(true, lines.Length.ToString(CultureInfo.InvariantCulture), string.Join("\n", lines))
            : PrimitiveResult.Unavailable((Phrase)$"{Exact(tool)} answered with something that wasn't recognized."));
}
