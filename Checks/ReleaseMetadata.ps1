#Requires -Version 5.1
# The version, CHANGELOG and release date checks for test.ps1. release.ps1 makes the same checks, so a
# wrong date turns the tests red before a release starts. Sets $Version, $Tag, $releaseDate,
# $checkOutput and $checkReceipt for the caller.
param([Parameter(Mandatory)][string]$RepositoryRoot)

. (Join-Path $RepositoryRoot 'Checks/ReleaseCheckReceipt.ps1')
$checkOutput = Join-Path $RepositoryRoot 'Checks/bin/Release/net10.0-windows'
$checkReceipt = Join-Path ([Environment]::GetFolderPath('UserProfile')) ('scratch/KillerBench-release-checks/' + (Get-ReleaseCheckDigest @($RepositoryRoot)) + '.json')
Write-Host "`n==> Release metadata preflight..." -ForegroundColor Cyan
$csprojRaw = Get-Content -Path (Join-Path $RepositoryRoot 'KillerBench.csproj') -Raw
if ($csprojRaw -notmatch '<Version>([0-9]+\.[0-9]+\.[0-9]+)</Version>') {
    throw "No <Version>x.y.z</Version> found in KillerBench.csproj"
}
$Version = $Matches[1]
$Tag = "v$Version"
foreach ($field in 'AssemblyVersion', 'FileVersion') {
    if ($csprojRaw -notmatch "<$field>([0-9.]+)</$field>") { throw "No <$field> found in KillerBench.csproj" }
    if ($Matches[1] -ne "$Version.0") {
        throw "KillerBench.csproj <$field> is $($Matches[1]), expected $Version.0"
    }
}
[xml]$cliMetadata = Get-Content -LiteralPath (Join-Path $RepositoryRoot 'Cli\KillerBench.Cli.csproj') -Raw
$cliVersion = [string]$cliMetadata.Project.PropertyGroup.Version
if ($cliVersion -ne $Version) {
    throw "CLI version $cliVersion does not match app version $Version. Update both before releasing."
}
Write-Host "    Version: $Version (tag $Tag)"

$changelog = Get-Content -Path (Join-Path $RepositoryRoot 'CHANGELOG.md') -Raw
if ($changelog -notmatch [regex]::Escape("## [$Version]")) {
    throw "CHANGELOG.md has no [$Version] section"
}
if ($changelog -match ('(?im)^## \[' + [regex]::Escape($Version) + '\] - UNRELEASED\s*$')) {
    throw "CHANGELOG.md section [$Version] is still marked Unreleased"
}
if ($csprojRaw -notmatch '<ReleaseDate>([0-9]{4}-[0-9]{2}-[0-9]{2})</ReleaseDate>') {
    throw "No <ReleaseDate>yyyy-MM-dd</ReleaseDate> found in KillerBench.csproj"
}
$releaseDate = $Matches[1]
if ($changelog -notmatch ('## \[' + [regex]::Escape($Version) + '\] - ([0-9]{4}-[0-9]{2}-[0-9]{2})')) {
    throw "CHANGELOG.md section [$Version] has no yyyy-MM-dd date"
}
if ($releaseDate -ne $Matches[1]) {
    throw "csproj <ReleaseDate> is $releaseDate but CHANGELOG [$Version] is dated $($Matches[1]). Bump the csproj."
}
Write-Host "    Release date: $releaseDate"
