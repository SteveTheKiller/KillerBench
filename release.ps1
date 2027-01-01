#Requires -Version 7
# release.ps1 - releases the KillerBench version named in KillerBench.csproj.
#
#   .\release.ps1                      # the release
#   .\release.ps1 -DryRun              # a rehearsal: everything up to step 9, signed
#   .\release.ps1 -DryRun -SkipSign    # the same without signing
#
# The steps, their messages, the signing and the publishing come from build\kit\ReleaseSteps.ps1, which is the same in
# every Killer app. This file holds what only KillerBench needs. Everything has to be committed and on origin first, and
# nothing leaves this PC before step 10. KillerBench has never refreshed thekiller.net, so step 13 is left out.
#
# No tests run here. test.ps1 does that, and step 2 reads the receipt it saved.
#
# WinGet and Chocolatey are left out on purpose. .github/workflows/winget-release.yml and chocolatey-release.yml start
# by themselves when the release is published, so submitting here too would do it twice.

[CmdletBinding()]
param(
    [switch]$DryRun,
    # SHA1 thumbprint of the code-signing certificate (40 hex characters). Without it the certificate is found by name.
    [string]$CertThumbprint = '',
    [string]$CertName = 'Open Source Developer Stephen Riley',
    [switch]$SkipSign
)

$ErrorActionPreference = 'Stop'
Set-Location -Path $PSScriptRoot
. (Join-Path $PSScriptRoot 'build\kit\ReleaseSteps.ps1')
. (Join-Path $PSScriptRoot 'Checks\ReleaseCheckReceipt.ps1')

# The pages step 8 rewrites, as Git spells them. A rerun accepts an unpushed docs commit that touches only these.
$factFiles = 'README.md', 'bench-landing/index.html'

# Checks\Test-ReleaseArtifactPreflight.ps1 and Checks\Test-ReleaseSourceDelta.ps1 run these functions against made-up
# files and a throwaway repository.
function Assert-ReleaseArtifactVersion([string]$Path, [string]$ExpectedVersion) {
    if (-not [IO.File]::Exists($Path)) { Fail "The build made no $Path." }
    $actual = [Diagnostics.FileVersionInfo]::GetVersionInfo($Path).FileVersion
    if ($actual -ne $ExpectedVersion) { Fail "$([IO.Path]::GetFileName($Path)) says it is file version $actual, not $ExpectedVersion." }
}

function Assert-ReleaseArtifacts([string[]]$Paths, [string]$ExpectedVersion) {
    foreach ($path in $Paths) {
        Assert-ReleaseArtifactVersion $path $ExpectedVersion
        $status = (Get-AuthenticodeSignature -LiteralPath $path).Status
        if ($status -ne [Management.Automation.SignatureStatus]::Valid) { Fail "$([IO.Path]::GetFileName($path)) is not validly signed ($status). DO NOT RELEASE." }
    }
}

function Get-ReleaseChecksumLines([string[]]$Paths) {
    foreach ($path in $Paths) { "$([IO.Path]::GetFileName($path).PadRight(24)) $((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash)" }
}

# The tagged commit may differ from the one the apps were built from only by the pages step 8 writes.
function Assert-ReleaseSourceDelta([string]$Repository, [string]$Built, [string]$Released, [string[]]$FactFiles) {
    if ($Built -eq $Released) { return }
    git -C $Repository merge-base --is-ancestor $Built $Released
    if ($LASTEXITCODE -ne 0) { Fail "The release commit $Released does not follow the built commit $Built. Rebuild the release." }
    $changed = @(git -C $Repository diff --name-only --no-renames $Built $Released)
    if ($LASTEXITCODE -ne 0) { Fail 'Could not compare the built commit with the release commit. Rebuild the release.' }
    $other = @($changed | Where-Object { $_ -cnotin $FactFiles })
    if ($other.Count) { Fail "The source changed after the build ($($other -join ', ')). Rebuild the release." }
}

# ---------------------------------------------------------------------------------------------------------------------
Step 1    # Reading the version and options
Assert-ReleaseOptions -DryRun:$DryRun -SkipSign:$SkipSign
$csproj = Get-Content -Path 'KillerBench.csproj' -Raw
if ($csproj -notmatch '<Version>([0-9]+\.[0-9]+\.[0-9]+)</Version>') { Fail 'KillerBench.csproj has no <Version>x.y.z</Version>.' }
$Version = $Matches[1]
$Tag = "v$Version"
$fileVersion = "$Version.0"
if ($csproj -notmatch '<ReleaseDate>([0-9]{4}-[0-9]{2}-[0-9]{2})</ReleaseDate>') { Fail 'KillerBench.csproj has no <ReleaseDate>yyyy-MM-dd</ReleaseDate>.' }
$projectDate = $Matches[1]
Write-Host "    KillerBench $Tag"

# ---------------------------------------------------------------------------------------------------------------------
Step 2    # Quick checks
$repo = Assert-ReleaseRepository -Version $Version -FactFiles $factFiles
# KillerBench keeps its own receipt. It also covers the test build. One that is over 24 hours old, or from before the last
# code change, only prints a note, as in the other apps. Without a passed run the release still stops.
$checkReceipt = Join-Path ([Environment]::GetFolderPath('UserProfile')) "scratch\KillerBench-release-checks\$(Get-ReleaseCheckDigest @($PSScriptRoot)).json"
try { $oldTests = Assert-ReleaseCheckReceipt $PSScriptRoot (Join-Path $PSScriptRoot 'Checks/bin/Release/net10.0-windows') $checkReceipt }
catch { Fail $_.Exception.Message }
if ($oldTests) { Write-Host "    NOTE: $oldTests`n    The release goes on." -ForegroundColor Yellow }
else { Write-Host '    test.ps1 passed for this source' }
if (-not $SkipSign) { Assert-SimplySign }

foreach ($field in 'AssemblyVersion', 'FileVersion') {
    if ($csproj -notmatch "<$field>([0-9.]+)</$field>") { Fail "KillerBench.csproj has no <$field>." }
    if ($Matches[1] -ne $fileVersion) { Fail "KillerBench.csproj says <$field> is $($Matches[1]), but <Version> needs $fileVersion." }
}
[xml]$cliProject = Get-Content -Path 'Cli\KillerBench.Cli.csproj' -Raw
$cliVersion = [string]$cliProject.Project.PropertyGroup.Version
if ($cliVersion -ne $Version) { Fail "Cli\KillerBench.Cli.csproj says $cliVersion, but KillerBench.csproj says $Version." }

# The Linux command line and the helper read their version from their own projects. The window reads KillerBench.csproj.
foreach ($project in 'Cli.Linux\KillerBench.Cli.Linux.csproj', 'Helper.Linux\KillerBench.Helper.Linux.csproj') {
    if ((Get-Content -Path $project -Raw) -notmatch '<Version>([0-9]+\.[0-9]+\.[0-9]+)</Version>') { Fail "$project has no <Version>." }
    if ($Matches[1] -ne $Version) { Fail "$project says $($Matches[1]), but KillerBench.csproj says $Version." }
}
if (-not (Get-Command wsl -ErrorAction SilentlyContinue)) { Fail 'WSL is needed to build the Linux packages.' }

# The package repository publishes after the release is public, so its login and key are checked now.
$packageRepo = Join-Path (Split-Path $PSScriptRoot -Parent) 'killertools-apt'
try { & (Join-Path $packageRepo 'Test-PublishReady.ps1') }
catch { Fail "packages.killertools.net could not be published: $($_.Exception.Message)" }

$storeScript = Join-Path (Split-Path $PSScriptRoot -Parent) 'KillerHarness\scripts\StoreUpdate.ps1'
$storeProductId = 'dd3621db-24f6-4891-884c-f32f3d9582e0'
if (-not $SkipSign) {
    # SHA256SUMS.txt is signed with the package key. This looks only for the names and never reads the passphrase.
    $packageKey = '4E56189FB92F45E209477D2434EB09426BAF83A0'
    if (-not (cmdkey /list | Select-String -SimpleMatch 'KillerTools.PackageSigningPassphrase')) {
        Fail 'KillerTools.PackageSigningPassphrase is not in Credential Manager, so SHA256SUMS.txt cannot be signed.'
    }
    $packageSecret = & wsl.exe --exec gpg --batch --list-secret-keys --with-colons $packageKey | Out-String
    if ($LASTEXITCODE -ne 0 -or $packageSecret -notmatch $packageKey) { Fail 'WSL has no package signing key, so SHA256SUMS.txt cannot be signed.' }
    Write-Host '    The package signing key is ready'

    if (-not (Test-Path -LiteralPath $storeScript)) { Fail "The Store updater is missing: $storeScript" }
    & pwsh -NoProfile -ExecutionPolicy Bypass -File $storeScript -App KillerBench -Status -StoreProductId $storeProductId
    if ($LASTEXITCODE -ne 0) { Fail 'The Microsoft Store is not ready for a submission.' }
}

# ---------------------------------------------------------------------------------------------------------------------
Step 3    # Text and package checks
# test.ps1 checks the translations and the packages.
Assert-ReleaseDate -Version $Version -ReleaseDate $projectDate | Out-Null
$notesFile = Join-Path $env:TEMP "KillerBench-$Version-notes.md"
Save-ReleaseNotes -Version $Version -Path $notesFile -Extra @('', (
    'KillerBench.exe installs the app and checks for the .NET 10 Desktop Runtime (x64). KillerBench-Portable.exe runs ' +
    'without installing and carries its own runtime. killerbench-cli.exe requires the .NET 10 Runtime (x64). The ' +
    'Linux packages need no .NET, and only the .deb and the .rpm can make repairs that need an administrator. The ' +
    "complete GPLv3 source for this release is attached as KillerBench-$Version-src.zip."))

# A page can say an old number of languages. That is worth a warning, not a stop.
$languages = @(Get-ChildItem 'Strings' -Filter '*.xaml').Count
$numberWords = @{ seventeen = 17; eighteen = 18; nineteen = 19; twenty = 20; thirty = 30 }
$digits = 'one', 'two', 'three', 'four', 'five', 'six', 'seven', 'eight', 'nine'
foreach ($i in 0..8) { $numberWords["twenty-$($digits[$i])"] = 21 + $i }
foreach ($hit in Select-String -Path 'README.md', 'bench-landing\index.html', 'bench-landing\about.html' -Pattern '(?i)\b([\w-]+)\s+(?:interface\s+)?languages\b' -AllMatches) {
    foreach ($match in $hit.Matches) {
        $word = $match.Groups[1].Value.ToLowerInvariant()
        $claimed = if ($numberWords.ContainsKey($word)) { $numberWords[$word] } elseif ($word -match '^\d+$') { [int]$word } else { $languages }
        if ($claimed -ne $languages) { Write-Host "WARNING: $($hit.Filename):$($hit.LineNumber) says '$($match.Value)', but $languages languages ship." -ForegroundColor Yellow }
    }
}

# ---------------------------------------------------------------------------------------------------------------------
Step 4    # Building the Windows app
# The installer uses the .NET Desktop Runtime on the PC. The portable and Store copies carry their own.
$packageBuild = Join-Path $PSScriptRoot 'Packaging\build-packages.ps1'
$packageDir = Join-Path $PSScriptRoot 'bin\Release\net10.0-windows'
$outDir = Join-Path $PSScriptRoot 'bin\Release\release'
$installer = Join-Path $outDir 'KillerBench.exe'
$portable = Join-Path $outDir 'KillerBench-Portable.exe'
$storeSetup = Join-Path $outDir 'KillerBench-Store.exe'
$cli = Join-Path $outDir 'killerbench-cli.exe'
$exes = @($installer, $portable, $storeSetup, $cli)
function Copy-Packages {
    foreach ($exe in $installer, $portable, $storeSetup) { Copy-Item -LiteralPath (Join-Path $packageDir "publish\$(Split-Path $exe -Leaf)") -Destination $exe -Force }
}

pwsh -NoProfile -ExecutionPolicy Bypass -File $packageBuild
if ($LASTEXITCODE -ne 0) { Fail 'The package build failed.' }
Substep 'Command line'
$cliDir = Join-Path $PSScriptRoot 'Cli\bin\Release\net10.0\publish\single-file-win-x64'
dotnet publish 'Cli\KillerBench.Cli.csproj' -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true `
    -p:DebugType=none -p:DebugSymbols=false -o $cliDir --nologo -v quiet
if ($LASTEXITCODE -ne 0) { Fail 'The command line build failed.' }

[IO.Directory]::CreateDirectory($outDir) | Out-Null
Copy-Packages
Copy-Item -LiteralPath (Join-Path $cliDir 'killerbench-cli.exe') -Destination $cli -Force
$license = Join-Path $outDir 'LICENSE.txt'
Copy-Item -LiteralPath 'LICENSE.txt' -Destination $license -Force
foreach ($exe in $exes) { Assert-ReleaseArtifactVersion $exe $fileVersion }
Write-Host "    Four exes at file version $fileVersion"

# ---------------------------------------------------------------------------------------------------------------------
Step 5    # Signing and verifying
if ($SkipSign) {
    Write-Host '    -SkipSign: the exes are NOT signed. Do not release this build.' -ForegroundColor Red
} else {
    $sign = @{ Url = 'https://killerbench.net'; CertThumbprint = $CertThumbprint; CertName = $CertName }
    # The packages check their files against hashes, so KillerBench's own files are signed first and packed again. Other
    # publishers' files keep their own signatures.
    Substep 'The files inside the packages'
    foreach ($package in 'installer-package', 'portable-package', 'store-package') {
        foreach ($name in 'KillerBench.exe', 'KillerBench.dll', 'KillerBench.Engine.dll', 'KillerBench.Engine.Core.dll', 'KillerBench.Engine.Windows.dll') {
            $file = Join-Path $packageDir "$package\payload\$name"
            if (-not (Test-Path -LiteralPath $file)) { Fail "The package is missing $file." }
            Invoke-CodeSign -Path $file -Description 'KillerBench Application' @sign
        }
    }
    pwsh -NoProfile -ExecutionPolicy Bypass -File $packageBuild -RepackOnly -RequireSignature
    if ($LASTEXITCODE -ne 0) { Fail 'Packing the signed files failed.' }
    Copy-Packages

    Substep 'The downloads'
    Invoke-CodeSign -Path $installer -Description 'KillerBench' @sign
    Invoke-CodeSign -Path $portable -Description 'KillerBench Portable' @sign
    Invoke-CodeSign -Path $storeSetup -Description 'KillerBench' @sign
    Invoke-CodeSign -Path $cli -Description 'KillerBench CLI' @sign
    Assert-ReleaseArtifacts $exes $fileVersion
}
# The app itself has no way to start without a window. The command line proves the shared engine loads.
$help = @(& $cli --help 2>&1)
if ($LASTEXITCODE -ne 0) { Fail "killerbench-cli --help failed with exit code $LASTEXITCODE." }
Write-Host "    killerbench-cli --help returned $($help.Count) lines"

# ---------------------------------------------------------------------------------------------------------------------
Step 6    # Building the other packages
# Their names carry no version, so the links on the site never go stale.
Substep 'Linux'
try { & (Join-Path $PSScriptRoot 'build\package-linux.ps1') -Version $Version -OutputDir $outDir }
catch { Fail $_.Exception.Message }
$deb = Join-Path $outDir 'KillerBench-linux-amd64.deb'
$rpm = Join-Path $outDir 'KillerBench-linux-x86_64.rpm'
$tgz = Join-Path $outDir 'KillerBench-linux-x86_64.tar.gz'
$appImage = Join-Path $outDir 'KillerBench-x86_64.AppImage'
$linux = @($deb, $rpm, $tgz, $appImage)
foreach ($file in $linux) { if (-not (Test-Path $file)) { Fail "This package was not made: $file" } }

# ---------------------------------------------------------------------------------------------------------------------
Step 7    # Source zip and checksums
# The landing site is left out: it isn't app source, and the exes' own hashes on it can't be right inside the source
# they are built from.
$srcZip = Join-Path $outDir "KillerBench-$Version-src.zip"
Save-SourceZip -Name 'KillerBench' -Version $Version -Commit $repo.Commit -Path $srcZip -Exclude 'bench-landing'
# The first line names the release, so an older signed list can't pass for a new one.
$sumsLines = @("Version  $Version") + @(Get-ReleaseChecksumLines ($exes + $linux + $srcZip))
$sumsFile = Join-Path $outDir 'SHA256SUMS.txt'
Set-Content -Path $sumsFile -Encoding ascii -Value ($sumsLines -join "`r`n")
Write-Host "    $($sumsLines -join "`n    ")"
$assets = $exes + $linux + @($license, $srcZip) + @(Save-SumsSignature $sumsFile -SkipSign:$SkipSign)

# ---------------------------------------------------------------------------------------------------------------------
Step 8    # README and landing page facts
$pages = [ordered]@{}
foreach ($page in $factFiles) { $pages[$page] = [IO.File]::ReadAllText((Join-Path $PSScriptRoot $page)) }
$readme, $index = $factFiles
$pages[$readme] = Edit-SiteFact $pages[$readme] 'releases/download/v[0-9]+\.[0-9]+\.[0-9]+/KillerBench-[0-9]+\.[0-9]+\.[0-9]+-src\.zip' `
    "releases/download/$Tag/KillerBench-$Version-src.zip" 'the source link in README.md'

# The list between the two markers is written whole, so a download that comes or goes never leaves an old row behind.
function Get-SumRow([string]$Path, [string]$Label) {
    $hash = (Get-FileHash $Path -Algorithm SHA256).Hash.ToLowerInvariant()
    $size = [string]::Format([cultureinfo]::InvariantCulture, '{0:N2} MB', ((Get-Item -LiteralPath $Path).Length / 1MB))
    '<div class="sum"><span class="sum-file">' + (Split-Path $Path -Leaf) + '</span><span class="sum-meta">' + $Label + ', ' + $size +
        '</span><span class="v hash">' + $hash.Substring(0, 32) + '<br>' + $hash.Substring(32, 32) + '</span></div>'
}
$sumRows = @(
    Get-SumRow $installer 'Windows 10/11 x64'
    Get-SumRow $portable 'Windows 10/11 x64, portable'
    Get-SumRow $storeSetup 'Windows 10/11 x64, Store installer'
    Get-SumRow $cli 'Windows x64, command line'
    Get-SumRow $deb 'Debian, Ubuntu x64'
    Get-SumRow $rpm 'Fedora, openSUSE Leap 16 x64'
    Get-SumRow $tgz 'Any Linux x64'
    Get-SumRow $appImage 'Any Linux x64, no install'
    Get-SumRow $srcZip 'Source code'
) -join "`n"
$pages[$index] = Edit-SiteFact $pages[$index] '(?s)(<!-- sums: release\.ps1 writes this list -->\r?\n).*?(\r?\n<!-- /sums -->)' ('${1}' + $sumRows.Replace('$', '$$') + '${2}') 'the checksums list in index.html'
$pages[$index] = Edit-SiteFact $pages[$index] '(<p class="sums-ver">)KillerBench v[0-9]+\.[0-9]+\.[0-9]+' ('${1}' + "KillerBench $Tag") 'the checksums version in index.html'
$commit = Save-ReleaseFacts -Version $Version -Commit $repo.Commit -Pages $pages -DryRun:$DryRun
Assert-ReleaseSourceDelta $PSScriptRoot $repo.Commit $commit $factFiles

# ---------------------------------------------------------------------------------------------------------------------
Step 9    # Last stop before publishing
Stop-Rehearsal -Name 'KillerBench' -Version $Version -Assets $assets -DryRun:$DryRun

# ---------------------------------------------------------------------------------------------------------------------
Step 10    # Pushing the commits and the tag
Publish-Commits -Name 'KillerBench' -Version $Version -Branch $repo.Branch -Commit $commit

# ---------------------------------------------------------------------------------------------------------------------
Step 11    # Creating the GitHub release
New-GitHubRelease -Name 'KillerBench' -Version $Version -NotesFile $notesFile -Assets $assets

# ---------------------------------------------------------------------------------------------------------------------
Step 12    # Adding the Linux packages to packages.killertools.net
$publishPackages = Join-Path $packageRepo 'Publish-Release.ps1'
Invoke-AfterRelease -What 'packages.killertools.net' -Retry "& '$publishPackages' -Repo KillerBench -Tag $Tag -Deb '$deb' -Rpm '$rpm'" -Action {
    & $publishPackages -Repo KillerBench -Tag $Tag -Deb $deb -Rpm $rpm
}

# ---------------------------------------------------------------------------------------------------------------------
Step 14    # Submitting to the Microsoft Store
# The Store downloads the installer from killerbench.net/store, which serves it from the GitHub release. The updater
# also sends the listing texts.
Invoke-AfterRelease -What 'The Microsoft Store submission' -Retry "& '$storeScript' -App KillerBench -Version $Version -StoreProductId $storeProductId -Submit" -Action {
    & pwsh -NoProfile -ExecutionPolicy Bypass -File $storeScript -App KillerBench -Version $Version -StoreProductId $storeProductId -Submit
    if ($LASTEXITCODE -ne 0) { throw "StoreUpdate.ps1 ended with exit code $LASTEXITCODE" }
}

# ---------------------------------------------------------------------------------------------------------------------
Step 15    # What is live, and what is left
Show-ReleaseResult -Name 'KillerBench' -Version $Version -Url "https://github.com/SteveTheKiller/KillerBench/releases/tag/$Tag" -Live @(
    'WinGet and Chocolatey started by themselves on GitHub. A failure shows on the Actions tab. To start one again:'
    "  gh workflow run winget-release.yml --repo SteveTheKiller/KillerBench -f tag=$Tag"
    "  gh workflow run chocolatey-release.yml --repo SteveTheKiller/KillerBench -f tag=$Tag"
) -ByHand "Upload the landing page to Cloudflare Pages:  $PSScriptRoot\bench-landing"
