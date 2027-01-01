<p align="center">
  <a href="https://killerbench.net"><picture>
    <source media="(prefers-color-scheme: light)" srcset="docs/wordmark-light.png">
    <img src="docs/wordmark.png" height="180" alt="KillerBench: Free Diagnosis and Repair Workbench for Windows and Linux">
  </picture></a>
</p>

KillerBench is a free, open-source workbench that finds out what's wrong with a Windows or Linux computer and repairs it. It checks first, shows you the evidence, and changes only what you confirm.

## Features

- Scan the whole computer and see what needs attention first
- Search for an everyday problem, like an offline printer, and get the fix
- See what a repair will change before you confirm it
- Check afterward that every repair really worked
- Pick up a repair that was cut off, without running it twice
- See when a check couldn't finish, so nothing passes as healthy by mistake
- Repair Windows Update and damaged system files with DISM and SFC
- Fix network, Wi-Fi, DHCP, and DNS problems
- Fix printers and stuck print jobs
- Check sound, cameras, Bluetooth, and other devices
- Find out who made a device from its ID or MAC address
- Check drives, volumes, and Storage Spaces
- Track down crashes, blue screens, and hardware errors
- Check and repair Windows services
- Check Defender, the firewall, and certificates
- Encrypt and decrypt drives with BitLocker
- Back up BitLocker keys to a file, Active Directory, or Entra ID
- Change Windows privacy settings and undo what you changed
- Clean up files, with a preview of what goes
- Review old user profiles, scheduled tasks, and Windows clutter
- Review installed apps, Office, Outlook, and browser extensions
- Get a new PC ready with Onboarding
- Repair packages, services, startup, and sound on Linux
- Get the right command on Linux systems where a repair isn't offered
- Open Linux log files and see where the trouble is
- Go back to finished checks and repairs in History
- Save reports as a web page or text, with the raw evidence
- Run every check and report on your own computer
- Use it from the command line, PowerShell, RMM, or KillerMCP, with JSON output
- Use the same keyboard shortcuts as in every Killer app
- Change the size of the whole app or just the sidebar's icons
- 11 themes and 30 languages, including right-to-left ones

## Install

**Windows 10 or 11:** get it from [killerbench.net](https://killerbench.net), the [Microsoft Store](https://apps.microsoft.com/detail/xp8916tn4b47s0), or a terminal:

```powershell
winget install killerbench
```

```powershell
choco install killerbench
```

**Linux:** install it with [KillerSetup](https://killertools.net/setup#linux), or download the .deb, .rpm, AppImage, or .tar.gz from the [latest release](https://github.com/SteveTheKiller/KillerBench/releases/latest).

The [user guide](https://killerbench.net/help.html) covers everything else, and the [developer guide](https://killerbench.net/engine/) explains the engine. To build KillerBench or help out, start with [CONTRIBUTING.md](CONTRIBUTING.md).

## License

KillerBench is licensed under the [GPLv3](LICENSE.txt), and you use it at your own risk. Here's the [source code of this release](https://github.com/SteveTheKiller/KillerBench/releases/download/v2.0.0/KillerBench-2.0.0-src.zip).
