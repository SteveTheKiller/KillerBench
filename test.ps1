# test.ps1 - the release readiness tests, run before release.ps1.
# Works in Windows PowerShell 5.1 and PowerShell 7.
#
#   .\test.ps1
#
# This runs release.ps1 -ChecksOnly: translations, license copies, the package vulnerability audit,
# the Release build and the non-UI checks. A green run saves a 24-hour receipt for the exact source
# and test binaries, so the real release reuses it with:
#
#   .\release.ps1 -UseVerifiedChecks
#
# The UI suites need an isolated desktop and stay a separate step.

Set-Location -Path $PSScriptRoot

try {
    & (Join-Path $PSScriptRoot 'release.ps1') -ChecksOnly
} catch {
    Write-Host ""
    Write-Host "RED: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}

Write-Host ""
Write-Host "GREEN: run .\release.ps1 -UseVerifiedChecks to release with these results." -ForegroundColor Green
exit 0
