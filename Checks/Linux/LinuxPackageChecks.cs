using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Linux;

/// <summary>
/// Packages and updates. The answers of dpkg, apt-get, apt-mark, dnf, rpm and zypper were recorded on Ubuntu 26.04, Fedora 44 and
/// openSUSE Leap 16.1. The broken ones come from the same tools, asked about an altered copy of the package list. What is
/// handwritten says so.
/// </summary>
internal static class LinuxPackageChecks
{
    private const string AptNote = "NOTE: This is only a simulation!\n      apt-get needs root privileges for real execution.\nReading package lists...\nBuilding dependency tree...\nReading state information...\n";
    private const string DnfCheck = "dnf check", DnfUpdates = "dnf -C --setopt=cachedir=/var/cache/libdnf5 check-upgrade --json", RpmDependencies = "rpm -Va --nofiles --nodigest --nosignature";
    /// <summary>dpkg's question about the states of the packages that are named behind it, or without the space at its end, of all.</summary>
    internal const string States = @"dpkg-query --show --showformat=${db:Status-Abbrev}|${binary:Package}\n ";
    private const string ZypperUpdates ="zypper --non-interactive --no-refresh --xmlout list-updates";

    internal static async Task RunAsync()
    {
        await UnfinishedAsync();
        await DependenciesAsync();
        await BusyAsync();
        await UpdatesAsync();
        await ListsAsync();
        await DamagedAsync();
        await RestartAsync();
        await ReleaseAsync();
        await FlatpakAndSnapAsync();
        Console.WriteLine("PASS: Linux packages and updates on apt, dnf and zypper: each check finds its problem and stays incomplete when a part can't be read; recorded output only.");
    }

    private static RecordedLinux Apt() => new RecordedLinux().Tool("dpkg", "apt-get", "apt-mark", "rpm").File("/var/lib/dpkg/status", "").File("/proc/locks", "1: FLOCK  ADVISORY  WRITE 166 00:3d:342 0 EOF\n");
    private static RecordedLinux Dnf() => new RecordedLinux().Tool("dnf", "dnf5", "rpm").File("/proc/locks", "");
    private static RecordedLinux Zypper() => new RecordedLinux().Tool("zypper", "rpm").File("/proc/locks", "");

    private static async Task UnfinishedAsync()
    {
        const string Id = "packages.unfinished";
        LinuxSample.Is(await LinuxSample.CheckAsync(Apt().Answer("dpkg --audit", ""), Id), CheckStatus.Healthy);
        var broken = await LinuxSample.CheckAsync(Apt().Answer("dpkg --audit", """
            The following packages are in a mess due to serious problems during
            installation.  They must be reinstalled for them (and any packages
            that depend on them) to function properly:
             tzdata               time zone and daylight-saving time data

            The following packages are only half configured, probably due to problems
            configuring them the first time.  The configuration should be retried using
            dpkg --configure <package> or the configure menu option in dselect:
             cups                 Common UNIX Printing System(tm) - PPD/driver support, web

            The following packages are only half installed, due to problems during
            installation.  The installation can probably be completed by retrying it;
            the packages can be removed using dselect or dpkg --remove:
             linux-image-6.12.90+deb13-amd64 Linux 6.12 for 64-bit PCs (signed)

            """).Answer(States + "tzdata cups linux-image-6.12.90+deb13-amd64", "iHR|tzdata\niF |cups\npH |linux-image-6.12.90+deb13-amd64\n"), Id);
        LinuxSample.Is(broken, CheckStatus.Problem, "tzdata, cups, linux-image-6.12.90+deb13-amd64");
        // Setting everything up does nothing for a package whose files were cut off. It has to be brought again, or taken away when that is what was cut off.
        LinuxSample.Require(broken.Next is "Install these again, because their files were cut off: sudo apt-get install --reinstall tzdata. Finish removing these: sudo dpkg --purge linux-image-6.12.90+deb13-amd64. Finish the others with: sudo dpkg --configure -a", "Each kind has its own way out: " + broken.Next);
        var simple = await LinuxSample.CheckAsync(Apt().Answer("dpkg --audit", "The following packages have been unpacked but not yet configured.\n cups                 Common UNIX Printing System(tm)\n").Answer(States + "cups", "iU |cups\n"), Id);
        LinuxSample.Require(simple.Next is "Finish the work with: sudo dpkg --configure -a", "Usually one command is enough: " + simple.Next);
        // As soon as dpkg has found something, it wants to open a file that only root may open. Everyone may read the list itself. Recorded on Ubuntu 24.04.
        static RecordedLinux Person(string states) => Apt().Answer("dpkg --audit", "", 2, "dpkg: error: unable to check lock file for dpkg database directory /var/lib/dpkg: Permission denied\n")
            .Answer(@"dpkg-query --show --showformat=${db:Status-Abbrev}|${binary:Package}|${binary:Summary}\n", "ii |adduser|add and remove users and groups\nrc |old-tool|\nhi |held-tool|kept as it is\n" + states);
        var person = await LinuxSample.CheckAsync(Person("iU |cups|Common UNIX Printing System(tm)\nit |man-db|tools for reading manual pages\n").Answer(States + "cups man-db", "iU |cups\nit |man-db\n"), Id);
        LinuxSample.Is(person, CheckStatus.Problem, "cups, man-db");
        LinuxSample.Require(person.Next == simple.Next && person.Items is [{ Detail: "Common UNIX Printing System(tm)" }, _], "Without root it finds the same: " + person.Next);
        LinuxSample.Is(await LinuxSample.CheckAsync(Person(""), Id), CheckStatus.Incomplete, "sudo dpkg --audit");
        LinuxSample.Is(await LinuxSample.CheckAsync(Apt().Answer("dpkg --audit", "", 2, "dpkg: error: parsing file '/var/lib/dpkg/status' near line 5"), Id), CheckStatus.Incomplete, "near line 5.");
        LinuxSample.Is(await LinuxSample.CheckAsync(Dnf(), Id), CheckStatus.NotPresent);
        LinuxSample.Is(await LinuxSample.CheckAsync(Working(Apt()), Id), CheckStatus.Incomplete, "apt-get is working");
    }

    private static async Task DependenciesAsync()
    {
        const string Id = "packages.dependencies", Ask = "apt-get -s install -f";
        LinuxSample.Is(await LinuxSample.CheckAsync(Apt().Answer(Ask, AptNote + "Solving dependencies...\n0 upgraded, 0 newly installed, 0 to remove and 1 not upgraded.\n"), Id), CheckStatus.Healthy);
        // An unfinished package is not a missing one. The check before this one reports it.
        LinuxSample.Is(await LinuxSample.CheckAsync(Apt().Answer(Ask, AptNote + "0 upgraded, 0 newly installed, 0 to remove and 1 not upgraded.\n2 not fully installed or removed.\nConf cups (2.4.16-1ubuntu1.6 Ubuntu:26.04/resolute-updates, Ubuntu:26.04/resolute-security [amd64])\n"), Id), CheckStatus.Healthy);
        var missing = await LinuxSample.CheckAsync(Apt().Answer(Ask, AptNote + "Correcting dependencies... Done\nThe following NEW packages will be installed:\n  libcups2t64\n0 upgraded, 1 newly installed, 0 to remove and 1 not upgraded.\nInst libcups2t64 (2.4.16-1ubuntu1.6 Ubuntu:26.04/resolute-updates, Ubuntu:26.04/resolute-security [amd64])\nConf libcups2t64 (2.4.16-1ubuntu1.6 Ubuntu:26.04/resolute-updates, Ubuntu:26.04/resolute-security [amd64])\n"), Id);
        LinuxSample.Is(missing, CheckStatus.Problem, "libcups2t64");
        LinuxSample.Require(missing.Items is [{ Detail: "is missing" }], "What apt would do is said.");
        // Handwritten after apt's own words: no way out is a problem, and a file that can't be opened is not.
        LinuxSample.Is(await LinuxSample.CheckAsync(Apt().Answer(Ask, AptNote, 100, "E: Unmet dependencies. Try 'apt --fix-broken install' with no packages (or specify a solution).\n"), Id), CheckStatus.Problem, "Unmet dependencies");
        LinuxSample.Is(await LinuxSample.CheckAsync(Apt().Answer(Ask, "", 100, "E: Could not open file /var/lib/dpkg/status - open (13: Permission denied)\n"), Id), CheckStatus.Incomplete, "Permission denied");

        LinuxSample.Is(await LinuxSample.CheckAsync(Dnf().Answer(DnfCheck, ""), Id), CheckStatus.Healthy);
        var fedora = await LinuxSample.CheckAsync(Dnf().Answer(DnfCheck, "libdnf5-0:5.4.1.0-1.fc44.x86_64\n missing require \"libsolv(x86-64) >= 0.7.36\"\n missing require \"libsolv.so.1()(64bit)\"\n", 1, "Check discovered 2 problem(s) in 1 package(s)\n"), Id);
        LinuxSample.Is(fedora, CheckStatus.Problem, "libdnf5-0:5.4.1.0-1.fc44.x86_64");
        LinuxSample.Require(fedora.Items is [{ Detail: "missing require \"libsolv(x86-64) >= 0.7.36\"" }], "The first thing that is wrong is shown.");
        LinuxSample.Is(await LinuxSample.CheckAsync(Dnf().Answer(DnfCheck, "", 1, "Failed to load the package list"), Id), CheckStatus.Incomplete, "Failed to load");

        // Recorded with an altered copy of the package list: the power went between the new version and the removal of the old one.
        var twice = await LinuxSample.CheckAsync(Dnf().Answer(DnfCheck, "7zip-0:25.01-5.fc44.x86_64\n duplicate with \"7zip-0:26.06-1.fc44.x86_64\"\n7zip-0:26.06-1.fc44.x86_64\n duplicate with \"7zip-0:25.01-5.fc44.x86_64\"\n", 1, "Check discovered 2 problem(s) in 2 package(s)\n"), Id);
        LinuxSample.Require(twice.Next?.EndsWith("sudo dnf reinstall 7zip-0:26.06-1.fc44.x86_64", StringComparison.Ordinal) == true && !twice.Next.Contains("25.01", StringComparison.Ordinal), "dnf puts the newer one in place of both: " + twice.Next);
        string many = string.Concat(Enumerable.Range(1, 6).Select(number => $"lib{number}-0:1.9-1.fc44.x86_64\n duplicate with \"lib{number}-0:1.10-1.fc44.x86_64\"\nlib{number}-0:1.10-1.fc44.x86_64\n missing require \"libz.so.1\"\n duplicate with \"lib{number}-0:1.9-1.fc44.x86_64\"\n"));
        LinuxSample.Require((await LinuxSample.CheckAsync(Dnf().Answer(DnfCheck, many, 1), Id)).Next is { Length: < 250 } next && next.Contains("dnf check --duplicates", StringComparison.Ordinal), "After a large update that was cut off, the command names no hundred packages.");

        // Every installed package, with the keys of the sources, which are always there several times.
        const string Everything = @"rpm -qa --queryformat %{NAME}.%{ARCH}|%{EPOCHNUM}|%{VERSION}-%{RELEASE}\n", Kernels = @"rpm -q --whatprovides --queryformat %{NAME}.%{ARCH}\n multiversion(kernel)";
        const string Installed = "bash.x86_64|0|5.2.37-160100.2.1\ngpg-pubkey.(none)|0|39db7c82-66c5d91a\ngpg-pubkey.(none)|0|09d9ea69-68595a8c\n";
        LinuxSample.Is(await LinuxSample.CheckAsync(Zypper().Answer(RpmDependencies, "").Answer(Everything, Installed), Id), CheckStatus.Healthy);
        // Several kernels are meant to be there. Nothing else is.
        var kernels = Zypper().Answer(RpmDependencies, "").Answer(Everything, Installed + "kernel-default.x86_64|0|6.12.0-160100.4.1\nkernel-default.x86_64|0|6.12.0-160100.5.1\n").Answer(Kernels, "kernel-default.x86_64\nkernel-default.x86_64\n");
        LinuxSample.Is(await LinuxSample.CheckAsync(kernels, Id), CheckStatus.Healthy);
        var glibc = await LinuxSample.CheckAsync(Zypper().Answer(RpmDependencies, "").Answer(Everything, Installed + "glibc.x86_64|0|2.40-160100.3.1\nglibc.x86_64|0|2.40-160100.4.1\n").Answer(Kernels, "no package provides multiversion(kernel)\n", 1), Id);
        LinuxSample.Is(glibc, CheckStatus.Problem, "glibc.x86_64");
        LinuxSample.Require(glibc.Items is [{ Detail: "is there 2 times" }] && glibc.Next?.Contains("sudo zypper verify", StringComparison.Ordinal) == true, "It says that the package is there twice: " + glibc.Next);
        LinuxSample.Is(await LinuxSample.CheckAsync(Zypper().Answer(Everything, Installed).Answer(RpmDependencies, "Unsatisfied dependencies for zypper-1.14.101-160100.1.1.x86_64:\n\tlibzypp >= 17.38.16 is needed by (installed) zypper-1.14.101-160100.1.1.x86_64\n\tlibzypp.so.1735()(64bit) is needed by (installed) zypper-1.14.101-160100.1.1.x86_64\n", 2), Id), CheckStatus.Problem, "zypper-1.14.101-160100.1.1.x86_64");
    }

    private static async Task BusyAsync()
    {
        const string Id = "packages.busy";
        LinuxSample.Is(await LinuxSample.CheckAsync(Apt(), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Working(Apt()), Id), CheckStatus.Information, "apt-get", "10 minutes");
        LinuxSample.Is(await LinuxSample.CheckAsync(Working(Apt(), startedSecond: 400000), Id), CheckStatus.Problem, "apt-get", "11 hours");
        // Btrfs gives the kernel another disk number than the file has. The program's name settles it.
        LinuxSample.Is(await LinuxSample.CheckAsync(Working(Apt(), disk: "00:2f"), Id), CheckStatus.Information, "apt-get");
        LinuxSample.Is(await LinuxSample.CheckAsync(Working(Apt(), disk: "00:2f", program: "postgres"), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Zypper().File("/run/zypp.pid", "812\n").File("/proc/812/comm", "packagekitd\n").File("/proc/812/stat", Stat(812, 442488)).File("/proc/uptime", "443088.35 1.0"), Id), CheckStatus.Information, "packagekitd");
        // zypper leaves its file behind when it is ended the hard way.
        LinuxSample.Is(await LinuxSample.CheckAsync(Zypper().File("/run/zypp.pid", "812\n"), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Apt().Deny("/proc/locks"), Id), CheckStatus.Incomplete);
    }

    /// <summary>A package manager holds the lock. The numbers are handwritten in the kernel's form.</summary>
    private static RecordedLinux Working(RecordedLinux computer, long startedSecond = 442488, string disk = "08:30", string program = "apt-get") => computer
        .Fact("/var/lib/dpkg/lock-frontend", new FileFacts(0, 0, computer.Now) { Inode = 27318, DeviceMajor = 8, DeviceMinor = 0x30 })
        .File("/proc/locks", $"1: FLOCK  ADVISORY  WRITE 166 00:3d:342 0 EOF\n2: POSIX  ADVISORY  WRITE 4711 {disk}:27318 0 EOF\n2: -> POSIX  ADVISORY  WRITE 5000 {disk}:27318 0 EOF\n")
        .File("/proc/4711/comm", program + "\n").File("/proc/4711/stat", Stat(4711, startedSecond)).File("/proc/uptime", "443088.35 6811402.03\n");

    private static string Stat(int process, long startedSecond) => $"{process} (some (odd) name) S 1 {process} {process} 0 -1 4194560 1 0 0 0 1 1 0 0 20 0 1 0 {startedSecond * 100} 1 1 1";

    private static async Task UpdatesAsync()
    {
        const string Id = "packages.updates", Ask = "apt-get -s dist-upgrade", Held = "apt-mark showhold";
        const string None = AptNote + "Calculating upgrade...\n0 upgraded, 0 newly installed, 0 to remove and 0 not upgraded.\n";
        const string One = AptNote + "Calculating upgrade...\nThe following packages will be upgraded:\n  linux-libc-dev\n1 upgraded, 0 newly installed, 0 to remove and 0 not upgraded.\nInst linux-libc-dev [7.0.0-48.48] (7.0.0-56.56 Ubuntu:26.04/resolute-updates [amd64])\nConf linux-libc-dev (7.0.0-56.56 Ubuntu:26.04/resolute-updates [amd64])\n";
        LinuxSample.Is(await LinuxSample.CheckAsync(Apt().Answer(Ask, None).Answer(Held, ""), Id), CheckStatus.Healthy);
        var waiting = await LinuxSample.CheckAsync(Apt().Answer(Ask, One).Answer(Held, ""), Id);
        LinuxSample.Is(waiting, CheckStatus.Information, "Updates are waiting: 1");
        LinuxSample.Require(waiting.Items is [{ Value: "linux-libc-dev", Detail: "7.0.0-56.56" }], "The update is named: " + waiting.Items.Count);
        LinuxSample.Is(await LinuxSample.CheckAsync(Apt().Answer(Ask, One.Replace("resolute-updates [amd64]", "resolute-updates, Ubuntu:26.04/resolute-security [amd64]", StringComparison.Ordinal)).Answer(Held, ""), Id), CheckStatus.Problem, "Security updates are waiting: 1");
        var held = await LinuxSample.CheckAsync(Apt().Answer(Ask, None).Answer(Held, "curl\n"), Id);
        LinuxSample.Is(held, CheckStatus.Information, "held back: curl");
        LinuxSample.Says(held, "sudo apt-mark unhold curl");

        LinuxSample.Is(await LinuxSample.CheckAsync(Dnf().Answer(DnfUpdates, "{\n  \"upgrades\":[\n    {\n      \"name\":\"7zip\",\n      \"arch\":\"x86_64\",\n      \"evr\":\"26.06-1.fc44\",\n      \"repository\":\"updates\"\n    }\n  ]\n}\n"), Id), CheckStatus.Information, "waiting: 1");
        LinuxSample.Is(await LinuxSample.CheckAsync(Dnf().Answer(DnfUpdates, ""), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Dnf().Answer(DnfUpdates, "", 1, "Cache-only enabled but no cache for repository \"fedora\""), Id), CheckStatus.Incomplete, "no cache");

        const string Head = "<?xml version='1.0'?>\n<stream>\n<message type=\"info\">Loading repository data...</message>\n<message type=\"info\">Reading installed packages...</message>\n<update-status version=\"0.6\">\n<update-list>\n";
        LinuxSample.Is(await LinuxSample.CheckAsync(Zypper().Answer(ZypperUpdates, Head + "<update kind=\"package\" name=\"crypto-policies\" edition=\"20250714.cd6043a-160100.3.1\" arch=\"noarch\" edition-old=\"20250714.cd6043a-160100.2.1\"><summary>System-wide crypto policies</summary><description>Files &amp; more</description><license/><source url=\"http://cdn.opensuse.org/\" alias=\"openSUSE:repo-oss\"/></update></update-list>\n</update-status>\n</stream>\n"), Id), CheckStatus.Information, "waiting: 1");
        LinuxSample.Is(await LinuxSample.CheckAsync(Zypper().Answer(ZypperUpdates, Head + "</update-list>\n</update-status>\n</stream>\n"), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Zypper().Answer(ZypperUpdates, "Something else"), Id), CheckStatus.Incomplete);
    }

    private static async Task ListsAsync()
    {
        const string Id = "packages.lists";
        static FileFacts Days(double ago) => new(0, 0, new DateTimeOffset(2026, 12, 23, 18, 0, 0, TimeSpan.Zero).AddDays(-ago));
        LinuxSample.Is(await LinuxSample.CheckAsync(Apt().Fact("/var/lib/apt/lists/partial", Days(9)).Fact("/var/lib/apt/periodic/update-stamp", Days(0.25)), Id), CheckStatus.Healthy, "today");
        LinuxSample.Is(await LinuxSample.CheckAsync(Apt().Fact("/var/lib/apt/lists/partial", Days(40)), Id), CheckStatus.Problem, "40 days");
        // Ubuntu's desktop writes this stamp when at least one source answered. Without the internet it gets old while the others stay new.
        LinuxSample.Is(await LinuxSample.CheckAsync(Apt().Fact("/var/lib/apt/lists/partial", Days(0.25)).Fact("/var/lib/apt/periodic/update-stamp", Days(0.25)).Fact("/var/lib/apt/periodic/update-success-stamp", Days(40)), Id), CheckStatus.Problem, "40 days");
        LinuxSample.Is(await LinuxSample.CheckAsync(Dnf().Fact("/var/cache/libdnf5/fedora-cff72538bc9825a4/repodata/repomd.xml", Days(30)).Fact("/var/cache/libdnf5/updates-3cc07c89a20302f2/repodata/repomd.xml", Days(20)), Id), CheckStatus.Problem, "20 days");
        // When a source has nothing new, dnf leaves its index alone and marks the list of packages with the time it asked. Recorded on Fedora 44.
        LinuxSample.Is(await LinuxSample.CheckAsync(Dnf().Fact("/var/cache/libdnf5/fedora-cff72538bc9825a4/repodata/repomd.xml", Days(40)).Fact("/var/cache/libdnf5/fedora-cff72538bc9825a4/repodata/e32a0c328ac8716e71e3f66e87366a172fea8ecb2f452909a42db9c080cd3704-primary.xml.zck", Days(0.1)), Id), CheckStatus.Healthy, "today");
        LinuxSample.Is(await LinuxSample.CheckAsync(Zypper().Fact("/var/cache/zypp/raw/openSUSE:repo-oss/repodata/repomd.xml", Days(16)), Id), CheckStatus.Problem, "16 days");
        LinuxSample.Is(await LinuxSample.CheckAsync(Zypper(), Id), CheckStatus.Problem, "never");
    }

    private static async Task DamagedAsync()
    {
        const string Id = "packages.damaged", Debian = "dpkg --verify", Rpm = "rpm -Va --nodeps";
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux { IsRoot = true }.Tool("dpkg", "apt-get").File("/var/lib/dpkg/status", "").Answer(Debian, "??5?????? c /etc/sudoers\nmissing     /usr/share/doc/cups/copyright\n"), Id), CheckStatus.Healthy);
        // Recorded on Ubuntu 26.04: an empty folder for settings, which the person may delete like the settings themselves.
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux { IsRoot = true }.Tool("dpkg", "apt-get").File("/var/lib/dpkg/status", "").Answer(Debian, "missing     /etc/apparmor.d/disable\n"), Id), CheckStatus.Healthy);
        // Recorded from an account without rights: files it can't read are question marks.
        LinuxSample.Is(await LinuxSample.CheckAsync(Apt().Answer(Debian, "?????????   /usr/share/chrony/chrony.keys\n????????? c /etc/sudoers\nmissing     /var/cache/cups/rss (Permission denied)\n"), Id), CheckStatus.Incomplete, "root");
        var damaged = await LinuxSample.CheckAsync(Apt().Answer(Debian, "??5??????   /usr/bin/lpstat\nmissing     /usr/lib/cups/backend/usb\n?????????   /usr/share/chrony/chrony.keys\n"), Id);
        LinuxSample.Is(damaged, CheckStatus.Problem, "/usr/bin/lpstat", "/usr/lib/cups/backend/usb");
        LinuxSample.Require(damaged.Next?.Contains(": dpkg -S /usr/bin/lpstat. ", StringComparison.Ordinal) == true, "It names a file that is damaged: " + damaged.Next);
        // Handwritten after rpm's manual: a changed time alone doesn't break a program, and neither does a log file.
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux { IsRoot = true }.Tool("dnf", "rpm").Answer(Rpm, ".......T.    /usr/bin/ls\nS.5....T.  c /etc/dnf/dnf.conf\nmissing   g /var/log/lastlog\n", 1), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux { IsRoot = true }.Tool("dnf", "rpm").Answer(Rpm, "S.5....T.    /usr/lib64/libsolv.so.1\n", 1), Id), CheckStatus.Problem, "/usr/lib64/libsolv.so.1");
        LinuxSample.Require(LinuxChecks.Find(Id) is { Slow: true, Access: CheckAccess.Password }, "It takes minutes, so it isn't part of a scan.");
    }

    private static async Task RestartAsync()
    {
        const string Id = "packages.restart", Core = "rpm -q --qf %{NAME} %{INSTALLTIME}\\n glibc systemd dbus-broker dbus-daemon linux-firmware microcode_ctl";
        const string Reboot = "zypper needs-rebooting";
        static RecordedLinux Kernels(RecordedLinux computer, string running, params string[] installed)
        {
            computer.File("/proc/sys/kernel/osrelease", running + "\n");
            foreach (string version in installed) computer.File("/lib/modules/" + version + "/modules.dep", "").File("/boot/vmlinuz-" + version, "");
            return computer;
        }
        LinuxSample.Is(await LinuxSample.CheckAsync(Kernels(Apt(), "7.0.0-56-generic", "7.0.0-9-generic", "7.0.0-56-generic"), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Kernels(Apt(), "7.0.0-9-generic", "7.0.0-9-generic", "7.0.0-56-generic"), Id), CheckStatus.Problem, "7.0.0-56-generic", "7.0.0-9-generic");
        LinuxSample.Is(await LinuxSample.CheckAsync(Kernels(Apt(), "7.0.0-9-generic", "7.0.0-56-generic"), Id), CheckStatus.Problem);
        // WSL and containers run a kernel that no package brought.
        LinuxSample.Is(await LinuxSample.CheckAsync(Kernels(Apt(), "6.18.33.2-microsoft-standard-WSL2"), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Kernels(Apt(), "7.0.0-56-generic", "7.0.0-56-generic").File("/run/reboot-required", "").File("/run/reboot-required.pkgs", "libc6\nlibc6\ndbus\n"), Id), CheckStatus.Problem, "libc6, dbus");

        const string Stat = "cpu  1 2 3\nbtime 1797603544\n";
        LinuxSample.Is(await LinuxSample.CheckAsync(Kernels(Dnf(), "7.0.12-200.fc44.x86_64").File("/proc/stat", Stat).Answer(Core, "glibc 1776866075\nglibc 1776866083\nsystemd 1776866084\npackage linux-firmware is not installed\n", 1), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Kernels(Dnf(), "7.0.12-200.fc44.x86_64").File("/proc/stat", Stat).Answer(Core, "glibc 1797700000\nsystemd 1776866084\n"), Id), CheckStatus.Problem, "glibc");
        LinuxSample.Is(await LinuxSample.CheckAsync(Kernels(Dnf(), "7.0.12-200.fc44.x86_64").File("/proc/stat", Stat).Answer(Core, "", 1, "cannot open Packages index"), Id), CheckStatus.Incomplete, "cannot open");

        LinuxSample.Is(await LinuxSample.CheckAsync(Kernels(Zypper(), "6.12.0-160000.9-default").Answer(Reboot, "No core libraries or services have been updated since the last system boot.\nReboot is probably not necessary.\n"), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Kernels(Zypper(), "6.12.0-160000.9-default").Answer(Reboot, "Core libraries or services have been updated.\nReboot is required to ensure that your system benefits from these updates.\n", 102), Id), CheckStatus.Problem);
    }

    private static async Task ReleaseAsync()
    {
        const string Id = "packages.release", Table = "/usr/share/distro-info/ubuntu.csv";
        const string Ubuntu = "version,codename,series,created,release,eol,eol-server,eol-esm,eol-legacy\n4.10,Warty Warthog,warty,2004-03-05,2004-10-20,2006-04-30\n26.04 LTS,Resolute Raccoon,resolute,2025-10-09,2026-04-23,2031-05-29,2031-05-29,2036-04-23,2041-04-30\n24.10,Oracular Oriole,oracular,2024-04-25,2024-10-10,2025-07-10\n";
        static RecordedLinux System(string text) => new RecordedLinux().File("/etc/os-release", text);
        LinuxSample.Is(await LinuxSample.CheckAsync(System("ID=ubuntu\nVERSION_CODENAME=resolute\n").File(Table, Ubuntu), Id), CheckStatus.Healthy, "2031-05-29");
        LinuxSample.Is(await LinuxSample.CheckAsync(System("ID=ubuntu\nVERSION_CODENAME=oracular\n").File(Table, Ubuntu), Id), CheckStatus.Problem, "2025-07-10");
        LinuxSample.Is(await LinuxSample.CheckAsync(System("ID=linuxmint\nVERSION_CODENAME=zara\nUBUNTU_CODENAME=resolute\nID_LIKE=\"ubuntu debian\"\n").File(Table, Ubuntu), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(System("ID=debian\nVERSION_CODENAME=trixie\n").File("/usr/share/distro-info/debian.csv", "version,codename,series,created,release,eol,eol-lts,eol-elts\n13,Trixie,trixie,2023-06-10,2025-08-09,2028-08-09,2030-06-30,2035-06-30\n"), Id), CheckStatus.Healthy, "2028-08-09");
        LinuxSample.Is(await LinuxSample.CheckAsync(System("ID=debian\nVERSION_CODENAME=trixie\n"), Id), CheckStatus.Incomplete, "distro-info-data");
        LinuxSample.Is(await LinuxSample.CheckAsync(System("ID=fedora\nSUPPORT_END=2027-05-19\n"), Id), CheckStatus.Healthy, "2027-05-19");
        LinuxSample.Is(await LinuxSample.CheckAsync(System("ID=fedora\nSUPPORT_END=2027-01-12\n"), Id), CheckStatus.Information, "20 days");
        LinuxSample.Is(await LinuxSample.CheckAsync(System("ID=\"opensuse-leap\"\nVERSION_ID=\"16.1\"\n"), Id), CheckStatus.Incomplete, "doesn't say");
    }

    // Handwritten after flatpak's source (app/flatpak-builtins-repair.c): it was on none of the recorded systems.
    internal const string OwnApps = "flatpak repair --user --dry-run", SystemApps = "flatpak repair --system --dry-run", OwnList = "flatpak list --user --columns=ref", SystemList = "flatpak list --system --columns=ref";
    internal const string FlatpakRun = "Working on the user installation at /home/person/.local/share/flatpak\n[1/2] Verifying flathub:app/org.gimp.GIMP/x86_64/stable\u2026\n[2/2] Verifying flathub:runtime/org.gnome.Platform/x86_64/49\u2026\nChecking remotes...\n";
    internal const string FlatpakDamage = "Object missing: 0a1b.file\nCommit should be marked partial: 77aa\nDry run: Deleting ref flathub:runtime/org.gnome.Platform/x86_64/49 due to missing objects\n";
    internal static RecordedLinux Flatpaks(RecordedLinux? computer = null)
    {
        computer ??= new();
        const string Listed = "org.gimp.GIMP/x86_64/stable\norg.gnome.Platform/x86_64/49\n";
        return computer.File(computer.Home + "/.local/share/flatpak/repo/config", "").File("/var/lib/flatpak/repo/config", "").Answer(OwnApps, FlatpakRun).Answer(SystemApps, FlatpakRun).Answer(OwnList, Listed).Answer(SystemList, Listed);
    }

    private static async Task FlatpakAndSnapAsync()
    {
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux(), "packages.flatpak"), CheckStatus.NotPresent);
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux(), "packages.snap"), CheckStatus.NotPresent);
        // Without a store there is no app. Asking anyway would make one, or bring up a password box.
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Tool("flatpak"), "packages.flatpak"), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Flatpaks(), "packages.flatpak"), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Flatpaks().Answer(SystemApps, "", 1, "error: Can't lock the system installation: Permission denied"), "packages.flatpak"), CheckStatus.Incomplete, "Permission denied");
        // It names the damage on the error channel and still ends with 0.
        var damaged = await LinuxSample.CheckAsync(Flatpaks().Answer(OwnApps, FlatpakRun, 0, FlatpakDamage), "packages.flatpak");
        LinuxSample.Is(damaged, CheckStatus.Problem, "org.gnome.Platform");
        LinuxSample.Require(damaged.Items.Count == 1, "Only the damaged app is named: " + damaged.Detail);
        // A repair that couldn't download takes the app out of the store. The dry run finds nothing then, and the app is still broken.
        LinuxSample.Is(await LinuxSample.CheckAsync(Flatpaks().Answer(OwnApps, FlatpakRun.Replace("[1/2] Verifying flathub:app/org.gimp.GIMP/x86_64/stable\u2026\n", "", StringComparison.Ordinal)), "packages.flatpak"), CheckStatus.Problem, "org.gimp.GIMP");
        LinuxSample.Is(await LinuxSample.CheckAsync(Flatpaks().Answer(OwnApps, "Something else\n"), "packages.flatpak"), CheckStatus.Incomplete);

        const string List = "snap list --all", Changes = "snap changes", NoSnaps = "No snaps are installed yet. Try 'snap install hello-world'.";
        const string Done = "ID   Status  Spawn       Ready       Summary\n1    Done    2026-10-05  2026-10-05  Initialize system state\n\n";
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Answer(List, "", 0, NoSnaps).Answer(Changes, Done), "packages.snap"), CheckStatus.Healthy);
        // Snap forgets old changes. Then it calls that an error, in these words from the program itself.
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Answer(List, "", 0, NoSnaps).Answer(Changes, "", 1, "error: no changes found\n"), "packages.snap"), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Answer(List, "", 0, NoSnaps).Answer(Changes, "", 1, "error: cannot communicate with server\n"), "packages.snap"), CheckStatus.Incomplete, "cannot communicate");
        // Handwritten after snap's documentation.
        const string Old = "Name    Version   Rev   Tracking       Publisher   Notes\ncore22  20260612  2010  latest/stable  canonical**  base,disabled\ncore22  20260805  2045  latest/stable  canonical**  base\n";
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Answer(List, Old).Answer(Changes, Done).Fact("/var/lib/snapd/snaps/core22_2010.snap", new FileFacts(77_000_000, 0, default)), "packages.snap"), CheckStatus.Information, "77 MB");
        var change = await LinuxSample.CheckAsync(new RecordedLinux().Answer(List, Old).Answer(Changes, Done + "7    Error   2026-12-22  2026-12-22  Refresh \"firefox\" snap\n"), "packages.snap");
        LinuxSample.Is(change, CheckStatus.Problem, "Refresh \"firefox\" snap");
        LinuxSample.Says(change, "snap change 7");
    }
}
