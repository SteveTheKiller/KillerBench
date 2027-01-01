#Requires -Version 5.1
param([string]$RepositoryRoot = (Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $RepositoryRoot 'Checks/ReleaseCheckReceipt.ps1')
$fixture = Join-Path ([Environment]::GetFolderPath('UserProfile')) ('scratch/KillerBench-release-receipt-' + [guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($fixture)
try {
    & git -C $fixture init -q
    if ($LASTEXITCODE -ne 0) { throw 'Fixture initialization failed.' }
    [IO.File]::WriteAllText((Join-Path $fixture 'source.cs'), 'original source')
    & git -C $fixture add source.cs
    $output = Join-Path $fixture 'output'
    [void][IO.Directory]::CreateDirectory($output)
    [IO.File]::WriteAllText((Join-Path $fixture '.gitignore'), 'output/')
    [IO.File]::WriteAllText((Join-Path $output 'KillerBench.Checks.dll'), 'original binary')
    $receipt = Join-Path $output 'receipt.json'
    function Refuses([scriptblock]$Action) {
        $refused = $false
        try { & $Action } catch { $refused = $true }
        if (-not $refused) { throw 'Invalid verification evidence was accepted.' }
    }
    # An old record lets the release go on with a note. A current one gives no note.
    function Notes([string]$Expected) {
        $note = [string](Assert-ReleaseCheckReceipt $fixture $output $receipt)
        if ($note -notlike "*$Expected*") { throw "An old record should say '$Expected', not '$note'." }
    }
    function Current {
        $note = [string](Assert-ReleaseCheckReceipt $fixture $output $receipt)
        if ($note) { throw "A current record gave a note: $note" }
    }
    Refuses { Assert-ReleaseCheckReceipt $fixture $output $receipt }
    $before = Get-ReleaseCheckSnapshot $fixture $output
    Save-ReleaseCheckReceipt $fixture $output $receipt $before
    Current
    Current
    foreach ($shellName in @('powershell.exe', 'pwsh.exe')) {
        $shell = Get-Command $shellName -ErrorAction SilentlyContinue
        if (-not $shell) { continue }
        $helperPath = (Join-Path $RepositoryRoot 'Checks/ReleaseCheckReceipt.ps1').Replace("'", "''")
        $command = ". '$helperPath'; Assert-ReleaseCheckReceipt '$($fixture.Replace("'", "''"))' '$($output.Replace("'", "''"))' '$($receipt.Replace("'", "''"))'"
        & $shell.Source -NoProfile -NonInteractive -Command $command
        if ($LASTEXITCODE -ne 0) { throw "Receipt cannot be shared with $shellName." }
    }
    [IO.File]::WriteAllText((Join-Path $fixture 'source.cs'), 'changed source')
    Notes 'the code changed since'
    Refuses { Save-ReleaseCheckReceipt $fixture $output $receipt $before }
    [IO.File]::WriteAllText((Join-Path $fixture 'source.cs'), 'original source')
    Current
    [IO.File]::WriteAllText((Join-Path $fixture 'new-source.cs'), 'new untracked source')
    Notes 'the code changed since'
    [IO.File]::Delete((Join-Path $fixture 'new-source.cs'))
    # Docs never need the tests again, whether they are added, changed or deleted.
    foreach ($path in @('README.md', 'CONTRIBUTING.md', 'docs/banner.png', 'bench-landing/index.html', 'bench-landing/screenshots/01.webp')) {
        $doc = Join-Path $fixture $path
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($doc))
        foreach ($text in 'new docs', 'changed docs') {
            [IO.File]::WriteAllText($doc, $text)
            try { Current } catch { throw "$path should not need the tests again." }
        }
        & git -C $fixture add $path
        [IO.File]::Delete($doc)
        try { Current } catch { throw "Deleting $path should not need the tests again." }
    }
    # The app embeds the changelog, and the checks read the other files listed here.
    foreach ($path in @('CHANGELOG.md', 'SYMPTOM-MATRIX.md', 'bench-landing/help.html', 'bench-landing/engine/cli.html', 'docs/Sample.cs', 'bench-landing/Tool.ps1', 'Engine/README.md')) {
        $file = Join-Path $fixture $path
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($file))
        [IO.File]::WriteAllText($file, 'changed')
        Notes 'the code changed since'
        [IO.File]::Delete($file)
    }
    [IO.File]::WriteAllText((Join-Path $output 'KillerBench.Checks.dll'), 'changed binary')
    Notes 'the code changed since'
    [IO.File]::Delete((Join-Path $output 'KillerBench.Checks.dll'))
    Refuses { Assert-ReleaseCheckReceipt $fixture $output $receipt }
    [IO.File]::WriteAllText((Join-Path $output 'KillerBench.Checks.dll'), 'original binary')
    $saved = Get-Content -LiteralPath $receipt -Raw | ConvertFrom-Json
    $saved.Status = 'Failed'
    $saved | ConvertTo-Json | Set-Content -LiteralPath $receipt -Encoding UTF8
    Refuses { Assert-ReleaseCheckReceipt $fixture $output $receipt }
    Save-ReleaseCheckReceipt $fixture $output $receipt $before
    $saved = Get-Content -LiteralPath $receipt -Raw | ConvertFrom-Json
    $saved.CompletedUtc = [DateTime]::UtcNow.AddDays(-2).ToString('o')
    $saved | ConvertTo-Json | Set-Content -LiteralPath $receipt -Encoding UTF8
    Notes 'older than 24 hours'
    # Failed stays failed, also when it is old.
    $saved.Status = 'Failed'
    $saved | ConvertTo-Json | Set-Content -LiteralPath $receipt -Encoding UTF8
    Refuses { Assert-ReleaseCheckReceipt $fixture $output $receipt }
    Write-Host 'PASS: an expired record and changed code give a note; a missing or failed record and a missing test build are refused.'
} finally {
    $resolved = [IO.Path]::GetFullPath($fixture)
    $boundary = Join-Path ([Environment]::GetFolderPath('UserProfile')) 'scratch/'
    if (-not $resolved.StartsWith([IO.Path]::GetFullPath($boundary), [StringComparison]::OrdinalIgnoreCase)) { throw 'Fixture cleanup boundary failed.' }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
