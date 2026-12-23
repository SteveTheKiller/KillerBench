#Requires -Version 5.1
# Runs release.ps1's own checks of the four exes against made-up files. release.ps1 itself never runs here.
param([string]$RepositoryRoot = (Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = Join-Path $env:TEMP ('KillerBench-S008-' + [guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($root)
[xml]$metadata = Get-Content -LiteralPath (Join-Path $RepositoryRoot 'KillerBench.csproj') -Raw
$expectedFileVersion = [string]$metadata.Project.PropertyGroup.FileVersion
try {
    $fixture = Join-Path $root 'fixture.dll'
    $wrongVersion = Join-Path $root 'wrong-version.dll'
    $generator = @'
$ErrorActionPreference = 'Stop'
Add-Type -TypeDefinition '[assembly:System.Reflection.AssemblyFileVersion("EXPECTED_FILE_VERSION")] public sealed class ReleaseArtifactFixture {}' -OutputAssembly (Join-Path $env:KB_RELEASE_FIXTURE_ROOT 'fixture.dll')
Add-Type -TypeDefinition '[assembly:System.Reflection.AssemblyFileVersion("0.0.0.0")] public sealed class WrongReleaseArtifactFixture {}' -OutputAssembly (Join-Path $env:KB_RELEASE_FIXTURE_ROOT 'wrong-version.dll')
'@
    $generator = $generator.Replace('EXPECTED_FILE_VERSION', $expectedFileVersion)
    $start = [Diagnostics.ProcessStartInfo]::new((Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe'))
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $start.Arguments = '-NoLogo -NoProfile -NonInteractive -EncodedCommand ' + [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($generator))
    $start.EnvironmentVariables['KB_RELEASE_FIXTURE_ROOT'] = $root
    $process = [Diagnostics.Process]::Start($start)
    $outputTask = $process.StandardOutput.ReadToEndAsync()
    $errorTask = $process.StandardError.ReadToEndAsync()
    $process.WaitForExit()
    if ($process.ExitCode -ne 0) { throw ('Synthetic PE fixture generation failed: ' + $errorTask.Result) }
    $null = $outputTask.Result
    $process.Dispose()
    foreach ($name in @('KillerBench.exe', 'KillerBench-Portable.exe', 'killerbench-cli.exe')) {
        Copy-Item -LiteralPath $fixture -Destination (Join-Path $root $name)
    }
    $global:KillerBenchS008ReadStoreSignature = $false
    function Get-AuthenticodeSignature {
        param([string]$LiteralPath)
        if ($global:KillerBenchS008ReadStoreSignature -and [IO.Path]::GetFileName($LiteralPath) -eq 'KillerBench-Store.exe') {
            return Microsoft.PowerShell.Security\Get-AuthenticodeSignature -LiteralPath $LiteralPath
        }
        [pscustomobject]@{ Status = [System.Management.Automation.SignatureStatus]::Valid }
    }
    function Fail([string]$Message) { throw $Message }
    $release = [Management.Automation.Language.Parser]::ParseFile((Join-Path $RepositoryRoot 'release.ps1'), [ref]$null, [ref]$null)
    foreach ($name in 'Assert-ReleaseArtifactVersion', 'Assert-ReleaseArtifacts', 'Get-ReleaseChecksumLines') {
        $function = $release.Find({ param($node) $node -is [Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq $name }, $false)
        if ($null -eq $function) { throw "release.ps1 has no $name." }
        . ([scriptblock]::Create($function.Extent.Text))
    }
    # The list of exes comes from release.ps1 too, with this folder in place of its own.
    $outDir = $root
    $lists = @($release.FindAll({ param($node)
        $node -is [Management.Automation.Language.AssignmentStatementAst] -and $node.Left.Extent.Text -in '$installer', '$portable', '$storeSetup', '$cli', '$exes'
    }, $false))
    if ($lists.Count -ne 5) { throw 'release.ps1 names its four exes in another way now.' }
    foreach ($list in $lists) { . ([scriptblock]::Create($list.Extent.Text)) }
    $rejected = $false
    try { Assert-ReleaseArtifacts $exes $expectedFileVersion }
    catch {
        if ($_.Exception.Message -notlike '*KillerBench-Store.exe*') { throw }
        $rejected = $true
    }
    if (-not $rejected) { throw 'A missing Store executable passed.' }
    Write-Host 'PASS: missing Store executable rejected.'

    $store = Join-Path $root 'KillerBench-Store.exe'
    Copy-Item -LiteralPath $wrongVersion -Destination $store
    $rejected = $false
    try { Assert-ReleaseArtifacts $exes $expectedFileVersion }
    catch { if ($_.Exception.Message -notlike '*KillerBench-Store.exe*file version*') { throw }; $rejected = $true }
    if (-not $rejected) { throw 'Wrong-version Store executable passed release preflight.' }
    Copy-Item -LiteralPath $fixture -Destination $store -Force
    $global:KillerBenchS008ReadStoreSignature = $true
    $rejected = $false
    try { Assert-ReleaseArtifacts $exes $expectedFileVersion }
    catch { if ($_.Exception.Message -notlike '*KillerBench-Store.exe*not validly signed*') { throw }; $rejected = $true }
    if (-not $rejected) { throw 'Unsigned Store executable passed release preflight.' }
    $global:KillerBenchS008ReadStoreSignature = $false
    Write-Host 'PASS: wrong-version and genuinely unsigned Store executables rejected.'

    [IO.File]::WriteAllText((Join-Path $root 'unpublished-extra.exe'), 'unpublished synthetic extra')
    $before = @(Get-ChildItem -LiteralPath $root -File | ForEach-Object { $_.Name + ':' + (Get-FileHash -LiteralPath $_.FullName).Hash } | Sort-Object)
    Assert-ReleaseArtifacts $exes $expectedFileVersion
    $output = @(Get-ReleaseChecksumLines $exes)
    $expectedNames = @('KillerBench.exe', 'KillerBench-Portable.exe', 'KillerBench-Store.exe', 'killerbench-cli.exe')
    $actualNames = @($output | ForEach-Object { ($_ -split '\s+')[0] })
    if (($actualNames -join '|') -cne ($expectedNames -join '|')) { throw 'The checksum list omitted or added executables.' }
    $storeHash = (Get-FileHash -LiteralPath $store -Algorithm SHA256).Hash
    if (-not ($output | Where-Object { $_ -match ('^KillerBench-Store\.exe\s+' + $storeHash + '$') })) { throw 'Store executable hash was omitted or incorrect.' }
    $after = @(Get-ChildItem -LiteralPath $root -File | ForEach-Object { $_.Name + ':' + (Get-FileHash -LiteralPath $_.FullName).Hash } | Sort-Object)
    if (($before -join '|') -cne ($after -join '|')) { throw 'The checks changed the files.' }
    Write-Host 'PASS: the four-executable list includes the Store hash, excludes extra files, and preserves all bytes.'
}
finally { Remove-Item -LiteralPath $root -Recurse -Force; Remove-Variable -Name KillerBenchS008ReadStoreSignature -Scope Global -ErrorAction SilentlyContinue }
