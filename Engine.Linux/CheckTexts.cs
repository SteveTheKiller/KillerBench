namespace KillerBench.Engine.Linux;

/// <summary>What each check looks at, in one sentence. The window shows it on the check's page before the check runs.</summary>
internal static class CheckTexts
{
    /// <summary>What each area is about, in one sentence.</summary>
    internal static readonly IReadOnlyDictionary<string, string> Areas = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Packages and updates"] = "Waiting updates, installs that were cut off, damaged packages, Flatpak and Snap.",
        ["Services and startup"] = "Services that failed or keep restarting, timers, and the programs that start with the desktop.",
        ["Storage"] = "Room on the disks, errors of file systems and drives, RAID, snapshots and the list of disks to mount.",
        ["Starting up"] = "Startup files, the boot menu, Secure Boot, and how the last shutdown went.",
        ["Network and clock"] = "The connection, name lookup, Wi-Fi and Bluetooth, the firewall and the clock.",
        ["Devices"] = "Drivers, firmware updates, printers, sound, battery and temperature.",
        ["System health and signing in"] = "Memory, crashes, hardware errors, the size of the logs, sign-in files and encryption."
    };

    internal static readonly IReadOnlyDictionary<string, string> About = new Dictionary<string, string>
    {
        ["packages.unfinished"] = "Looks for packages whose install or update was cut off in the middle.",
        ["packages.dependencies"] = "Checks whether every installed package has the other packages it needs.",
        ["packages.busy"] = "Checks whether a program is working on packages right now, and for how long already.",
        ["packages.updates"] = "Counts the updates that are waiting, by the package lists on this computer. It downloads nothing.",
        ["packages.lists"] = "Checks how old the package lists are and whether they were ever downloaded.",
        ["packages.damaged"] = "Compares every installed program file with its package. This takes a few minutes.",
        ["packages.restart"] = "Looks for updates that aren't in use until the computer restarts.",
        ["packages.release"] = "Checks how long this version of the system still gets updates.",
        ["packages.flatpak"] = "Looks for damaged Flatpak apps.",
        ["packages.snap"] = "Looks for changes to snaps that failed, and for old versions that take up room.",
        ["packages.browser-extensions"] = "Lists the extensions in the browsers of this account.",
        ["services.failed"] = "Looks for services that didn't start or ended with an error, and for disks and network shares that didn't mount.",
        ["services.restarting"] = "Looks for services that stop and start again and again.",
        ["services.timers"] = "Checks whether the jobs that run on a timer ended well the last time.",
        ["services.startup-time"] = "Measures how long the last start took and what it waited for longest.",
        ["services.autostart"] = "Looks for startup programs that aren't there anymore.",
        ["storage.space"] = "Checks how much room is left on every disk.",
        ["storage.boot"] = "Checks whether the next kernel fits where the kernels are kept.",
        ["storage.errors"] = "Looks for errors that the file systems have recorded.",
        ["storage.health"] = "Asks every drive how healthy it is.",
        ["storage.raid"] = "Checks whether every RAID and every LVM pool is complete.",
        ["storage.fstab"] = "Looks in the list of disks to mount for mistakes that can keep the computer from starting.",
        ["storage.snapshots"] = "Checks whether Snapper or Timeshift has a recent snapshot to go back to.",
        ["storage.trim"] = "Checks whether an SSD is told regularly which space is free. That keeps it fast.",
        ["boot.startup-files"] = "Checks whether every kernel has the startup file it can't start without.",
        ["boot.menu"] = "Checks whether the boot menu starts every kernel that is installed.",
        ["boot.last-shutdown"] = "Checks whether the computer was shut down properly the last time.",
        ["boot.secure"] = "Checks whether Secure Boot is on, and whether drivers built on this computer fit the newest kernel.",
        ["network.connection"] = "Checks whether this computer is connected and whether the router answers.",
        ["network.radio"] = "Checks whether Wi-Fi or Bluetooth is switched off, by a switch or by a setting.",
        ["network.names"] = "Looks up one name on the internet to see whether the DNS servers answer.",
        ["network.host-name"] = "Checks whether this computer finds itself by its own name.",
        ["network.clock"] = "Checks whether the clock is right and whether something keeps it right.",
        ["network.firewall"] = "Checks whether one of the usual firewalls is on.",
        ["devices.drivers"] = "Looks for network adapters, drive controllers, graphics cards and sound cards without a driver.",
        ["devices.graphics"] = "Checks whether the NVIDIA driver in use is the one that is installed.",
        ["devices.firmware-updates"] = "Looks for firmware updates, by the list on this computer. It downloads nothing.",
        ["devices.printing"] = "Checks whether the print service runs, whether a printer is paused and what is waiting.",
        ["devices.sound"] = "Checks where the sound goes and whether it is muted.",
        ["devices.power"] = "Checks how much the battery still holds and how hot the computer is.",
        ["system.memory"] = "Checks how much memory is free and whether programs were ended because it ran out.",
        ["system.crashes"] = "Looks for programs that crashed in the last few days.",
        ["system.hardware-errors"] = "Looks for hardware errors that the kernel has reported since the start.",
        ["system.log-size"] = "Checks how much room the system's logs take.",
        ["system.sign-in-files"] = "Checks whether the files that the desktop needs to start belong to this account.",
        ["system.blocked"] = "Checks what AppArmor or SELinux has blocked since the start.",
        ["system.encryption"] = "Checks whether the system disk is encrypted.",
        ["system.old-homes"] = "Looks for home folders whose account was deleted.",
    };

    /// <summary>What a check looks at, one by one, for those that look at more than one thing. Each line says what the check really reads, with the
    /// limits it has in its code. When a check reads something else, its line changes too.</summary>
    internal static readonly IReadOnlyDictionary<string, ToolDetail[]> Looks = new Dictionary<string, ToolDetail[]>(StringComparer.Ordinal)
    {
        ["packages.unfinished"] =
        [
            new("Half-installed packages", "Which ones they are. Only systems with apt keep a list of them."),
            new("Interrupted work", "Whether the package manager was stopped before it was done. Then nothing can be installed until that is finished.")
        ],
        ["packages.dependencies"] =
        [
            new("Missing packages", "Whether a package needs another one that isn't there."),
            new("Packages that don't fit", "On Debian and Ubuntu, whether one can't stay as it is."),
            new("Double packages", "On Fedora and openSUSE, whether one is there twice.")
        ],
        ["packages.busy"] =
        [
            new("The program at work", "Which one it is, such as the update program or apt."),
            new("How long", "After two hours it may be stuck or waiting for an answer.")
        ],
        ["packages.updates"] =
        [
            new("All updates", "How many are waiting, and which ones."),
            new("Security updates", "On Debian and Ubuntu, how many of them close security holes."),
            new("Packages held back", "On Debian and Ubuntu, which ones somebody has kept from updating.")
        ],
        ["packages.lists"] =
        [
            new("The last download", "When it was. After two weeks the lists count as old."),
            new("Lists that were never downloaded", "Then this computer doesn't know about any update.")
        ],
        ["packages.damaged"] =
        [
            new("Missing files", "Whether a file of a program is gone."),
            new("Changed files", "Whether a file isn't as its package brought it."),
            new("What is left out", "Settings, manuals and translations, because they may differ.")
        ],
        ["packages.restart"] =
        [
            new("The kernel", "Whether a newer one is installed than the one that runs."),
            new("Other updates", "Whether something was replaced while it was in use.")
        ],
        ["packages.release"] =
        [
            new("The last day", "Until when this version gets its regular updates."),
            new("The time before", "From 60 days before the end, the check reminds you to move to a newer version.")
        ],
        ["packages.flatpak"] =
        [
            new("Your own apps", "Whether files of the apps that you installed for yourself are missing or damaged."),
            new("Apps for everybody", "The same for the apps of the whole computer. This can need your password.")
        ],
        ["packages.snap"] =
        [
            new("Failed changes", "Which installs and updates of snaps ended with an error."),
            new("Old versions", "How many are kept to go back to, and how much room they take.")
        ],
        ["packages.browser-extensions"] =
        [
            new("Your browsers", "Firefox, Chrome, Chromium, Edge, Brave and Vivaldi, also from Flatpak and Snap."),
            new("Each extension", "Only its name, also when it is switched off. Your history and passwords aren't read.")
        ],
        ["services.failed"] =
        [
            new("Services", "Which ones didn't start or ended with an error, those of the system and your own."),
            new("Disks and network folders", "Whether one of them couldn't be mounted."),
            new("The last message", "What a failed service said last, where this account may read the log.")
        ],
        ["services.restarting"] =
        [
            new("How often", "Whether a service has started again three times or more."),
            new("Right now", "Whether it did so in the last ten minutes. After that it has settled down.")
        ],
        ["services.timers"] =
        [
            new("Jobs of the system", "How the last run of each one ended."),
            new("Your own jobs", "The same for the ones that run under your account.")
        ],
        ["services.startup-time"] =
        [
            new("How long it took", "From the kernel to the finished system, without the time before that. A minute or more counts as slow."),
            new("What it waited for", "After a slow start, which services held it up the longest.")
        ],
        ["services.autostart"] =
        [
            new("Your programs", "Whether each program that you set to start with the desktop is still there."),
            new("Programs of the system", "Whether a removed program has left an entry behind. That does no harm.")
        ],
        ["storage.space"] =
        [
            new("Free room", "A disk is almost full when less than 5 percent and less than 10 GB are left."),
            new("Number of files", "A disk can also be full because it holds very many small files.")
        ],
        ["storage.boot"] =
        [
            new("Room for kernels", "How much is free in /boot, if that is a disk of its own."),
            new("Size of a kernel", "How much the newest complete one takes. The next one needs about as much.")
        ],
        ["storage.errors"] =
        [
            new("Disks that can only be read", "Whether the kernel stopped writing to one after an error."),
            new("Counted errors", "How many errors file systems of the kinds ext4 and Btrfs have written down.")
        ],
        ["storage.health"] =
        [
            new("The drive's own verdict", "Whether it says that it is failing."),
            new("Bad sectors", "How many places on a hard disk or a SATA SSD can't be used anymore."),
            new("Warnings of an NVMe SSD", "Whether it is too hot, its spare room is used up, or it can only be read.")
        ],
        ["storage.raid"] =
        [
            new("RAID", "Whether it runs, whether a disk is missing, and whether it is being rebuilt."),
            new("LVM", "Whether a disk is missing, and whether a pool or a snapshot is almost full. This needs your password.")
        ],
        ["storage.fstab"] =
        [
            new("Each line", "Whether something is missing in it."),
            new("Each disk", "Whether it is there, and whether its file system is the one that the list names."),
            new("What is left out", "Lines with nofail or noauto, because the computer starts without those disks.")
        ],
        ["storage.snapshots"] =
        [
            new("Snapper", "When its newest snapshot was taken."),
            new("Timeshift", "The same, as long as the disk with its snapshots is mounted.")
        ],
        ["storage.trim"] =
        [
            new("The weekly job", "Whether it is on. Its name is fstrim.timer."),
            new("Disks that do it themselves", "Whether they are set up to do this all the time. Then no job is needed.")
        ],
        ["boot.startup-files"] =
        [
            new("The file of each kernel", "Whether it is there. It holds the drivers that the kernel needs until it finds its disk."),
            new("Whole files", "Whether one is empty or was cut off.")
        ],
        ["boot.menu"] =
        [
            new("Each kernel", "Whether it is on the menu. The check reads the menu of GRUB."),
            new("Its startup file", "Whether the menu starts the kernel together with it.")
        ],
        ["boot.last-shutdown"] =
        [
            new("The end of the log", "Whether its last messages before this start are those of a shutdown."),
            new("The time", "When the computer went off, by the last message.")
        ],
        ["boot.secure"] =
        [
            new("Secure Boot", "Whether it is on, off or not there."),
            new("Drivers built here", "Whether each one is ready for the newest kernel. The program DKMS builds them."),
            new("Refused drivers", "Whether Secure Boot has refused such a driver since the start.")
        ],
        ["network.connection"] =
        [
            new("The adapters", "Whether one is connected. If not, why: switched off, no cable, or no address from the router."),
            new("The router", "Whether it answers."),
            new("A sign-in page", "Whether the network wants you to sign in first, as in many hotels. Only NetworkManager knows this.")
        ],
        ["network.radio"] =
        [
            new("Settings", "Whether one was turned off there, for example with airplane mode."),
            new("Switches", "Whether a switch or a key on the computer turned it off. No program can change that.")
        ],
        ["network.names"] =
        [
            new("A name for tests", "Whether example.com is found. Asking for it tells nobody anything about you."),
            new("The DNS servers", "Which ones this computer asks, if the name isn't found.")
        ],
        ["network.host-name"] =
        [
            new("The name in use", "Whether the computer finds itself by it. If not, sudo gets slow or fails."),
            new("The saved name", "Whether another one waits for the next start.")
        ],
        ["network.clock"] =
        [
            new("The time service", "Whether one is on. It sets the clock by itself."),
            new("The time servers", "Whether one of them has answered."),
            new("The clock on the board", "Whether it runs on local time. Then it can be wrong by an hour after the change to or from daylight saving time.")
        ],
        ["network.firewall"] =
        [
            new("firewalld, nftables and ufw", "Whether one of the three is on. The check doesn't know any others.")
        ],
        ["devices.drivers"] =
        [
            new("Drivers", "Whether each of these parts has one."),
            new("Firmware files", "Whether a part didn't start because its file is missing."),
            new("Bluetooth", "Whether its firmware couldn't be loaded.")
        ],
        ["devices.graphics"] =
        [
            new("The version in use", "Which one the kernel has loaded."),
            new("The installed version", "Whether an update brought another one. Then programs that use the graphics card fail until the next restart.")
        ],
        ["devices.firmware-updates"] =
        [
            new("Parts with an update", "Which ones they are, and which version is waiting. The list comes from the program fwupd.")
        ],
        ["devices.printing"] =
        [
            new("The print service", "Whether it runs. Its name is CUPS."),
            new("Printers", "Whether one is paused, and why."),
            new("Documents", "How many are waiting. Their names aren't shown.")
        ],
        ["devices.sound"] =
        [
            new("The sound service", "Whether it answers."),
            new("The output", "Where the sound goes, for example to the speakers."),
            new("The volume", "Whether it is muted or at zero."),
            new("The sound card", "If there is no output, whether the system sees a card at all.")
        ],
        ["devices.power"] =
        [
            new("The battery", "How much it holds compared to when it was new. Less than 60 percent counts as worn."),
            new("The temperature", "What the hottest sensor shows, and whether one is close to its limit.")
        ],
        ["system.memory"] =
        [
            new("Free memory", "How much of it programs can still use."),
            new("Waiting", "Whether programs had to wait for memory in the last minute."),
            new("Ended programs", "Whether the system ended one since the start to get memory back.")
        ],
        ["system.crashes"] =
        [
            new("The last seven days", "Which programs crashed, and how often."),
            new("Again and again", "Three crashes of the same program count as a problem.")
        ],
        ["system.hardware-errors"] =
        [
            new("Memory", "How many errors it has counted. Only memory with error correction does that."),
            new("Drives", "Whether reading or writing failed on one of them."),
            new("Processor and board", "Whether they reported an error to the kernel.")
        ],
        ["system.log-size"] =
        [
            new("The system log", "From 5 GB on it counts as very large."),
            new("Other logs", "The files in /var/log. From 1 GB on, one counts as very large.")
        ],
        ["system.sign-in-files"] =
        [
            new("Your home folder", "Whether it is there and belongs to you."),
            new("Files for the desktop", "Whether your settings and the files for signing in belong to you. A program that was started with sudo can change that.")
        ],
        ["system.blocked"] =
        [
            new("The rules", "Whether AppArmor or SELinux is in use."),
            new("Programs", "Which ones tried something that a rule forbids.")
        ],
        ["system.encryption"] =
        [
            new("The system disk", "Whether it is encrypted, also when LVM or RAID lies in between. On ZFS the check can't tell.")
        ],
        ["system.old-homes"] =
        [
            new("Each folder in /home", "Whether an account still owns it. What is in it isn't read.")
        ]
    };
}
