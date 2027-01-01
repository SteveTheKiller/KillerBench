#Requires -Version 5.1
function Get-ReleaseCheckDigest([string[]]$Lines) {
    $sha = [Security.Cryptography.SHA256]::Create()
    try { ([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes(($Lines -join "`n"))))).Replace('-', '') }
    finally { $sha.Dispose() }
}

# Docs stay out of the fingerprint, so changing them never needs the tests again.
# Anything the checks read, such as help.html and engine/cli.html, must stay out of this list.
$releaseCheckDocs = '^docs/|^bench-landing/(?!(help|engine/cli)\.html$)|^(README|CONTRIBUTING)\.md$'

function Test-ReleaseCheckDoc([string]$Path) {
    return $Path -cmatch $releaseCheckDocs -and $Path -notmatch '\.(cs|xaml|csproj|props|targets|resx|ps1)$'
}

function Get-ReleaseCheckSnapshot([string]$RepositoryRoot, [string]$BuildOutput) {
    $root = [IO.Path]::GetFullPath($RepositoryRoot).TrimEnd('\')
    $paths = [string[]]@(& git -C $root -c core.quotepath=false ls-files --cached --others --exclude-standard)
    if ($LASTEXITCODE -ne 0 -or $paths.Count -eq 0) { throw 'Cannot fingerprint release source.' }
    [Array]::Sort($paths, [StringComparer]::Ordinal)
    $source = @($paths | Select-Object -Unique | Where-Object { -not (Test-ReleaseCheckDoc $_) } | ForEach-Object {
        $path = Join-Path $root $_
        if (-not [IO.File]::Exists($path)) { throw "Release source is missing: $_" }
        $_ + ':' + (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
    })
    $binaries = @()
    if ([IO.Directory]::Exists($BuildOutput)) {
        $outputRoot = [IO.Path]::GetFullPath($BuildOutput).TrimEnd('\') + '\'
        $binaryPaths = [string[]]@(Get-ChildItem -LiteralPath $outputRoot -File -Recurse | Where-Object {
            $_.Extension -in @('.dll', '.exe') -or $_.Name -like '*.deps.json' -or $_.Name -like '*.runtimeconfig.json'
        } | ForEach-Object { $_.FullName })
        [Array]::Sort($binaryPaths, [StringComparer]::Ordinal)
        $binaries = @($binaryPaths | ForEach-Object {
            $_.Substring($outputRoot.Length) + ':' + (Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash
        })
    }
    [pscustomobject]@{
        RepositoryRoot = $root
        SourceHash = Get-ReleaseCheckDigest $source
        BinaryHash = Get-ReleaseCheckDigest $binaries
        BinaryCount = $binaries.Count
    }
}

function Save-ReleaseCheckReceipt([string]$RepositoryRoot, [string]$BuildOutput, [string]$ReceiptPath, $Before) {
    $current = Get-ReleaseCheckSnapshot $RepositoryRoot $BuildOutput
    if ($current.BinaryCount -eq 0 -or $Before.SourceHash -ne $current.SourceHash -or $Before.BinaryHash -ne $current.BinaryHash) {
        throw 'Source or test binaries changed during verification. Run .\test.ps1 again.'
    }
    $receipt = [ordered]@{
        SchemaVersion = 1
        Status = 'Passed'
        CompletedUtc = [DateTime]::UtcNow.ToString('o')
        RepositoryRoot = $current.RepositoryRoot
        SourceHash = $current.SourceHash
        BinaryHash = $current.BinaryHash
    }
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($ReceiptPath)))
    $temporary = $ReceiptPath + '.' + [guid]::NewGuid().ToString('N') + '.tmp'
    try {
        [IO.File]::WriteAllText($temporary, ($receipt | ConvertTo-Json), [Text.UTF8Encoding]::new($false))
        Move-Item -LiteralPath $temporary -Destination $ReceiptPath -Force
    } finally { if ([IO.File]::Exists($temporary)) { [IO.File]::Delete($temporary) } }
}

# Throws when no run passed: test.ps1 deletes the record first, so a failed run leaves none. A passed run that is only old,
# or from before the last code change, returns a sentence that says so. A current one returns nothing.
function Assert-ReleaseCheckReceipt([string]$RepositoryRoot, [string]$BuildOutput, [string]$ReceiptPath) {
    if (-not [IO.File]::Exists($ReceiptPath)) { throw 'No passing test results. Run .\test.ps1 first.' }
    try {
        $receipt = Get-Content -LiteralPath $ReceiptPath -Raw -Encoding UTF8 | ConvertFrom-Json
        $current = Get-ReleaseCheckSnapshot $RepositoryRoot $BuildOutput
        $completed = if ($receipt.CompletedUtc -is [DateTime]) { $receipt.CompletedUtc.ToUniversalTime() }
            else { [DateTime]::Parse($receipt.CompletedUtc, [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::RoundtripKind).ToUniversalTime() }
        if ($receipt.SchemaVersion -ne 1 -or $receipt.Status -ne 'Passed' -or $current.BinaryCount -eq 0 -or
            $receipt.RepositoryRoot -ne $current.RepositoryRoot -or $completed -gt [DateTime]::UtcNow) { throw 'Verification receipt does not match.' }
    } catch { throw 'The saved test results can''t be used. Run .\test.ps1 again.' }
    if ($receipt.SourceHash -ne $current.SourceHash -or $receipt.BinaryHash -ne $current.BinaryHash) {
        return 'The tests passed, but the code changed since. Run .\test.ps1 again to test it.'
    }
    if ($completed -lt [DateTime]::UtcNow.AddHours(-24)) {
        return 'The tests passed, but that is older than 24 hours. Run .\test.ps1 again to renew it.'
    }
}
