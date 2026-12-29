# refresh-hardware-lists.ps1 - replaces the lists of device makers that ship with KillerBench.
#
#   .\build\refresh-hardware-lists.ps1 -PciIds pci.ids -UsbIds usb.ids -MacVendors oui.txt -MacDate 2026-12-22
#
# It takes files that are already on this PC and downloads nothing. Any of the three can be left out. Where they come from:
#   pci.ids      https://pci-ids.ucw.cz/v2.2/pci.ids
#   usb.ids      http://www.linux-usb.org/usb.ids
#   oui.txt      KillerScan's Resources\oui.txt, which its own build\refresh-oui.ps1 keeps current. The list doesn't say
#                how old it is, so -MacDate does.
# Run it before the final test, because the programs carry the lists. It never replaces a list with a shorter one, and it
# commits nothing.

param([string]$PciIds, [string]$UsbIds, [string]$MacVendors, [string]$MacDate)

$ErrorActionPreference = 'Stop'
$folder = Join-Path (Split-Path $PSScriptRoot -Parent) 'Knowledge\Hardware'
$utf8 = New-Object System.Text.UTF8Encoding($false, $true)

function Measure-Entries([string]$Text) { return [regex]::Matches($Text, '(?m)^\t?[0-9A-Fa-f]{4,9}[ \t]').Count }

function Update-List([string]$Name, [string]$Text) {
    if ($Text -notmatch '(?m)^#\s*Date:\s*(\d{4}-\d{2}-\d{2})') { throw "$Name doesn't say how old it is." }
    $date = $Matches[1]
    $target = Join-Path $folder $Name
    $count = Measure-Entries $Text
    if (-not $count) { throw "$Name has no entries." }
    if (Test-Path -LiteralPath $target) {
        $before = Measure-Entries ([IO.File]::ReadAllText($target, $utf8))
        if ($count -lt $before) { throw "$Name has $count entries, and the one KillerBench already has $before. Nothing changed." }
    }
    [IO.File]::WriteAllText($target, $Text, $utf8)
    Write-Host "$Name : $count entries, $date"
}

if (-not ($PciIds -or $UsbIds -or $MacVendors)) { throw 'Name at least one list.' }
if ($MacVendors -and $MacDate -notmatch '^\d{4}-\d{2}-\d{2}$') { throw 'Say with -MacDate how old the MAC list is, for example 2026-12-22.' }
if ($PciIds) { Update-List 'pci.ids' ([IO.File]::ReadAllText((Resolve-Path -LiteralPath $PciIds).ProviderPath, $utf8)) }
if ($UsbIds) { Update-List 'usb.ids' ([IO.File]::ReadAllText((Resolve-Path -LiteralPath $UsbIds).ProviderPath, $utf8)) }
if ($MacVendors) {
    $text = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $MacVendors).ProviderPath, $utf8).Replace("`r`n", "`n")
    Update-List 'mac-vendors.txt' ("# Blocks of MAC addresses and their makers, from the Wireshark manufacturer database`n# Source: https://www.wireshark.org/download/automated/data/manuf`n# Date: $MacDate`n" + $text)
}
