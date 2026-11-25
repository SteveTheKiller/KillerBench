using KillerBench.Engine.Infrastructure;

namespace KillerBench.Engine.Updates;

/// <summary>
/// PowerShell that finds Microsoft.WinGet.Client without trusting the module path. It looks only in the all-users
/// PowerShell 7 module folder under Program Files, which only administrators can change, takes the highest version
/// whose manifest, script modules and DLLs all carry a valid Microsoft signature, and leaves its full manifest path in
/// $wingetModule (or $null, with the reason in $wingetDetail). Callers import that exact path.
/// </summary>
public static class WinGetClientModule
{
    public static string Locate(string? rootForChecks = null)
    {
        string root = rootForChecks is null
            ? "[IO.Path]::Combine([Environment]::GetFolderPath('ProgramFiles'),'PowerShell','Modules','Microsoft.WinGet.Client')"
            : PowerShellText.Literal(rootForChecks);
        // Module autoload reads only PowerShell's own folder from here on, so no planted module can shadow a cmdlet below.
        return "$env:PSModulePath=[IO.Path]::Combine($PSHOME,'Modules');" +
            "Import-Module -Name ([IO.Path]::Combine($PSHOME,'Modules','Microsoft.PowerShell.Security','Microsoft.PowerShell.Security.psd1')) -ErrorAction Stop;" +
            "$wingetRoot=" + root + ";$wingetModule=$null;$wingetVersion=$null;" +
            "$wingetDetail='Microsoft.WinGet.Client is not installed for all users in PowerShell 7.';" +
            "if([IO.Directory]::Exists($wingetRoot)){foreach($wingetFolder in [IO.Directory]::GetDirectories($wingetRoot)){" +
            "$candidate=$null;if(![version]::TryParse([IO.Path]::GetFileName($wingetFolder),[ref]$candidate)){continue};" +
            "$manifest=[IO.Path]::Combine($wingetFolder,'Microsoft.WinGet.Client.psd1');if(![IO.File]::Exists($manifest)){continue};" +
            "if($null -ne $wingetVersion -and $candidate -le $wingetVersion){continue};$signed=$true;" +
            "foreach($file in [IO.Directory]::GetFiles($wingetFolder,'*',[IO.SearchOption]::AllDirectories)){" +
            "if($file -notmatch '\\.(psd1|psm1|ps1|dll)$'){continue};" +
            "$signature=Microsoft.PowerShell.Security\\Get-AuthenticodeSignature -LiteralPath $file;" +
            "if($signature.Status -ne 'Valid' -or $null -eq $signature.SignerCertificate -or $signature.SignerCertificate.Subject -notmatch '(^|, )O=Microsoft Corporation(,|$)'){$signed=$false;break}};" +
            "if(!$signed){$wingetDetail='Microsoft.WinGet.Client for all users is not signed by Microsoft, so it was not loaded.';continue};" +
            "$wingetModule=$manifest;$wingetVersion=$candidate}};";
    }
}
