# refresh-hardware-lists.ps1 - replaces the lists of device makers that ship with KillerBench.
#
#   .\build\refresh-hardware-lists.ps1 -PciIds pci.ids -UsbIds usb.ids -MacVendors oui.txt -MacDate 2026-12-22
#
#   .\build\refresh-hardware-lists.ps1 -UefiVendors 20-acpi-vendor.hwdb -UefiDate 2026-09-16
#
# It takes files that are already on this PC and downloads nothing. Any of them can be left out. Where they come from:
#   pci.ids      https://pci-ids.ucw.cz/v2.2/pci.ids
#   usb.ids      http://www.linux-usb.org/usb.ids
#   oui.txt      KillerScan's Resources\oui.txt, which its own build\refresh-oui.ps1 keeps current. The list doesn't say
#                how old it is, so -MacDate does.
#   company_ids.json      https://github.com/nordicsemi/bluetooth-numbers-database, folder v1, with -BluetoothIds.
#                         -BluetoothDate is the date of its last change there.
#   20-acpi-vendor.hwdb   /usr/lib/udev/hwdb.d on a Linux with systemd. -UefiDate is the date of its package.
# Run it before the final test, because the programs carry the lists. It never replaces a list with a shorter one, and it
# commits nothing.

param([string]$PciIds, [string]$UsbIds, [string]$MacVendors, [string]$MacDate, [string]$UefiVendors, [string]$UefiDate, [string]$BluetoothIds, [string]$BluetoothDate)

$ErrorActionPreference = 'Stop'
$folder = Join-Path (Split-Path $PSScriptRoot -Parent) 'Knowledge\Hardware'
$utf8 = New-Object System.Text.UTF8Encoding($false, $true)

function Measure-Entries([string]$Text) { return [regex]::Matches($Text, '(?m)^(\t?[0-9A-Fa-f]{4,9}[ \t]|acpi:|0x)').Count }

# A few names have a long dash, and the release accepts none in text files.
function Convert-Dashes([string]$Text) { return $Text -replace '[\u2013\u2014]', '-' }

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

if (-not ($PciIds -or $UsbIds -or $MacVendors -or $UefiVendors -or $BluetoothIds)) { throw 'Name at least one list.' }
if ($BluetoothIds -and $BluetoothDate -notmatch '^\d{4}-\d{2}-\d{2}$') { throw 'Say with -BluetoothDate how old the Bluetooth list is, for example 2026-11-13.' }
if ($UefiVendors -and $UefiDate -notmatch '^\d{4}-\d{2}-\d{2}$') { throw 'Say with -UefiDate how old the UEFI list is, for example 2026-09-16.' }
if ($MacVendors -and $MacDate -notmatch '^\d{4}-\d{2}-\d{2}$') { throw 'Say with -MacDate how old the MAC list is, for example 2026-12-22.' }
if ($PciIds) { Update-List 'pci.ids' ([IO.File]::ReadAllText((Resolve-Path -LiteralPath $PciIds).ProviderPath, $utf8)) }
if ($UsbIds) {
    # The publisher's file is UTF-8 except for the accent of one key on the keyboard. Ubuntu repairs that one too.
    $bytes = [Text.Encoding]::GetEncoding(28591)
    $accent = [string][char]0xB4
    $text = $bytes.GetString([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $UsbIds).ProviderPath)).Replace("`t034  $accent and", "`t034  " + [char]0xC2 + "$accent and")
    Update-List 'usb.ids' ($utf8.GetString($bytes.GetBytes($text)))
}
if ($UefiVendors) { Update-List 'uefi-vendors.hwdb' ("# Date: $UefiDate`n" + (Convert-Dashes ([IO.File]::ReadAllText((Resolve-Path -LiteralPath $UefiVendors).ProviderPath, $utf8)))) }
if ($BluetoothIds) {
    $companies = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $BluetoothIds).ProviderPath, $utf8) | ConvertFrom-Json
    $lines = foreach ($company in $companies) { '0x{0:X4}' -f [int]$company.code + "`t" + $company.name.Trim() }
    Update-List 'bluetooth-companies.txt' ("# Bluetooth company identifiers`n# Source: https://github.com/nordicsemi/bluetooth-numbers-database`n# Date: $BluetoothDate`n" + (Convert-Dashes ($lines -join "`n")) + "`n")
}
if ($MacVendors) {
    $text = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $MacVendors).ProviderPath, $utf8).Replace("`r`n", "`n")
    Update-List 'mac-vendors.txt' ("# Blocks of MAC addresses and their makers, from the Wireshark manufacturer database`n# Source: https://www.wireshark.org/download/automated/data/manuf`n# Date: $MacDate`n" + $text)
}
