# test.ps1 - the release readiness tests, run before release.ps1.
# Works in Windows PowerShell 5.1 and PowerShell 7.
#
#   .\test.ps1
#
# This runs the version and date checks, translations, license copies, the package vulnerability
# audit, the Release build and the non-UI checks. A green run saves a 24-hour receipt for the exact
# source and test binaries. release.ps1 runs no tests and only reads that receipt.
#
# The UI suites need an isolated desktop and stay a separate step.

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Set-Location -Path $PSScriptRoot

$solution   = Join-Path $PSScriptRoot 'KillerBench.slnx'
$checksProj = Join-Path $PSScriptRoot 'Checks\KillerBench.Checks.csproj'

function Find-Python {
    foreach ($candidate in @('py', 'python', 'python3')) {
        $cmd = Get-Command $candidate -ErrorAction SilentlyContinue
        if ($cmd) { return $cmd.Source }
    }
    throw "Python 3 was not found. It is needed for check-license.py."
}

function Read-StringMap([string]$Path) {
    [xml]$document = Get-Content -Path $Path -Raw -Encoding UTF8
    $map = @{}
    foreach ($node in $document.ResourceDictionary.ChildNodes) {
        if ($node.NodeType -ne [System.Xml.XmlNodeType]::Element) { continue }
        $key = $node.GetAttribute('Key', 'http://schemas.microsoft.com/winfx/2006/xaml')
        if ($key) { $map[$key] = [string]$node.InnerText }
    }
    return $map
}

try {
    # --- 1. Release metadata ---
    . (Join-Path $PSScriptRoot 'Checks/ReleaseMetadata.ps1') -RepositoryRoot $PSScriptRoot

    if ([IO.File]::Exists($checkReceipt)) { [IO.File]::Delete($checkReceipt) }
    $sourceBeforeChecks = Get-ReleaseCheckSnapshot $PSScriptRoot $checkOutput

    # --- 2. Translation parity ---
    # Every localization must carry the complete English key set with matching placeholders, or a
    # translation loads fine and then throws when string.Format is handed a value it dropped.
    Write-Host "`n==> Checking translations..." -ForegroundColor Cyan
    $stringsDir = Join-Path $PSScriptRoot 'Strings'
    $englishStrings = Read-StringMap (Join-Path $stringsDir 'en-US.xaml')
    if ($englishStrings.Count -eq 0) { throw "English translation file contains no resource keys." }
    $localeFiles = @(Get-ChildItem $stringsDir -Filter '*.xaml')
    foreach ($localeFile in $localeFiles) {
        if ($localeFile.Name -eq 'en-US.xaml') { continue }
        $localized = Read-StringMap $localeFile.FullName
        $missing = @($englishStrings.Keys | Where-Object { -not $localized.ContainsKey($_) })
        # A language whose word is too long for a key of the F1 keyboard map has a shorter one in <name>_Key.
        $extra   = @($localized.Keys | Where-Object { -not $englishStrings.ContainsKey($_) -and -not ($_ -cmatch '_Key$' -and $englishStrings.ContainsKey(($_ -creplace '_Key$'))) })
        $empty   = @($localized.Keys | Where-Object { [string]::IsNullOrWhiteSpace($localized[$_]) })
        $placeholderMismatch = @()
        foreach ($key in $englishStrings.Keys) {
            if (-not $localized.ContainsKey($key)) { continue }
            $englishPlaceholders = @([regex]::Matches($englishStrings[$key], '\{\d+(?::[^}]*)?\}') |
                ForEach-Object Value | Sort-Object)
            $localizedPlaceholders = @([regex]::Matches($localized[$key], '\{\d+(?::[^}]*)?\}') |
                ForEach-Object Value | Sort-Object)
            if ([string]::Join('|', $englishPlaceholders) -ne [string]::Join('|', $localizedPlaceholders)) {
                $placeholderMismatch += $key
            }
        }
        if ($missing.Count -or $extra.Count -or $empty.Count -or $placeholderMismatch.Count) {
            if ($missing.Count)             { Write-Host "    missing: $($missing -join ', ')" -ForegroundColor Yellow }
            if ($extra.Count)               { Write-Host "    extra:   $($extra -join ', ')" -ForegroundColor Yellow }
            if ($empty.Count)               { Write-Host "    empty:   $($empty -join ', ')" -ForegroundColor Yellow }
            if ($placeholderMismatch.Count) { Write-Host "    placeholders: $($placeholderMismatch -join ', ')" -ForegroundColor Yellow }
            throw "$($localeFile.Name) is incomplete: missing=$($missing.Count), extra=$($extra.Count), empty=$($empty.Count), placeholder mismatches=$($placeholderMismatch.Count)"
        }
    }
    Write-Host "    Translations OK: $($englishStrings.Count) keys across $($localeFiles.Count) languages" -ForegroundColor Green

    # --- 3. License copies and publish declarations ---
    Write-Host "`n==> Checking license copies..." -ForegroundColor Cyan
    $python = Find-Python
    & $python (Join-Path $PSScriptRoot 'check-license.py')
    if ($LASTEXITCODE -ne 0) { throw "check-license.py failed." }

    # --- 4. Vulnerability audit ---
    Write-Host "`n==> Auditing package vulnerabilities..." -ForegroundColor Cyan
    $auditOutput = @(dotnet list $solution package --vulnerable --include-transitive 2>&1)
    $auditExitCode = $LASTEXITCODE
    $auditText = ($auditOutput | Out-String).TrimEnd()
    if ($auditText) { Write-Host $auditText }
    if ($auditExitCode -ne 0) { throw "Package vulnerability audit failed to run." }
    if ($auditText -match '(?i)has the following vulnerable packages') {
        throw "Vulnerable packages were found. Update them before releasing."
    }

    # --- 5. Build and non-UI checks ---
    Write-Host "`n==> Building the solution..." -ForegroundColor Cyan
    dotnet build $solution -c Release --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw "Release build failed." }
    Write-Host "`n==> Running non-UI checks..." -ForegroundColor Cyan
    $beforeChecks = Get-ReleaseCheckSnapshot $PSScriptRoot $checkOutput
    if ($sourceBeforeChecks.SourceHash -ne $beforeChecks.SourceHash) { throw 'Release source changed during validation. Run .\test.ps1 again.' }
    dotnet run --project $checksProj -c Release --no-build
    if ($LASTEXITCODE -ne 0) { throw "Non-UI checks failed. Fix them before releasing." }
    Save-ReleaseCheckReceipt $PSScriptRoot $checkOutput $checkReceipt $beforeChecks
    Write-Host "    Non-UI checks passed" -ForegroundColor Green
    Write-Host "    Verification receipt: $checkReceipt"
} catch {
    Write-Host ""
    Write-Host "RED: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}

Write-Host ""
Write-Host "GREEN: run .\release.ps1 to release. It runs no tests." -ForegroundColor Green
exit 0
