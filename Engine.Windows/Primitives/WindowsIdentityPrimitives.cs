using System.Globalization;
using System.Text.RegularExpressions;
using KillerBench.Engine.Core;

namespace KillerBench.Engine.Windows.Primitives;

/// <summary>Domain secure-channel state through Test-ComputerSecureChannel. Value is True, False or NotDomainJoined.</summary>
public sealed class WindowsSecureChannelProbe : IProbePrimitive
{
    public string Name => "domain.secure-channel";
    public IReadOnlyList<PrimitiveParameter> Parameters { get; } = [];
    private const string Script = "$ErrorActionPreference='Stop';$ProgressPreference='SilentlyContinue';" +
        "$cs=Get-CimInstance Win32_ComputerSystem;if(-not $cs.PartOfDomain){'NotDomainJoined';exit 0};" +
        "try{if(Test-ComputerSecureChannel){'True'}else{'False'}}catch{'Error: '+$_.Exception.Message;exit 3}";

    public async Task<PrimitiveResult> ObserveAsync(IReadOnlyDictionary<string, string> parameters, TimeSpan timeout, CancellationToken token)
    {
        if (!OperatingSystem.IsWindows()) return PrimitiveResult.Unavailable("Secure channel checks require Windows.");
        var result = await NativeTool.RunAsync(PrintRecovery.Tool, ["-NoLogo", "-NoProfile", "-NonInteractive", "-Command", Script], token: token).ConfigureAwait(false);
        return Interpret(result);
    }

    public static PrimitiveResult Interpret(ToolResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        string raw = result.Output + (string.IsNullOrWhiteSpace(result.Error) ? "" : "\n" + result.Error);
        if (result.Truncated) return new PrimitiveResult(false, null, raw, "Secure channel output was truncated.") { Truncated = true, TimedOut = result.TimedOut };
        if (result.TimedOut) return new PrimitiveResult(false, null, raw, "Secure channel check timed out.") { TimedOut = true };
        string text = result.Output.Trim();
        if (result.ExitCode != 0 || text.StartsWith("Error", StringComparison.Ordinal)) return PrimitiveResult.Unavailable("Secure channel could not be tested: " + (text.Length > 0 ? text : result.Error.Trim()));
        return text switch
        {
            "NotDomainJoined" => new PrimitiveResult(true, text, raw) { Detail = (Phrase)$"This computer doesn't belong to a domain, so this can't be the cause." },
            "True" => new PrimitiveResult(true, text, raw) { Detail = (Phrase)$"The domain trusts this computer." },
            "False" => new PrimitiveResult(true, text, raw) { Detail = (Phrase)$"The domain no longer trusts this computer. You may still be able to sign in, because Windows remembers earlier sign-ins." },
            _ => PrimitiveResult.Unavailable("Secure channel output was not recognized.")
        };
    }
}

/// <summary>Microsoft Entra registration state through dsregcmd /status. Value is AzureAdJoined/AzureAdPrt, for example YES/NO.</summary>
public sealed class WindowsEntraStatusProbe : IProbePrimitive
{
    public string Name => "entra.status";
    public IReadOnlyList<PrimitiveParameter> Parameters { get; } = [];

    public async Task<PrimitiveResult> ObserveAsync(IReadOnlyDictionary<string, string> parameters, TimeSpan timeout, CancellationToken token)
    {
        if (!OperatingSystem.IsWindows()) return PrimitiveResult.Unavailable("dsregcmd requires Windows.");
        var result = await NativeTool.RunAsync("dsregcmd.exe", ["/status"], token: token).ConfigureAwait(false);
        return Interpret(result);
    }

    public static PrimitiveResult Interpret(ToolResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.Truncated) return new PrimitiveResult(false, null, "", "dsregcmd output was truncated.") { Truncated = true, TimedOut = result.TimedOut };
        if (result.TimedOut) return new PrimitiveResult(false, null, "", "dsregcmd timed out.") { TimedOut = true };
        if (result.ExitCode != 0) return PrimitiveResult.Unavailable("dsregcmd exited with " + result.ExitCode + ".");
        string? joined = Field(result.Output, "AzureAdJoined");
        string? domain = Field(result.Output, "DomainJoined");
        if (joined is null || domain is null) return PrimitiveResult.Unavailable("dsregcmd output did not include the device state.");
        string? prt = Field(result.Output, "AzureAdPrt");
        string raw = "AzureAdJoined: " + joined + "\nDomainJoined: " + domain + (prt is null ? "" : "\nAzureAdPrt: " + prt);
        string value = joined + "/" + (prt ?? "NONE");
        Phrase detail = joined == "YES"
            ? (prt == "YES" ? (Phrase)$"This computer belongs to your organization (Microsoft Entra), and you are signed in to it." :
               prt == "NO" ? (Phrase)$"This computer belongs to your organization (Microsoft Entra), but your sign-in to it is missing. Until it's back, programs keep asking you to sign in." :
               (Phrase)$"This computer belongs to your organization (Microsoft Entra). Whether you are signed in to it only shows when KillerBench runs in your own account.")
            : domain == "YES" ? (Phrase)$"This computer belongs to a domain, but not to Microsoft Entra." : (Phrase)$"This computer isn't joined to an organization with Microsoft Entra.";
        return new PrimitiveResult(true, value, raw) { Detail = detail };
    }

    private static string? Field(string output, string name)
    {
        var matches = Regex.Matches(output, @"(?m)^\s*" + Regex.Escape(name) + @"\s*:\s*(YES|NO)\s*$", RegexOptions.CultureInvariant);
        return matches.Count == 1 ? matches[0].Groups[1].Value : null;
    }
}

/// <summary>Hours since computer Group Policy was last applied, read from gpresult. Value is a number; unparseable or localized output stays incomplete.</summary>
public sealed class WindowsGroupPolicyAgeProbe : IProbePrimitive
{
    private readonly Func<string, CancellationToken, Task<ToolResult>> runScript;
    public WindowsGroupPolicyAgeProbe() : this((script, token) => NativeTool.RunAsync(PrintRecovery.Tool,
        ["-NoLogo", "-NoProfile", "-NonInteractive", "-Command", script], token: token)) { }
    public WindowsGroupPolicyAgeProbe(Func<string, CancellationToken, Task<ToolResult>> runScript)
        => this.runScript = runScript ?? throw new ArgumentNullException(nameof(runScript));
    public string Name => "gpresult.hours-since-applied";
    public IReadOnlyList<PrimitiveParameter> Parameters { get; } = [];
    private const string Script = "$ErrorActionPreference='Stop';$ProgressPreference='SilentlyContinue';" +
        "$cs=Get-CimInstance Win32_ComputerSystem;if(-not $cs.PartOfDomain){'NotDomainJoined';exit 0};" +
        "$h=Get-CimInstance -Namespace root\\rsop\\computer -ClassName RSOP_ExtensionStatus -ErrorAction Stop|Sort-Object endTime -Descending|Select-Object -First 1;" +
        "if(-not $h){'NeverApplied';exit 0};" +
        "if($h.endTime -is [datetime]){$end=$h.endTime}" +
        "elseif($h.endTime -is [string]){$end=[Management.ManagementDateTimeConverter]::ToDateTime($h.endTime)}" +
        "else{throw 'Group Policy endTime is missing or has an unsupported type.'};" +
        "$hours=((Get-Date).ToUniversalTime()-$end.ToUniversalTime()).TotalHours;" +
        "if($hours -lt 0){throw 'Group Policy endTime is in the future.'};" +
        "([math]::Round($hours,2)).ToString([Globalization.CultureInfo]::InvariantCulture)";

    public async Task<PrimitiveResult> ObserveAsync(IReadOnlyDictionary<string, string> parameters, TimeSpan timeout, CancellationToken token)
    {
        if (!OperatingSystem.IsWindows()) return PrimitiveResult.Unavailable("Group Policy state requires Windows.");
        var result = await runScript(Script, token).ConfigureAwait(false);
        return Interpret(result);
    }

    public static PrimitiveResult Interpret(ToolResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        string raw = result.Output + (string.IsNullOrWhiteSpace(result.Error) ? "" : "\n" + result.Error);
        if (result.Truncated) return new PrimitiveResult(false, null, raw, "Group Policy output was truncated.") { Truncated = true, TimedOut = result.TimedOut };
        if (result.TimedOut) return new PrimitiveResult(false, null, raw, "Group Policy state read timed out.") { TimedOut = true };
        string text = result.Output.Trim();
        if (result.ExitCode != 0) return PrimitiveResult.Unavailable((Phrase)$"The company's settings for this computer (Group Policy) couldn't be read, error {Exact(result.ExitCode.ToString(CultureInfo.InvariantCulture))}. That needs administrator rights.");
        if (text == "NotDomainJoined") return new PrimitiveResult(true, text, raw) { Detail = (Phrase)$"This computer doesn't belong to a domain, so no company settings are sent to it that way." };
        if (text == "NeverApplied") return new PrimitiveResult(true, text, raw) { Detail = (Phrase)$"The company's settings for this computer (Group Policy) never arrived." };
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double hours) && hours >= 0 && hours < 24 * 3650)
            return new PrimitiveResult(true, hours.ToString(CultureInfo.InvariantCulture), raw) { Detail = (Phrase)$"The company's settings for this computer (Group Policy) last arrived {hours:0.#} hours ago." };
        return PrimitiveResult.Unavailable("Group Policy state output was not recognized.");
    }
}
