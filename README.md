<p align="center">
  <a href="https://killerbench.net"><picture>
    <source media="(prefers-color-scheme: light)" srcset="docs/wordmark-light.png">
    <img src="docs/wordmark.png" height="180" alt="KillerBench: Free Diagnosis and Repair Workbench for Windows and Linux">
  </picture></a>
</p>

Free and open-source diagnosis, repair and maintenance workbench for Windows and Linux. KillerBench checks the computer first, explains what it found with the evidence behind each finding, and changes something only when you pick a specific fix and confirm it.

Full how-tos live in the [Help guide](https://killerbench.net/help.html), and the [Technical](https://killerbench.net/technical.html) page explains how KillerBench works. The Engine, CLI and architecture are covered in the [developer guide](https://killerbench.net/engine/).

## Features

- The search in the title bar finds everyday problems, such as a printer that is offline or Wi-Fi that keeps dropping, looks for the cause and offers the repair that fits
- Guarded repairs recheck fresh evidence immediately before they act, write a pending record, verify the result and reconcile an interrupted request without repeating it
- Missing, failed or timed-out evidence stays Incomplete and never counts as healthy
- Reports with one row for every check, the raw evidence beside them, and export as a web page or as text
- Fourteen themes and twenty-eight languages, including Arabic, Hebrew, Persian and Urdu right to left, with the family About card and shortcut list. What a check finds on Windows is written in English
- Diagnostics and report analysis run locally, with no account and no AI service

### On Windows

- Full system scan reads 49 diagnostic areas, ranks what needs attention and saves a local journal without changing anything
- Twelve sections group every tool: Diagnostics, Repair, Updates, Devices, Network, Apps, Maintenance, Onboarding, Security, BitLocker, Privacy and Storage
- Windows Update, servicing, DISM and SFC, services, networking, DHCP and DNS, printing, storage, Storage Spaces, BitLocker, Defender, firewall, certificates, crashes and hardware errors
- BitLocker encryption, protectors, recovery backup to a file, Active Directory or Microsoft Entra ID, and decryption, with the recovery password never shown or logged
- Cleanup with previews, age and file limits, and per-file rechecks; profile review; scheduled-task review; declutter review
- Privacy controls for app permissions, advertising, clipboard, cloud search and suggestions, with policy checks and exact undo
- `killerbench-cli` runs the same Engine from PowerShell, RMM and KillerMCP, with JSON output, previews by default and distinct exit codes

### On Linux

- 48 checks in seven areas: packages and updates, services and startup, storage, starting up, network and clock, devices, and system health and signing in
- History keeps finished checks after you close the window, and log files can be opened there or dropped on the window: text, `.gz` and saved system logs
- 25 repairs, such as finishing half-installed packages, writing a missing startup file again, removing an old kernel or restarting sound. Each one lists what it will change and checks afterward that it worked
- A repair is offered only on a system it was tested on: all 25 on Debian 13 and Ubuntu 26.04, and those that fit on Ubuntu 24.04, Linux Mint 22, Fedora 44 and openSUSE Leap 16. Everywhere else KillerBench shows the problem and the command
- `killerbench-cli` does the same in a terminal, and changes nothing without `--execute`

## Requirements

- Windows 10 or 11, x64, or 64-bit Linux: Ubuntu 22.04, Debian 12, Fedora, openSUSE Leap 16 or newer
- Administrator rights for most repairs and for the protected evidence some checks need; diagnostics also run as a standard user

## Download

### Windows

Chocolatey:

```powershell
choco install killerbench
```

Or choose the distribution that fits the computer:

- `KillerBench.exe` is the installer. Its framework-dependent payload requires the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) for Windows x64; the setup wizard checks this prerequisite.
- `KillerBench-Portable.exe` bundles the runtime and runs without a separately installed .NET runtime.
- The [Microsoft Store](https://apps.microsoft.com/detail/xp8916tn4b47s0) installer bundles the runtime too.
- `killerbench-cli.exe` is the framework-dependent, single-file command-line tool. It requires the .NET 10 Runtime for Windows x64; the Desktop Runtime also satisfies this requirement.

### Linux

64-bit only, with no .NET to install. Add the Killer Tools repository once, and KillerBench installs and updates with the rest of your system.

On Ubuntu and Debian, with apt:

```bash
sudo wget -nv -NP /usr/share/keyrings https://packages.killertools.net/killertools.gpg
sudo wget -nv -NP /etc/apt/sources.list.d https://packages.killertools.net/killertools.sources
sudo apt update
sudo apt install killerbench
```

On Fedora, with dnf:

```bash
sudo curl -fsSL -o /etc/yum.repos.d/killertools.repo https://packages.killertools.net/killertools.repo
sudo dnf install killerbench
```

On openSUSE Leap 16, with zypper:

```bash
sudo zypper addrepo -f https://packages.killertools.net/killertools.repo
sudo zypper --gpg-auto-import-keys refresh killertools
sudo zypper install killerbench
```

The [latest release](https://github.com/SteveTheKiller/KillerBench/releases/latest) also has the files to download:

- `KillerBench-linux-amd64.deb` for Ubuntu 22.04, Debian 12 and newer, and `KillerBench-linux-x86_64.rpm` for Fedora and openSUSE Leap 16. Both install in `/opt/KillerBench` with a menu entry and the commands `killerbench` and `killerbench-cli`. Only these two can make repairs that need an administrator; they ask for your password each time.
- `KillerBench-x86_64.AppImage` runs without being installed. Make it executable with `chmod +x KillerBench-x86_64.AppImage` and start it.
- `KillerBench-linux-x86_64.tar.gz` runs from any folder you unpack it in.

KillerBench checks GitHub for a new version. The AppImage updates itself after checking the release's signature, a `.deb` or `.rpm` shows the command that updates it, and the `.tar.gz` opens the release page.

Release downloads include signed Windows executables, the Linux files and their SHA-256 values in `SHA256SUMS.txt`. That list is signed too, in `SHA256SUMS.txt.sig`, with the [Killer Tools package key](https://packages.killertools.net/killertools.gpg).

## Safety

KillerBench is free and you use it at your own risk. Read [How changes stay safe](https://killerbench.net/help.html#safety) before your first repair and keep a current backup before any change.

## License and source

KillerBench is licensed under GPLv3. See the complete [GNU General Public License version 3](LICENSE.txt). Every release attaches the complete source for that exact version, and you can download [the current release's source](https://github.com/SteveTheKiller/KillerBench/releases/download/v1.2.1/KillerBench-1.2.1-src.zip). See [licensing and release requirements](LICENSING.md).

Part of [killertools.net](https://killertools.net).
