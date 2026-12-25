using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using KillerBench.Engine.Core;

namespace KillerBench.Engine.Windows.Primitives;

/// <summary>Shared helpers for network adapter primitives. Adapter names come from Get-NetAdapter and are validated before use.</summary>
public static class WindowsNetAdapterPrimitives
{
    // Windows names adapters in its own language, and Persian and Hindi words can hold the two invisible joiners.
    public const string AdapterNamePattern = @"[\p{L}\p{N}][\p{L}\p{M}\p{N}\u200C\u200D ()#._-]{0,127}";
    public static readonly PrimitiveParameter NameParameter = new("name", true, "Exact adapter name as Get-NetAdapter reports it") { Pattern = AdapterNamePattern };

    /// <summary>Runs a trusted PowerShell script with positional arguments transported as encoded data.</summary>
    public static Task<ToolResult> RunAsync(string script, CancellationToken token, params string[] arguments)
    {
        ArgumentNullException.ThrowIfNull(script);
        ArgumentNullException.ThrowIfNull(arguments);
        if (arguments.Length != 0)
        {
            string payload = Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(arguments)));
            script = "$__kbPrimitiveArguments=([Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('" + payload + "')) | ConvertFrom-Json);" +
                script + " @__kbPrimitiveArguments";
        }
        return NativeTool.RunAsync(PrintRecovery.Tool, ["-NoLogo", "-NoProfile", "-NonInteractive", "-Command", script], token: token);
    }

    internal static PrimitiveResult Lines(ToolResult result, string tool, Func<string[], PrimitiveResult> interpret)
    {
        string raw = result.Output + (string.IsNullOrWhiteSpace(result.Error) ? "" : "\n" + result.Error);
        if (result.TimedOut) return new PrimitiveResult(false, null, raw, tool + " timed out.") { TimedOut = true };
        if (result.Truncated) return new PrimitiveResult(false, null, raw, tool + " output was truncated.") { Truncated = true };
        if (result.ExitCode != 0) return PrimitiveResult.Unavailable(tool + " exited with " + result.ExitCode + ": " + result.Error.Trim());
        return interpret(result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }
}

/// <summary>Counts physical adapters that are administratively disabled. Value is the count; Raw lists each physical adapter with its status.</summary>
public sealed partial class WindowsDisabledAdaptersProbe : IProbePrimitive
{
    [GeneratedRegex("^" + WindowsNetAdapterPrimitives.AdapterNamePattern + "$")]
    private static partial Regex AdapterNameRegex();

    public string Name => "netadapter.disabled-physical";
    public IReadOnlyList<PrimitiveParameter> Parameters { get; } = [];
    private const string Script = "$ErrorActionPreference='Stop';$ProgressPreference='SilentlyContinue';" +
        "Get-NetAdapter -Physical -IncludeHidden:$false|ForEach-Object{$_.Name+'|'+$_.Status+'|'+$_.AdminStatus}";

    public async Task<PrimitiveResult> ObserveAsync(IReadOnlyDictionary<string, string> parameters, TimeSpan timeout, CancellationToken token)
    {
        if (!OperatingSystem.IsWindows()) return PrimitiveResult.Unavailable("Adapter inspection requires Windows.");
        return Interpret(await WindowsNetAdapterPrimitives.RunAsync(Script, token).ConfigureAwait(false));
    }

    public static PrimitiveResult Interpret(ToolResult result) => WindowsNetAdapterPrimitives.Lines(result, "Get-NetAdapter", lines =>
    {
        int disabled = 0;
        foreach (string line in lines)
        {
            var parts = line.Split('|');
            if (parts.Length != 3 || !AdapterNameRegex().IsMatch(parts[0])) return PrimitiveResult.Unavailable("Adapter inventory line was not recognized.");
            if (parts[1].Equals("Disabled", StringComparison.OrdinalIgnoreCase) || parts[2].Equals("Down", StringComparison.OrdinalIgnoreCase)) disabled++;
        }
        return new PrimitiveResult(true, disabled.ToString(CultureInfo.InvariantCulture), string.Join("\n", lines))
        { Detail = lines.Length == 0 ? (Phrase)$"Windows sees no network adapter at all. Its driver may be missing." : disabled == 0 ? (Phrase)$"Every network adapter is turned on. Windows sees {lines.Length}." : (Phrase)$"Network adapters that are turned off: {disabled} of {lines.Length}." };
    });
}

/// <summary>Reports one physical adapter's administrative status. Value is Up or Down.</summary>
public sealed class WindowsAdapterAdminStatusProbe : IProbePrimitive
{
    public string Name => "netadapter.admin-status";
    public IReadOnlyList<PrimitiveParameter> Parameters { get; } = [WindowsNetAdapterPrimitives.NameParameter];
    private const string Script = "$ErrorActionPreference='Stop';$ProgressPreference='SilentlyContinue';" +
        "& { param([string]$name) $a=@(Get-NetAdapter -Name $name -Physical -ErrorAction Stop); if($a.Count -ne 1 -or $a[0].Name -ine $name){throw 'Exact physical adapter not found.'}; [string]$a[0].AdminStatus }";

    public async Task<PrimitiveResult> ObserveAsync(IReadOnlyDictionary<string, string> parameters, TimeSpan timeout, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (!OperatingSystem.IsWindows()) return PrimitiveResult.Unavailable("Adapter inspection requires Windows.");
        return Interpret(await WindowsNetAdapterPrimitives.RunAsync(Script, token, parameters["name"]).ConfigureAwait(false));
    }

    public static PrimitiveResult Interpret(ToolResult result) => WindowsNetAdapterPrimitives.Lines(result, "Get-NetAdapter", lines =>
        lines.Length == 1 && lines[0] is "Up" or "Down"
            ? new PrimitiveResult(true, lines[0], lines[0]) { Detail = lines[0] == "Up" ? (Phrase)$"The adapter is turned on." : (Phrase)$"The adapter is turned off. Somebody may have done that on purpose." }
            : PrimitiveResult.Unavailable("Adapter status output was not recognized."));
}

/// <summary>Reports whether Windows may turn off one adapter to save power. Value is Enabled or Disabled.</summary>
public sealed class WindowsAdapterPowerSavingProbe : IProbePrimitive
{
    public string Name => "netadapter.power-saving";
    public IReadOnlyList<PrimitiveParameter> Parameters { get; } = [WindowsNetAdapterPrimitives.NameParameter];
    private const string Script = "$ErrorActionPreference='Stop';$ProgressPreference='SilentlyContinue';" +
        "& { param([string]$name) $p=@(Get-NetAdapterPowerManagement -Name $name -ErrorAction Stop); if($p.Count -ne 1 -or $p[0].Name -ine $name){throw 'Exact adapter not found.'}; [string]$p[0].AllowComputerToTurnOffDevice }";

    public async Task<PrimitiveResult> ObserveAsync(IReadOnlyDictionary<string, string> parameters, TimeSpan timeout, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (!OperatingSystem.IsWindows()) return PrimitiveResult.Unavailable("Adapter inspection requires Windows.");
        return Interpret(await WindowsNetAdapterPrimitives.RunAsync(Script, token, parameters["name"]).ConfigureAwait(false));
    }

    public static PrimitiveResult Interpret(ToolResult result) => WindowsNetAdapterPrimitives.Lines(result, "Get-NetAdapterPowerManagement", lines =>
        lines.Length == 1 && lines[0] is "Enabled" or "Disabled" or "Unsupported"
            ? new PrimitiveResult(true, lines[0], lines[0]) { Detail = lines[0] switch
                {
                    "Enabled" => (Phrase)$"Windows may turn this adapter off to save power, and then the connection drops after a pause or after sleep.",
                    "Disabled" => (Phrase)$"Windows doesn't turn this adapter off to save power.",
                    _ => (Phrase)$"This adapter has no setting for saving power, so that isn't the cause."
                } }
            : PrimitiveResult.Unavailable("Power management output was not recognized."));
}

/// <summary>Enables one physical adapter that is administratively disabled.</summary>
public sealed class WindowsAdapterEnableAction : IActionPrimitive
{
    private readonly Func<string, CancellationToken, string[], Task<ToolResult>> runCommand;

    public WindowsAdapterEnableAction(Func<string, CancellationToken, string[], Task<ToolResult>>? runCommand = null) =>
        this.runCommand = runCommand ?? WindowsNetAdapterPrimitives.RunAsync;

    public string Name => "netadapter.enable";
    public IReadOnlyList<PrimitiveParameter> Parameters { get; } = [WindowsNetAdapterPrimitives.NameParameter];
    public RecipeRisk Risk => RecipeRisk.Reversible;
    public bool RequiresElevation => true;
    private const string Script = "$ErrorActionPreference='Stop';$ProgressPreference='SilentlyContinue';" +
        "& { param([string]$name) $a=@(Get-NetAdapter -Name $name -Physical -ErrorAction Stop); if($a.Count -ne 1 -or $a[0].Name -ine $name){throw 'Exact adapter not found.'}; " +
        "if($a[0].AdminStatus -ne 'Down'){'AlreadyEnabled';exit 0}; " + MutationBoundary.Script + "Enable-NetAdapter -InputObject $a[0] -Confirm:$false -ErrorAction Stop; 'Enabled' }";

    public async Task<ActionResult> ExecuteAsync(IReadOnlyDictionary<string, string> parameters, TimeSpan timeout, IProgress<string>? progress, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (!OperatingSystem.IsWindows()) return new ActionResult(false, false, "", "Adapter changes require Windows.");
        var result = await runCommand(Script, token, [parameters["name"]]).ConfigureAwait(false);
        string raw = result.Output + (string.IsNullOrWhiteSpace(result.Error) ? "" : "\n" + result.Error);
        if (result.TimedOut) return new ActionResult(true, false, raw, "Enable-NetAdapter timed out.") { TimedOut = true };
        if (result.ExitCode != 0) return MutationBoundary.Failed(result, raw, "Enable-NetAdapter failed: " + result.Error.Trim());
        string text = MutationBoundary.Output(result);
        return text == "AlreadyEnabled" ? new ActionResult(false, true, raw, "The adapter was already enabled; nothing changed.")
            : new ActionResult(true, text == "Enabled", raw, text == "Enabled" ? null : "Unexpected output.");
    }
}

/// <summary>Stops Windows from turning one adapter off to save power.</summary>
public sealed class WindowsAdapterPowerSavingDisableAction : IActionPrimitive
{
    private readonly Func<string, CancellationToken, string[], Task<ToolResult>> runCommand;

    public WindowsAdapterPowerSavingDisableAction(Func<string, CancellationToken, string[], Task<ToolResult>>? runCommand = null) =>
        this.runCommand = runCommand ?? WindowsNetAdapterPrimitives.RunAsync;

    public string Name => "netadapter.power-saving-disable";
    public IReadOnlyList<PrimitiveParameter> Parameters { get; } = [WindowsNetAdapterPrimitives.NameParameter];
    public RecipeRisk Risk => RecipeRisk.Persistent;
    public bool RequiresElevation => true;
    private const string Script = "$ErrorActionPreference='Stop';$ProgressPreference='SilentlyContinue';" +
        "& { param([string]$name) $p=@(Get-NetAdapterPowerManagement -Name $name -ErrorAction Stop); if($p.Count -ne 1 -or $p[0].Name -ine $name){throw 'Exact adapter not found.'}; if($p[0].AllowComputerToTurnOffDevice -ne 'Enabled'){'AlreadyDisabled';exit 0}; " +
        MutationBoundary.Script + "Set-NetAdapterPowerManagement -InputObject $p[0] -AllowComputerToTurnOffDevice Disabled -ErrorAction Stop; 'Disabled' }";

    public async Task<ActionResult> ExecuteAsync(IReadOnlyDictionary<string, string> parameters, TimeSpan timeout, IProgress<string>? progress, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (!OperatingSystem.IsWindows()) return new ActionResult(false, false, "", "Adapter changes require Windows.");
        var result = await runCommand(Script, token, [parameters["name"]]).ConfigureAwait(false);
        string raw = result.Output + (string.IsNullOrWhiteSpace(result.Error) ? "" : "\n" + result.Error);
        if (result.TimedOut) return new ActionResult(true, false, raw, "Set-NetAdapterPowerManagement timed out.") { TimedOut = true };
        if (result.ExitCode != 0) return MutationBoundary.Failed(result, raw, "Set-NetAdapterPowerManagement failed: " + result.Error.Trim());
        string text = MutationBoundary.Output(result);
        return text == "AlreadyDisabled" ? new ActionResult(false, true, raw, "Power saving was already disabled; nothing changed.")
            : new ActionResult(true, text == "Disabled", raw, text == "Disabled" ? null : "Unexpected output.");
    }
}
