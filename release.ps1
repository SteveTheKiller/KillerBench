#Requires -Version 5.1
<#
.SYNOPSIS
    KillerBench release script: check, build, sign, verify, bundle source, and publish.
.DESCRIPTION
    1. Preflight: version sources, CHANGELOG date, ReleaseDate, a clean default branch that
       matches origin, and the Microsoft Store sign-in.
    2. Confirms that test.ps1 passed for this exact source. This script runs no tests itself.
    3. Builds the installer (KillerBench.exe) and portable (KillerBench-Portable.exe) packages with
       Packaging\build-packages.ps1, and publishes the CLI as a framework-dependent win-x64
       single-file executable. The installer checks for the .NET 10 Desktop Runtime; the portable
       package carries its own runtime.
    4. Signs the first-party payload files, repacks both packages so they verify the signed bytes,
       then signs the installer, portable and CLI executables, retrying the timestamp across three
       TSA endpoints, and runs "signtool verify /pa /v" as a post-sign gate.
    5. Builds the GPLv3 source archive from the exact tagged commit. Source always ships
       with the app.
    6. Writes SHA256SUMS.txt, extracts release notes from the CHANGELOG, tags, and creates
       the GitHub release.

    Publishing the GitHub release triggers the WinGet Release and Chocolatey Release workflows.
    Each channel has one submission path and can be retried independently by release tag.
    The script then submits the same version to the Microsoft Store.

.PARAMETER CertThumbprint
    Preferred. SHA1 thumbprint of the code-signing certificate (40 hex chars, no spaces).
    Run: Get-ChildItem Cert:\CurrentUser\My | Select Thumbprint, Subject

.PARAMETER CertName
    Fallback. CN (Subject) of the certificate in the Windows cert store.
    Ignored when CertThumbprint is supplied.

.PARAMETER SkipSign
    Skip signing for local test builds. Only allowed with -DryRun.

.PARAMETER DryRun
    Build and validate without committing, tagging, or publishing. Requires the README source
    link to already point at this version so the archive can match the prospective tag commit.

.PARAMETER PublishOnly
    Skip build and sign and publish the artifacts already in the release folder
    (use after a completed normal run, so the signed executables are not rebuilt).
    Requires the existing source archive to match the commit being tagged.

.PARAMETER ArtifactPreflightOnly
    Read existing executable versions, signatures, and SHA256 hashes, then return without
    building, signing, changing files, invoking Git, or publishing.

.PARAMETER ArtifactDirectory
    Optional artifact folder for -ArtifactPreflightOnly. Normal releases use the fixed release folder.

.PARAMETER SourceDeltaOnly
    Check that -ReleaseCommit differs from -BuildCommit only by the README source-link change in
    -SourceRepository, then return. Used by Checks\Test-ReleaseSourceDelta.ps1.

.EXAMPLE
    .\release.ps1 -DryRun -SkipSign
.EXAMPLE
    .\release.ps1 -CertThumbprint "AABBCC..."
.EXAMPLE
    .\release.ps1 -CertName "Open Source Developer Stephen Riley"
#>
param(
    [string]$CertThumbprint = "",
    [string]$CertName       = "Open Source Developer Stephen Riley",
    [switch]$SkipSign,
    [switch]$DryRun,
    [switch]$PublishOnly,
    [switch]$ArtifactPreflightOnly,
    [string]$ArtifactDirectory = "",
    [switch]$SourceDeltaOnly,
    [string]$SourceRepository = "",
    [string]$BuildCommit = "",
    [string]$ReleaseCommit = ""
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

if ($SkipSign -and -not $DryRun) {
    throw "-SkipSign is only allowed with -DryRun. Unsigned artifacts cannot be published."
}

$proj        = Join-Path $PSScriptRoot "KillerBench.csproj"
$solution    = Join-Path $PSScriptRoot "KillerBench.slnx"
$cliProj     = Join-Path $PSScriptRoot "Cli\KillerBench.Cli.csproj"
$checksProj  = Join-Path $PSScriptRoot "Checks\KillerBench.Checks.csproj"
$packageBuild = Join-Path $PSScriptRoot "Packaging\build-packages.ps1"
$packageDir  = Join-Path $PSScriptRoot "bin\Release\net10.0-windows\publish"
$payloadDirs = @(
    (Join-Path $PSScriptRoot "bin\Release\net10.0-windows\installer-package\payload"),
    (Join-Path $PSScriptRoot "bin\Release\net10.0-windows\portable-package\payload"),
    (Join-Path $PSScriptRoot "bin\Release\net10.0-windows\store-package\payload")
)
$firstPartyNames = @('KillerBench.exe', 'KillerBench.dll', 'KillerBench.Engine.dll', 'KillerBench.Engine.Core.dll', 'KillerBench.Engine.Windows.dll')
$cliDir      = Join-Path $PSScriptRoot "Cli\bin\Release\net10.0\publish\single-file-win-x64"
$releaseDir  = Join-Path $PSScriptRoot "bin\Release\release"
if ($ArtifactDirectory) {
    if (-not $ArtifactPreflightOnly) { throw "-ArtifactDirectory is only available with -ArtifactPreflightOnly." }
    $releaseDir = [IO.Path]::GetFullPath($ArtifactDirectory)
}
if (($SourceRepository -or $BuildCommit -or $ReleaseCommit) -and -not $SourceDeltaOnly) {
    throw "-SourceRepository, -BuildCommit and -ReleaseCommit are only available with -SourceDeltaOnly."
}
# Records the commit the signed binaries were built from, so publication can prove the archive matches them.
$provenancePath = Join-Path $releaseDir 'build-provenance.json'
$desktopExe  = Join-Path $releaseDir "KillerBench.exe"
$portableExe = Join-Path $releaseDir "KillerBench-Portable.exe"
# The Microsoft Store installer carries its own .NET runtime; the Store downloads it through killerbench.net/store.
$storeExe    = Join-Path $releaseDir "KillerBench-Store.exe"
$cliExe      = Join-Path $releaseDir "killerbench-cli.exe"
$licenseOut  = Join-Path $releaseDir "LICENSE.txt"
$releaseExecutables = @(
    @{ Path = $desktopExe;  Description = 'KillerBench' },
    @{ Path = $portableExe; Description = 'KillerBench Portable' },
    @{ Path = $storeExe;    Description = 'KillerBench' },
    @{ Path = $cliExe;      Description = 'KillerBench CLI' }
)
$releaseExecutablePaths = @($releaseExecutables | ForEach-Object { $_.Path })

# TSA endpoints, tried in order; first success wins.
$tsaList = @(
    "http://timestamp.digicert.com",
    "http://timestamp.sectigo.com",
    "http://ts.ssl.com"
)

# Resolve the repo's default branch instead of hardcoding it, so the same script works across
# the Killer family. origin/HEAD can go stale, so a candidate is only accepted if it still
# exists on the remote. Order: origin/HEAD, then main, then master.
function Get-DefaultBranch {
    $remoteHeads = @(git ls-remote --heads origin 2>$null) |
        ForEach-Object { ($_ -split '\s+')[-1] -replace '^refs/heads/', '' }
    if (-not $remoteHeads) { return $null }

    $candidates = @()
    $originHead = git symbolic-ref --quiet refs/remotes/origin/HEAD 2>$null
    if ($originHead) { $candidates += (($originHead -replace '^refs/remotes/origin/', '').Trim()) }
    foreach ($c in @('main', 'master')) { if ($candidates -notcontains $c) { $candidates += $c } }

    foreach ($c in $candidates) {
        if ($c -and $remoteHeads -contains $c) { return $c }
    }
    return $null
}

function Assert-CleanSyncedBranch {
    $defaultBranch = Get-DefaultBranch
    if (-not $defaultBranch) { throw "Could not determine the default branch from origin" }
    $branch = git rev-parse --abbrev-ref HEAD
    if ($LASTEXITCODE -ne 0) { throw "Could not read the current branch" }
    if ($branch.Trim() -ne $defaultBranch) { throw "On branch '$branch', expected $defaultBranch" }
    $dirty = git status --porcelain
    if ($LASTEXITCODE -ne 0) { throw "Could not read the working tree status" }
    if ($dirty) { throw "Working tree is not clean. Commit your changes first:`n$($dirty -join "`n")" }
    git fetch origin $defaultBranch --quiet
    if ($LASTEXITCODE -ne 0) { throw "Could not fetch origin/$defaultBranch; cannot verify release source" }
    $localHead = (git rev-parse HEAD).Trim()
    $remoteHead = (git rev-parse "refs/remotes/origin/$defaultBranch").Trim()
    if ($localHead -ne $remoteHead) {
        throw "Local $defaultBranch and origin/$defaultBranch differ. The published source must match the release. Push or pull first."
    }
    return $defaultBranch
}

function Assert-ReleaseArtifactVersion([string]$Path, [string]$ExpectedVersion) {
    if (-not [IO.File]::Exists($Path)) { throw "Release artifact not found at: $Path" }
    $actual = [Diagnostics.FileVersionInfo]::GetVersionInfo($Path).FileVersion
    if ($actual -ne $ExpectedVersion) {
        throw "Release artifact $([IO.Path]::GetFileName($Path)) is file version $actual, expected $ExpectedVersion. Rebuild before publishing."
    }
}

function Assert-ExistingReleaseArtifacts([string[]]$Paths, [string]$ExpectedVersion) {
    foreach ($artifact in $Paths) {
        Assert-ReleaseArtifactVersion $artifact $ExpectedVersion
        $signature = Get-AuthenticodeSignature -LiteralPath $artifact
        if ($signature.Status -ne [System.Management.Automation.SignatureStatus]::Valid) {
            throw "Existing artifact $artifact is not validly signed. Run a full release."
        }
    }
}

function Get-ReleaseArtifactHashes([string[]]$Paths) {
    $hashes = @{}
    foreach ($artifact in $Paths) {
        $hashes[[IO.Path]::GetFileName($artifact)] = (Get-FileHash -LiteralPath $artifact -Algorithm SHA256).Hash
    }
    return $hashes
}

function Get-ReleaseChecksumLines([string[]]$Paths, [hashtable]$Hashes) {
    foreach ($artifact in $Paths) {
        $name = [IO.Path]::GetFileName($artifact)
        Write-Output "$($name.PadRight(24)) $($Hashes[$name])"
    }
}

function Assert-ReleaseChecksums([string]$Path, [string[]]$Lines) {
    $sumsRaw = Get-Content -LiteralPath $Path -Raw
    foreach ($line in $Lines) {
        $parts = $line -split '\s+'
        $pattern = '(?im)^' + [regex]::Escape($parts[0]) + '\s+' + [regex]::Escape($parts[1]) + '\s*$'
        if ($sumsRaw -notmatch $pattern) {
            throw "SHA256SUMS.txt does not match $($parts[0]). Run a full release build before publishing."
        }
    }
}

# The binaries are built from one commit. The tagged source archive may differ from it only by the
# README source-link commit this script makes; anything else means the archive is not the built source.
function Assert-ReleaseSourceDelta([string]$Repository, [string]$Built, [string]$Released) {
    if ($Built -notmatch '^[0-9a-f]{40}$' -or $Released -notmatch '^[0-9a-f]{40}$') { throw "Build or release commit is not a full commit id. Rebuild the release." }
    if ($Built -eq $Released) { return }
    & git -C $Repository merge-base --is-ancestor $Built $Released
    if ($LASTEXITCODE -ne 0) { throw "Release commit $Released does not descend from the built commit $Built. Rebuild the release artifacts." }
    $changed = @(& git -C $Repository diff --name-only $Built $Released)
    if ($LASTEXITCODE -ne 0) { throw "Could not compare the built and release commits. Rebuild the release artifacts." }
    if ($changed.Count -ne 1 -or $changed[0] -ne 'README.md') {
        throw "Product source changed after the build ($($changed -join ', ')). Rebuild the release artifacts from $Released."
    }
}

if ($SourceDeltaOnly) {
    Assert-ReleaseSourceDelta $SourceRepository $BuildCommit $ReleaseCommit
    Write-Host 'PASS: release source matches the built source.'
    return
}

if ($ArtifactPreflightOnly) {
    [xml]$metadata = Get-Content -LiteralPath $proj -Raw
    Assert-ExistingReleaseArtifacts $releaseExecutablePaths ([string]$metadata.Project.PropertyGroup.FileVersion)
    $hashes = Get-ReleaseArtifactHashes $releaseExecutablePaths
    $checksumLines = @(Get-ReleaseChecksumLines $releaseExecutablePaths $hashes)
    $existingSums = Join-Path $releaseDir 'SHA256SUMS.txt'
    if ([IO.File]::Exists($existingSums)) { Assert-ReleaseChecksums $existingSums $checksumLines }
    Write-Output $checksumLines
    Write-Host 'PASS: existing release artifact preflight.'
    return
}

# --- 1. Release metadata preflight ---
. (Join-Path $PSScriptRoot 'Checks/ReleaseCheckReceipt.ps1')
$checkOutput = Join-Path $PSScriptRoot 'Checks/bin/Release/net10.0-windows'
$checkReceipt = Join-Path ([Environment]::GetFolderPath('UserProfile')) ('scratch/KillerBench-release-checks/' + (Get-ReleaseCheckDigest @($PSScriptRoot)) + '.json')
Write-Host "`n==> Release metadata preflight..." -ForegroundColor Cyan
$csprojRaw = Get-Content -Path $proj -Raw
if ($csprojRaw -notmatch '<Version>([0-9]+\.[0-9]+\.[0-9]+)</Version>') {
    throw "No <Version>x.y.z</Version> found in KillerBench.csproj"
}
$Version = $Matches[1]
$Tag = "v$Version"
$expectedFileVersion = "$Version.0"
foreach ($field in 'AssemblyVersion', 'FileVersion') {
    if ($csprojRaw -notmatch "<$field>([0-9.]+)</$field>") { throw "No <$field> found in KillerBench.csproj" }
    if ($Matches[1] -ne $expectedFileVersion) {
        throw "KillerBench.csproj <$field> is $($Matches[1]), expected $expectedFileVersion"
    }
}
[xml]$cliMetadata = Get-Content -LiteralPath $cliProj -Raw
$cliVersion = [string]$cliMetadata.Project.PropertyGroup.Version
if ($cliVersion -ne $Version) {
    throw "CLI version $cliVersion does not match app version $Version. Update both before releasing."
}
Write-Host "    Version: $Version (tag $Tag)"

$changelog = Get-Content -Path (Join-Path $PSScriptRoot 'CHANGELOG.md') -Raw
if ($changelog -notmatch [regex]::Escape("## [$Version]")) {
    throw "CHANGELOG.md has no [$Version] section"
}
if ($changelog -match ('(?im)^## \[' + [regex]::Escape($Version) + '\] - UNRELEASED\s*$')) {
    throw "CHANGELOG.md section [$Version] is still marked Unreleased"
}

# The About card shows <ReleaseDate> beside the version so users can tell how old their build
# is. It must equal the date on this version's CHANGELOG section.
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

# The Microsoft Store listing installs the versioned installer the Cloudflare Worker serves from
# the GitHub release. The shared updater sends the package URL and the listings, then submits.
$storeScript = Join-Path (Split-Path $PSScriptRoot -Parent) 'KillerHarness\scripts\StoreUpdate.ps1'
$storeProductId = 'dd3621db-24f6-4891-884c-f32f3d9582e0'

# --- 2. Git preflight ---
Write-Host "`n==> Git preflight..." -ForegroundColor Cyan
Push-Location $PSScriptRoot
try {
    $defaultBranch = Assert-CleanSyncedBranch
    if (git tag --list $Tag) { throw "Tag $Tag already exists" }
    if (git ls-remote --tags origin $Tag) { throw "Tag $Tag already exists on origin" }
    $releaseCommit = (git rev-parse HEAD).Trim()
    Write-Host "    $defaultBranch at $releaseCommit matches origin"
} finally {
    Pop-Location
}

# Check the Store sign-in and product now, so a problem stops the release before anything is built.
if (-not $SkipSign) {
    Write-Host "`n==> Microsoft Store preflight..." -ForegroundColor Cyan
    if (-not (Test-Path -LiteralPath $storeScript)) { throw "Store updater is missing: $storeScript" }
    & powershell -NoProfile -ExecutionPolicy Bypass -File $storeScript -App KillerBench -Status -StoreProductId $storeProductId
    if ($LASTEXITCODE -ne 0) { throw 'Microsoft Store preflight failed. Nothing was built or published.' }
}

if (-not $PublishOnly) {

# The tests live in test.ps1. This only confirms that they passed for this exact source.
Assert-ReleaseCheckReceipt $PSScriptRoot $checkOutput $checkReceipt
Write-Host "`n==> test.ps1 passed for this source." -ForegroundColor Green

# Signing SHA256SUMS.txt needs the package key in WSL and its saved passphrase. Check both now, so a problem stops the
# release before anything is built. This only looks for the entry's name and never reads the passphrase.
if (-not $SkipSign) {
    if (-not (cmdkey /list | Select-String -SimpleMatch 'KillerTools.PackageSigningPassphrase')) {
        throw 'KillerTools.PackageSigningPassphrase is not in Credential Manager, so SHA256SUMS.txt cannot be signed.'
    }
    $packageSecret = & wsl.exe --exec gpg --batch --list-secret-keys --with-colons 4E56189FB92F45E209477D2434EB09426BAF83A0 | Out-String
    if ($LASTEXITCODE -ne 0 -or $packageSecret -notmatch '4E56189FB92F45E209477D2434EB09426BAF83A0') {
        throw 'WSL has no package signing key, so SHA256SUMS.txt cannot be signed.'
    }
}

# --- 3. SimplySign preflight ---
if (-not $SkipSign) {
    $ssProc = Get-Process -Name "SimplySignDesktop" -ErrorAction SilentlyContinue
    if (-not $ssProc) {
        Write-Host ""
        Write-Warning "SimplySign Desktop does not appear to be running."
        Write-Host    "    Start it and wait for it to show 'Connected', then press Enter to continue."
        Write-Host    "    Or press Ctrl+C to abort."
        $null = Read-Host
    } else {
        Write-Host "`n==> SimplySign Desktop is running (PID $($ssProc.Id))." -ForegroundColor Green
    }
}

# --- 4. Build the installer and portable packages, and publish the CLI ---
Write-Host "`n==> Building the installer and portable packages..." -ForegroundColor Cyan
& powershell -NoProfile -ExecutionPolicy Bypass -File $packageBuild
if ($LASTEXITCODE -ne 0) { throw "Package build failed." }
Write-Host "`n==> Publishing the CLI executable..." -ForegroundColor Cyan
dotnet publish $cliProj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true `
    -p:DebugType=none -p:DebugSymbols=false -o $cliDir --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw "CLI publish failed." }

if (-not [IO.Directory]::Exists($releaseDir)) { [void][IO.Directory]::CreateDirectory($releaseDir) }
Copy-Item -LiteralPath (Join-Path $packageDir 'KillerBench.exe') -Destination $desktopExe -Force
Copy-Item -LiteralPath (Join-Path $packageDir 'KillerBench-Portable.exe') -Destination $portableExe -Force
Copy-Item -LiteralPath (Join-Path $packageDir 'KillerBench-Store.exe') -Destination $storeExe -Force
Copy-Item -LiteralPath (Join-Path $cliDir 'killerbench-cli.exe') -Destination $cliExe -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'LICENSE.txt') -Destination $licenseOut -Force
foreach ($artifact in $releaseExecutablePaths) { Assert-ReleaseArtifactVersion $artifact $expectedFileVersion }
Write-Host "    Installer: $desktopExe" -ForegroundColor Green
Write-Host "    Portable : $portableExe" -ForegroundColor Green
Write-Host "    Store    : $storeExe" -ForegroundColor Green
Write-Host "    CLI      : $cliExe" -ForegroundColor Green

# --- 9. Sign ---
if (-not $SkipSign) {
    Write-Host "`n==> Locating signtool..." -ForegroundColor Cyan
    $signtool = $null
    $kitBase  = "${env:ProgramFiles(x86)}\Windows Kits\10\bin"
    if (Test-Path $kitBase) {
        $signtool = Get-ChildItem "$kitBase\*\x64\signtool.exe" -Recurse -ErrorAction SilentlyContinue |
                    Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
    }
    if (-not $signtool) { throw "signtool.exe not found. Install the Windows SDK." }
    Write-Host "    $signtool"

    $certArgs = if ($CertThumbprint) {
        Write-Host "`n==> Signing with thumbprint $CertThumbprint..." -ForegroundColor Cyan
        @("/sha1", $CertThumbprint)
    } else {
        Write-Host "`n==> Signing with CN: $CertName..." -ForegroundColor Cyan
        @("/n", $CertName)
    }

    # Sign the first-party payload files before they are compressed into the public packages.
    # Third-party runtime and library files keep their publishers' signatures.
    Write-Host "`n==> Signing first-party payload files..." -ForegroundColor Cyan
    foreach ($payloadDir in $payloadDirs) {
        foreach ($name in $firstPartyNames) {
            $innerFile = Join-Path $payloadDir $name
            if (-not (Test-Path -LiteralPath $innerFile)) { throw "First-party payload file is missing: $innerFile" }
            $innerSigned = $false
            foreach ($tsa in $tsaList) {
                & $signtool sign /fd sha256 /tr $tsa /td sha256 @certArgs `
                    /d "KillerBench Application" /du "https://killerbench.net" /v $innerFile
                if ($LASTEXITCODE -eq 0) { $innerSigned = $true; break }
                Start-Sleep -Seconds 3
            }
            if (-not $innerSigned) { throw "Signing failed on all TSA endpoints: $innerFile" }
        }
    }

    # Signing changes the payload hashes. Repack so each package carries and verifies the signed
    # bytes, and so the installer only accepts a signed download.
    Write-Host "`n==> Repacking the signed payloads..." -ForegroundColor Cyan
    & powershell -NoProfile -ExecutionPolicy Bypass -File $packageBuild -RepackOnly -RequireSignature
    if ($LASTEXITCODE -ne 0) { throw "Signed payload repack failed." }
    Copy-Item -LiteralPath (Join-Path $packageDir 'KillerBench.exe') -Destination $desktopExe -Force
    Copy-Item -LiteralPath (Join-Path $packageDir 'KillerBench-Portable.exe') -Destination $portableExe -Force
    Copy-Item -LiteralPath (Join-Path $packageDir 'KillerBench-Store.exe') -Destination $storeExe -Force

    $signTargets = $releaseExecutables
    foreach ($target in $signTargets) {
        $signed = $false
        foreach ($tsa in $tsaList) {
            Write-Host "    Trying TSA for $([IO.Path]::GetFileName($target.Path)): $tsa"
            & $signtool sign /fd sha256 /tr $tsa /td sha256 @certArgs `
                /d $target.Description /du "https://killerbench.net" /v $target.Path
            if ($LASTEXITCODE -eq 0) { $signed = $true; break }
            Start-Sleep -Seconds 3
        }
        if (-not $signed) { throw "Signing failed on all TSA endpoints: $($target.Path)" }
    }

    Write-Host "`n==> Verifying signature chain (/pa)..." -ForegroundColor Cyan
    foreach ($target in $signTargets) {
        & $signtool verify /pa /v $target.Path
        if ($LASTEXITCODE -ne 0) { throw "signtool verify FAILED for $($target.Path). DO NOT RELEASE." }
        $signature = Get-AuthenticodeSignature -LiteralPath $target.Path
        if ($signature.Status -ne [System.Management.Automation.SignatureStatus]::Valid) {
            throw "Authenticode validation failed for $($target.Path) with status $($signature.Status)."
        }
    }
    Write-Host "    Signature chain OK." -ForegroundColor Green

    try {
        $cert = [System.Security.Cryptography.X509Certificates.X509Certificate]::CreateFromSignedFile($desktopExe)
        $cert2 = [System.Security.Cryptography.X509Certificates.X509Certificate2]::new($cert)
        $actualThumb = $cert2.Thumbprint
        $actualCN    = $cert2.GetNameInfo([System.Security.Cryptography.X509Certificates.X509NameType]::SimpleName, $false)
    } catch {
        Write-Warning "    Could not read signer info from the signed EXE: $_"
        $actualThumb = "(unknown)"
        $actualCN    = "(unknown)"
    }
} else {
    Write-Host ""
    Write-Host "  #####################################################" -ForegroundColor Red
    Write-Host "  ##  WARNING: -SkipSign is set. EXE IS NOT SIGNED.  ##" -ForegroundColor Red
    Write-Host "  ##  DO NOT DISTRIBUTE this build as a release.     ##" -ForegroundColor Red
    Write-Host "  #####################################################" -ForegroundColor Red
    $actualThumb = "(not signed)"
    $actualCN    = "(not signed)"
}

# --- 10. CLI smoke test ---
# The desktop app is a GUI and has no headless switch, so the signed CLI proves the shared
# Engine loads on this machine's runtime.
Write-Host "`n==> CLI startup smoke test..." -ForegroundColor Cyan
$cliHelp = @(& $cliExe --help 2>&1)
if ($LASTEXITCODE -ne 0) { throw "killerbench-cli --help failed with exit code $LASTEXITCODE." }
Write-Host "    killerbench-cli --help returned $($cliHelp.Count) lines" -ForegroundColor Green
$buildCommit = $releaseCommit
[IO.File]::WriteAllText($provenancePath, (ConvertTo-Json -Compress @{
    Version = $Version; BuildCommit = $buildCommit; Artifacts = (Get-ReleaseArtifactHashes $releaseExecutablePaths)
}))

} else {
    Write-Host "`n==> PublishOnly: skipping build and sign, using existing artifacts." -ForegroundColor Yellow
    Assert-ExistingReleaseArtifacts $releaseExecutablePaths $expectedFileVersion
    if (-not [IO.File]::Exists($provenancePath)) { throw "Build provenance is missing. Run a full release build before publishing." }
    $provenance = Get-Content -LiteralPath $provenancePath -Raw | ConvertFrom-Json
    if ($provenance.Version -ne $Version) { throw "Build provenance is for $($provenance.Version), not $Version. Run a full release build." }
    $currentHashes = Get-ReleaseArtifactHashes $releaseExecutablePaths
    foreach ($name in $currentHashes.Keys) {
        if ($provenance.Artifacts.$name -ne $currentHashes[$name]) { throw "$name changed after it was built and recorded. Run a full release build." }
    }
    $buildCommit = [string]$provenance.BuildCommit
    $srcZipPath = Join-Path $releaseDir "KillerBench-$Version-src.zip"
    $actualThumb = "(existing signature)"
    $actualCN    = "(existing signature)"
}

# --- 11. README source link and GPLv3 source archive ---
# The README update must be in the commit that the archive and tag identify.
Push-Location $PSScriptRoot
try {
    $readmePath = Join-Path $PSScriptRoot 'README.md'
    $readmeRaw  = [System.IO.File]::ReadAllText($readmePath)
    $readmeNew  = $readmeRaw -replace 'releases/download/v[0-9]+\.[0-9]+\.[0-9]+/KillerBench-[0-9]+\.[0-9]+\.[0-9]+-src\.zip', "releases/download/v$Version/KillerBench-$Version-src.zip"
    if ($readmeNew -ne $readmeRaw) {
        if ($DryRun -or $PublishOnly) {
            throw "README source link is stale for $Tag. Update and sync README before using -DryRun or -PublishOnly."
        }
        Write-Host "    Updating README source link to $Tag"
        [System.IO.File]::WriteAllText($readmePath, $readmeNew)
        git commit --only README.md -m "v${Version} - docs: point README source link at release" --quiet
        if ($LASTEXITCODE -ne 0) { throw "README source-link commit failed" }
        git push origin $defaultBranch --quiet
        if ($LASTEXITCODE -ne 0) { throw "README source-link commit failed to push" }
    }
    $defaultBranch = Assert-CleanSyncedBranch
    $releaseCommit = (git rev-parse HEAD).Trim()
    Assert-ReleaseSourceDelta $PSScriptRoot $buildCommit $releaseCommit

    Write-Host "`n==> Checking the source archive against $releaseCommit..." -ForegroundColor Cyan
    $srcZipPath = Join-Path $releaseDir "KillerBench-$Version-src.zip"
    if (-not [IO.Directory]::Exists($releaseDir)) { [void][IO.Directory]::CreateDirectory($releaseDir) }
    $candidateZip = Join-Path $releaseDir "KillerBench-$Version-src-$([guid]::NewGuid().ToString('N')).zip"
    try {
        git archive --format=zip --prefix="KillerBench-$Version/" -o $candidateZip $releaseCommit -- . ':(exclude)bench-landing'
        if ($LASTEXITCODE -ne 0) { throw "git archive failed." }
        if ([IO.File]::Exists($srcZipPath)) {
            $existingHash = (Get-FileHash -LiteralPath $srcZipPath -Algorithm SHA256).Hash
            $candidateHash = (Get-FileHash -LiteralPath $candidateZip -Algorithm SHA256).Hash
            if ($existingHash -ne $candidateHash) {
                throw "Existing source archive does not match tag commit $releaseCommit. Remove the stale archive and rerun the full release build."
            }
            Write-Host "    Source archive matches the tag commit: $srcZipPath" -ForegroundColor DarkGray
        } else {
            if ($PublishOnly) { throw "Source archive is missing. Run a full release build before publishing." }
            Move-Item -LiteralPath $candidateZip -Destination $srcZipPath
        }
    } finally {
        if ([IO.File]::Exists($candidateZip)) { Remove-Item -LiteralPath $candidateZip }
    }
} finally {
    Pop-Location
}

if (-not [IO.File]::Exists($srcZipPath)) {
    throw "The exact source archive for $Version is missing: $srcZipPath"
}
$srcZip = Get-Item -LiteralPath $srcZipPath

# --- 12. SHA256SUMS.txt ---
Write-Host "`n==> Computing SHA256 values..." -ForegroundColor Cyan
$artifactHashes = Get-ReleaseArtifactHashes $releaseExecutablePaths
$desktopHash = $artifactHashes[[IO.Path]::GetFileName($desktopExe)]
$portableHash = $artifactHashes[[IO.Path]::GetFileName($portableExe)]
$storeHash = $artifactHashes[[IO.Path]::GetFileName($storeExe)]
$cliHash = $artifactHashes[[IO.Path]::GetFileName($cliExe)]
$srcHash     = (Get-FileHash $srcZip.FullName -Algorithm SHA256).Hash
$sumsPath    = Join-Path $releaseDir "SHA256SUMS.txt"
$lines = [System.Collections.Generic.List[string]]::new()
foreach ($line in @(Get-ReleaseChecksumLines $releaseExecutablePaths $artifactHashes)) { $lines.Add($line) }
$lines.Add("$($srcZip.Name.PadRight(24)) $srcHash")
if ($PublishOnly -and (Test-Path $sumsPath)) {
    Assert-ReleaseChecksums $sumsPath $lines
    if ((Get-Content -LiteralPath $sumsPath -Raw) -notmatch ('(?m)^Version\s+' + [regex]::Escape($Version) + '\s*$')) {
        throw "SHA256SUMS.txt does not name version $Version. Run a full release build before publishing."
    }
    if (-not $SkipSign -and -not (Test-Path "$sumsPath.sig")) {
        throw "PublishOnly needs the SHA256SUMS.txt.sig from the full run that built these artifacts. Run a full release build first."
    }
} else {
    # A Linux AppImage update takes only a signed list that names the release it is offered, so an older signed list can't
    # take an app back a version (KillerUI Linux/Kit/LinuxUpdateRules.cs SignedReleaseIsNewer).
    $lines.Insert(0, "Version  $Version")
    [System.IO.File]::WriteAllLines($sumsPath, $lines, [System.Text.UTF8Encoding]::new($false))
}

# Sign SHA256SUMS.txt with the package key, the one that signs packages.killertools.net. A Linux AppImage update takes
# only a binary detached signature with SHA-512 (KillerUI Linux/Kit/ReleaseSignature.cs), so there is no --armor and the
# digest is named. The passphrase is the generic Credential Manager entry KillerTools.PackageSigningPassphrase and reaches
# WSL's gpg on stdin, never on a command line or in the environment. The helpers are copied from KillerPDF's release.ps1.
$packageKey = '4E56189FB92F45E209477D2434EB09426BAF83A0'
function ConvertTo-WslPath([string]$Path) {
    $full = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Path)
    '/mnt/' + $full.Substring(0, 1).ToLowerInvariant() + $full.Substring(2).Replace('\', '/')
}
# A good signature from any key in WSL's keyring is not enough: gpg's VALIDSIG line ends with the signing key's primary
# fingerprint, and that has to be the package key's.
function Assert-PackageSignature([string]$Signature, [string]$Data, [string]$Key, [string]$Failure) {
    $ErrorActionPreference = 'Continue'    # Windows PowerShell 5.1 would stop on gpg's normal stderr text
    $status = & wsl.exe --exec gpg --batch --status-fd 1 --verify (ConvertTo-WslPath $Signature) (ConvertTo-WslPath $Data) 2> $null
    $verified = $LASTEXITCODE -eq 0
    $signer = @($status | Where-Object { $_ -match '^\[GNUPG:\] VALIDSIG ' } | ForEach-Object { ($_ -split ' ')[-1] })
    if (-not $verified -or $signer.Count -ne 1 -or $signer[0] -ne $Key) { throw $Failure }
}
if (-not ('KillerTools.PackageSecret' -as [type])) {
    Add-Type -Namespace KillerTools -Name PackageSecret -MemberDefinition @'
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
private struct CREDENTIAL
{
    public int Flags; public int Type; public System.IntPtr TargetName; public System.IntPtr Comment;
    public long LastWritten; public int CredentialBlobSize; public System.IntPtr CredentialBlob;
    public int Persist; public int AttributeCount; public System.IntPtr Attributes;
    public System.IntPtr TargetAlias; public System.IntPtr UserName;
}
[System.Runtime.InteropServices.DllImport("advapi32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
private static extern bool CredReadW(string target, int type, int flags, out System.IntPtr credential);
[System.Runtime.InteropServices.DllImport("advapi32.dll")]
private static extern void CredFree(System.IntPtr credential);
public static string Read(string target)
{
    System.IntPtr handle;
    if (!CredReadW(target, 1, 0, out handle)) return null;
    try
    {
        var credential = (CREDENTIAL)System.Runtime.InteropServices.Marshal.PtrToStructure(handle, typeof(CREDENTIAL));
        var bytes = new byte[credential.CredentialBlobSize];
        System.Runtime.InteropServices.Marshal.Copy(credential.CredentialBlob, bytes, 0, bytes.Length);
        return System.Text.Encoding.Unicode.GetString(bytes);
    }
    finally { CredFree(handle); }
}
'@
}
$sigPath = "$sumsPath.sig"
if ($PublishOnly -and (Test-Path $sigPath)) {
    Assert-PackageSignature $sigPath $sumsPath $packageKey "SHA256SUMS.txt.sig is not the package key's signature of SHA256SUMS.txt. Run a full release build before publishing."
    Write-Host "`n==> PublishOnly: SHA256SUMS.txt.sig verifies." -ForegroundColor Green
} elseif ($SkipSign) {
    Remove-Item -LiteralPath $sigPath -ErrorAction SilentlyContinue
    Write-Host "`n==> -SkipSign: SHA256SUMS.txt is not signed with the package key." -ForegroundColor Yellow
} else {
    $passphrase = [KillerTools.PackageSecret]::Read('KillerTools.PackageSigningPassphrase')
    if (-not $passphrase) { throw 'The package key''s passphrase is not in Credential Manager as KillerTools.PackageSigningPassphrase.' }
    Remove-Item -LiteralPath $sigPath -ErrorAction SilentlyContinue
    try {
        $passphrase | & wsl.exe --exec gpg --batch --yes --pinentry-mode loopback --passphrase-fd 0 --digest-algo SHA512 `
            --local-user $packageKey --detach-sign --output (ConvertTo-WslPath $sigPath) (ConvertTo-WslPath $sumsPath)
    } finally { $passphrase = $null }
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path $sigPath)) { throw 'Signing SHA256SUMS.txt with the package key failed.' }
    Assert-PackageSignature $sigPath $sumsPath $packageKey 'The new SHA256SUMS.txt.sig is not the package key''s signature.'
    Write-Host "`n==> SHA256SUMS.txt signed with the package key: $sigPath" -ForegroundColor Green
}

# The landing page's checksums dialog lists every download. The block between its two markers is
# rewritten whole, so a file added or dropped here never leaves a stale row behind. This only builds
# the new page text, so a missing marker stops the release before it is tagged; the file itself is
# written after publishing, because the tree must stay clean until then.
function Format-SumRow([string]$File, [string]$Meta, [string]$Hash) {
    $h = $Hash.ToLower()
    return '<div class="sum"><span class="sum-file">' + $File + '</span><span class="sum-meta">' + $Meta +
        '</span><span class="v hash">' + $h.Substring(0, 32) + '<br>' + $h.Substring(32, 32) + '</span></div>'
}
function Format-SumMB([string]$Path) {
    return [string]::Format([cultureinfo]::InvariantCulture, '{0:N2} MB', ((Get-Item -LiteralPath $Path).Length / 1MB))
}
$sumRows = @(
    (Format-SumRow ([IO.Path]::GetFileName($desktopExe))  "Windows 10/11 x64, $(Format-SumMB $desktopExe)" $desktopHash),
    (Format-SumRow ([IO.Path]::GetFileName($portableExe)) "Windows 10/11 x64, portable, $(Format-SumMB $portableExe)" $portableHash),
    (Format-SumRow ([IO.Path]::GetFileName($storeExe))    "Windows 10/11 x64, Store installer, $(Format-SumMB $storeExe)" $storeHash),
    (Format-SumRow ([IO.Path]::GetFileName($cliExe))      "Windows x64, command line, $(Format-SumMB $cliExe)" $cliHash),
    (Format-SumRow $srcZip.Name "Source code, $(Format-SumMB $srcZip.FullName)" $srcHash)
) -join "`n"
$landingIndexPath = Join-Path $PSScriptRoot 'bench-landing\index.html'
$landingRaw = [System.IO.File]::ReadAllText($landingIndexPath)
$sumsListPattern = '(?s)(<!-- sums: release\.ps1 writes this list -->\r?\n).*?(\r?\n<!-- /sums -->)'
$sumsVerPattern = '(<p class="sums-ver">)KillerBench v[0-9]+\.[0-9]+\.[0-9]+'
if ($landingRaw -notmatch $sumsListPattern) { throw "bench-landing\index.html has no checksums list markers to rewrite." }
if ($landingRaw -notmatch $sumsVerPattern) { throw "bench-landing\index.html has no checksums version line to rewrite." }
$landingNew = $landingRaw -replace $sumsListPattern, ('${1}' + $sumRows.Replace('$', '$$') + '${2}')
$landingNew = $landingNew -replace $sumsVerPattern, ('${1}' + "KillerBench v$Version")

Write-Host "`n==============================================================" -ForegroundColor Cyan
Write-Host   "  KillerBench $Tag release artifacts" -ForegroundColor White
Write-Host   "  APP    : $desktopExe"
Write-Host   "  PORTABLE: $portableExe"
Write-Host   "  STORE  : $storeExe"
Write-Host   "  CLI    : $cliExe"
Write-Host   "  SOURCE : $($srcZip.FullName)"
Write-Host   ""
Write-Host   "  SHA256 (App)   : $desktopHash" -ForegroundColor Green
Write-Host   "  SHA256 (Portable): $portableHash" -ForegroundColor Green
Write-Host   "  SHA256 (Store) : $storeHash" -ForegroundColor Green
Write-Host   "  SHA256 (CLI)   : $cliHash" -ForegroundColor Green
Write-Host   "  SHA256 (Source): $srcHash" -ForegroundColor Green
Write-Host   ""
Write-Host   "  Signer     : $actualCN"
Write-Host   "  Thumbprint : $actualThumb"
Write-Host "==============================================================" -ForegroundColor Cyan

# --- 13. Publish ---
Push-Location $PSScriptRoot
try {
    $defaultBranch = Assert-CleanSyncedBranch

    $tagCommit = (git rev-parse HEAD).Trim()
    if ($tagCommit -ne $releaseCommit) {
        throw "HEAD changed after the source archive was verified. Rebuild the release artifacts before tagging."
    }

    # Prose claims no other gate reaches: compare the interface language count to the copy.
    $localeCount = @(Get-ChildItem (Join-Path $PSScriptRoot 'Strings') -Filter '*.xaml').Count
    $numberWords = @{
        'seventeen' = 17; 'eighteen' = 18; 'nineteen' = 19; 'twenty' = 20; 'twenty-one' = 21
    }
    $claimPages = @('README.md', 'bench-landing\index.html', 'bench-landing\about.html') |
        ForEach-Object { Join-Path $PSScriptRoot $_ } | Where-Object { Test-Path $_ }
    foreach ($page in $claimPages) {
        foreach ($hit in (Select-String -Path $page -Pattern '(?i)\b([\w-]+)\s+(?:interface\s+)?languages\b' -AllMatches)) {
            foreach ($m in $hit.Matches) {
                $word = $m.Groups[1].Value.ToLower()
                $claimed = if ($numberWords.ContainsKey($word)) { $numberWords[$word] }
                           elseif ($word -match '^\d+$') { [int]$word } else { $null }
                if ($null -ne $claimed -and $claimed -ne $localeCount) {
                    Write-Warning "$(Split-Path $page -Leaf):$($hit.LineNumber) says '$($m.Value)' but $localeCount locales ship."
                }
            }
        }
    }

    # Release notes from the CHANGELOG section
    Write-Host "`n==> Extracting release notes from CHANGELOG.md..." -ForegroundColor Cyan
    $clLines = Get-Content -Path (Join-Path $PSScriptRoot 'CHANGELOG.md') -Encoding UTF8
    $notes = New-Object System.Collections.Generic.List[string]
    $inSection = $false
    foreach ($line in $clLines) {
        if ($line -match "^## \[$([regex]::Escape($Version))\]") { $inSection = $true; continue }
        if ($inSection -and $line -match '^## \[') { break }
        if ($inSection) { $notes.Add($line) }
    }
    if ($notes.Count -eq 0) { throw "Could not extract [$Version] notes from CHANGELOG.md" }
    $notes.Add('')
    $notes.Add('KillerBench.exe installs the app and checks for the .NET 10 Desktop Runtime (x64). KillerBench-Portable.exe runs without installing and carries its own runtime. killerbench-cli.exe requires the .NET 10 Runtime (x64). The complete GPLv3 source for this release is attached as ' + $srcZip.Name + '.')
    $notesFile = Join-Path $env:TEMP "KillerBench-$Version-notes.md"
    [System.IO.File]::WriteAllLines($notesFile, $notes, [System.Text.UTF8Encoding]::new($false))
    Write-Host "    Notes written to $notesFile ($($notes.Count) lines)"

    if ($DryRun) {
        Write-Host "`n==> DryRun: stopping before tag and release." -ForegroundColor Yellow
        $executableNames = @($releaseExecutablePaths | ForEach-Object { [IO.Path]::GetFileName($_) }) -join ', '
        Write-Host "    Would tag $Tag and publish $executableNames, LICENSE.txt, $($srcZip.Name) and SHA256SUMS.txt."
        if (-not $SkipSign) { Write-Host "    SHA256SUMS.txt.sig would be published with them." }
        Write-Host "    Would list $(@($sumRows -split "`n").Count) checksums in bench-landing\index.html (checksums dialog) after publishing."
        exit 0
    }

    Write-Host "`n==> Tagging $Tag..." -ForegroundColor Cyan
    git tag -a $Tag -m "KillerBench $Tag"
    if ($LASTEXITCODE -ne 0) { throw "Creating tag $Tag failed (git exit $LASTEXITCODE). Nothing was pushed or published." }
    git push origin $Tag
    if ($LASTEXITCODE -ne 0) {
        throw ("Tag push failed (git exit $LASTEXITCODE). The local tag $Tag was created but not pushed, and the next run " +
            "refuses an existing tag. Delete it with: git tag -d $Tag")
    }

    Write-Host "`n==> Creating GitHub release..." -ForegroundColor Cyan
    $assets = @($releaseExecutablePaths) + @($licenseOut, $srcZip.FullName, $sumsPath, $sigPath)
    gh release create $Tag @assets --title "KillerBench $Tag" --notes-file $notesFile --verify-tag
    if ($LASTEXITCODE -ne 0) { throw "gh release create failed" }

    Write-Host "`n==> Release $Tag published:" -ForegroundColor Green
    gh release view $Tag --json url --jq '.url'
    Write-Host '    WinGet and Chocolatey submissions run in GitHub Actions. Check both workflows for their submission results.'
    Write-Host '    Retry only a failed channel: gh workflow run winget-release.yml -f tag=vVERSION or gh workflow run chocolatey-release.yml -f tag=vVERSION'
    if ($landingNew -ne $landingRaw) {
        [System.IO.File]::WriteAllText($landingIndexPath, $landingNew, [System.Text.UTF8Encoding]::new($false))
        Write-Host "    bench-landing\index.html now lists the $Tag checksums. Review and commit it before deploying the site." -ForegroundColor Yellow
    }

    # The GitHub release is already published, so a Store failure is reported with the exact retry
    # command rather than failing the release.
    Write-Host "`n==> Submitting $Tag to the Microsoft Store..." -ForegroundColor Cyan
    & powershell -NoProfile -ExecutionPolicy Bypass -File $storeScript -App KillerBench -Version $Version -StoreProductId $storeProductId -Submit
    if ($LASTEXITCODE -ne 0) {
        Write-Host "WARNING: The Microsoft Store submission did not finish." -ForegroundColor Yellow
        Write-Host "Retry only the Store step with:" -ForegroundColor Yellow
        Write-Host "  & '$storeScript' KillerBench -Version $Version -StoreProductId $storeProductId -Submit" -ForegroundColor Yellow
    }
    Write-Host "    killerbench.net does NOT auto-deploy. Drag bench-landing/ into Cloudflare Pages." -ForegroundColor Yellow
} finally {
    Pop-Location
}
