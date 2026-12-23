#Requires -Version 5.1
# The tagged commit may differ from the built source only by the pages release.ps1 updates. Uses a throwaway git
# repository in the temp folder and release.ps1's own check. release.ps1 itself never runs here.
param([string]$RepositoryRoot = (Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = Join-Path $env:TEMP ('KillerBench-S008-delta-' + [guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($root)
try {
    function Commit([string]$message) {
        & git -C $root add -A | Out-Null
        & git -C $root -c user.name=Fixture -c user.email=fixture@example.invalid commit -q -m $message | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "Fixture commit failed: $message" }
        (& git -C $root rev-parse HEAD).Trim()
    }
    function Fail([string]$Message) { throw $Message }
    $release = [Management.Automation.Language.Parser]::ParseFile((Join-Path $RepositoryRoot 'release.ps1'), [ref]$null, [ref]$null)
    foreach ($name in @('Assert-ReleaseSourceDelta')) {
        $function = $release.Find({ param($node) $node -is [Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq $name }, $false)
        if ($null -eq $function) { throw "release.ps1 has no $name." }
        . ([scriptblock]::Create($function.Extent.Text))
    }
    $pages = 'README.md', 'bench-landing/index.html'
    & git -C $root init -q | Out-Null
    [IO.File]::WriteAllText((Join-Path $root 'README.md'), 'source v0.9.0')
    [IO.File]::WriteAllText((Join-Path $root 'Program.cs'), 'class A {}')
    $built = Commit 'built'
    [IO.File]::WriteAllText((Join-Path $root 'README.md'), 'source v1.0.0')
    [void][IO.Directory]::CreateDirectory((Join-Path $root 'bench-landing'))
    [IO.File]::WriteAllText((Join-Path $root 'bench-landing/index.html'), 'v1.0.0')
    $facts = Commit 'release facts only'
    [IO.File]::WriteAllText((Join-Path $root 'Program.cs'), 'class B {}')
    $product = Commit 'product change'

    function Check([string]$build, [string]$release) {
        Assert-ReleaseSourceDelta $root $build $release $pages
    }
    Check $built $built
    Check $built $facts
    foreach ($case in @(@($built, $product, 'a product change after the build'), @($facts, $built, 'a release commit that is not a descendant of the build'))) {
        $refused = $false
        try { Check $case[0] $case[1] } catch { if ($_.Exception.Message -notlike '*Rebuild*') { throw }; $refused = $true }
        if (-not $refused) { throw "The release accepted $($case[2])." }
    }
    Write-Host 'PASS: the tagged commit may differ from the built source only by README.md and the landing page.'
}
finally { Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue }
