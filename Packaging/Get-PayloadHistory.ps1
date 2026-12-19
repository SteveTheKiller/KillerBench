#Requires -Version 5.1
<#
.SYNOPSIS
    Prints the PayloadHistory.txt lines for released KillerBench installers.
.DESCRIPTION
    Setup sorts the payload inventory by ordinal path before writing it to the installation folder, so the
    installed payload.manifest never has the bytes of the one inside the package. The trusted digest is the
    digest of the installed form. This reads each signed installer without running it and prints that digest,
    the version and the package kind, separated by tabs.
.EXAMPLE
    .\Packaging\Get-PayloadHistory.ps1 -Path .\KillerBench.exe, .\KillerBench-Store.exe
#>
param([Parameter(Mandatory)][string[]]$Path)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Add-Type -AssemblyName System.IO.Compression

foreach ($installer in $Path) {
    $file = (Resolve-Path -LiteralPath $installer).ProviderPath
    $signature = Get-AuthenticodeSignature -LiteralPath $file
    if ($signature.Status -ne [System.Management.Automation.SignatureStatus]::Valid) {
        throw "$file is not a signed release: $($signature.Status)."
    }
    # Loading from bytes reads the resources only. No launcher code runs.
    $assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($file))
    $payload = $assembly.GetManifestResourceStream('KillerLauncher.payload.zip')
    if (-not $payload) { throw "$file holds no KillerBench payload." }
    $archive = [IO.Compression.ZipArchive]::new($payload, [IO.Compression.ZipArchiveMode]::Read)
    try {
        $reader = [IO.StreamReader]::new($archive.GetEntry('payload.manifest').Open(), [Text.Encoding]::UTF8)
        try { $text = $reader.ReadToEnd() } finally { $reader.Dispose() }
        # The portable payload is self-contained too, but only an installer carries the Installer title.
        if ((Get-Item -LiteralPath $file).VersionInfo.FileDescription -ne 'KillerBench Installer') { throw "$file is not an installer." }
        $kind = if ($archive.GetEntry('coreclr.dll')) { 'Store' } else { 'Installer' }
    }
    finally { $archive.Dispose() }

    $entries = [Collections.Generic.SortedDictionary[string, string]]::new([StringComparer]::Ordinal)
    foreach ($line in $text -split "`r?`n") { if ($line) { $entries.Add(($line -split "`t", 3)[2], $line) } }
    $installed = [Text.UTF8Encoding]::new($false).GetBytes((@($entries.Values | ForEach-Object { "$_`r`n" }) -join ''))
    $sha = [Security.Cryptography.SHA256]::Create()
    try { $digest = [BitConverter]::ToString($sha.ComputeHash($installed)).Replace('-', '') } finally { $sha.Dispose() }
    "$digest`t$($assembly.GetName().Version.ToString(3))`t$kind"
}
