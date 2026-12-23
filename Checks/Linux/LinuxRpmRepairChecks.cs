using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Recipes;
using KillerBench.Engine.Linux;

/// <summary>
/// The package repairs of Fedora and openSUSE. The answers were recorded on Fedora 44 (dnf 5.4.1.0) and openSUSE Leap 16.1 (zypper 1.14.101).
/// The broken ones come from the same tools, asked about an altered copy of the package list. What is handwritten says so.
/// </summary>
internal static class LinuxRpmRepairChecks
{
    internal const string Fedora = "ID=fedora\nVERSION_ID=44\n", Leap = "ID=\"opensuse-leap\"\nVERSION_ID=\"16.1\"\n";
    private const string DnfLists = "/var/cache/libdnf5/fedora-cff72538bc9825a4/", ZypperLists = "/var/cache/zypp/raw/openSUSE:repo-oss/";

    internal static async Task RunAsync(string scratch)
    {
        await ListsAsync(scratch);
        await DownloadsAsync(scratch);
        await ReinstallAsync(scratch);
        await VerifyAsync(scratch);
        Console.WriteLine("PASS: on Fedora and openSUSE the package lists are refreshed, with a dead source named, downloads are deleted, and a damaged package is installed again in the same version or not at all. On openSUSE missing packages come back, and nothing goes for that; recorded output only.");
    }

    private const string VerifyPlan = "zypper --non-interactive --no-refresh --xmlout verify --dry-run --no-recommends --download in-advance", VerifyNow = "zypper --non-interactive --no-refresh verify --no-recommends --download in-advance";
    private const string Everything = @"rpm -qa --queryformat %{NAME}.%{ARCH}|%{EPOCHNUM}|%{VERSION}-%{RELEASE}\n", Installed = "bash.x86_64|0|5.2.37-160100.2.1\ngpg-pubkey.(none)|0|39db7c82-66c5d91a\ngpg-pubkey.(none)|0|09d9ea69-68595a8c\n";
    private const string Readline = "<to-install>\n<solvable type=\"package\" name=\"libreadline8\" edition=\"8.2.13-160100.2.1\" arch=\"x86_64\" repository=\"openSUSE:repo-oss\" summary=\"The Readline Library\">\n<description>The readline library is used by the Bourne Again Shell (bash, the\nstandard command interpreter) for easy editing of command lines.</description></solvable>\n</to-install>\n";

    /// <summary>openSUSE with a missing library. Only root can ask zypper for its plan. Everyone sees that something is missing.</summary>
    internal static RecordedLinux Missing(bool root)
    {
        var computer = Zypper(root).Answer(Everything, Installed);
        return root ? computer.Answer(VerifyPlan, Zypp(Readline, 1, "<message type=\"info\">Some of the dependencies of installed packages are broken. In order to fix these dependencies, the following actions need to be taken:</message>\n"))
            : computer.Answer("rpm -Va --nofiles --nodigest --nosignature", "Unsatisfied dependencies for bash-5.2.37-160100.2.1.x86_64:\n\tlibreadline.so.8()(64bit) is needed by (installed) bash-5.2.37-160100.2.1.x86_64\n", 1);
    }

    internal static void AllThere(RecordedLinux computer) => computer.Answer(VerifyPlan, Zypp("", 0, "<message type=\"info\">Dependencies of all installed packages are satisfied.</message>\n"));

    private static async Task VerifyAsync(string scratch)
    {
        const string Id = "packages.fix-dependencies";
        await using var desk = new RepairSample(scratch, Id);
        // The scan has no root and names the repair all the same, because it has seen what is wrong.
        LinuxSample.Require((await LinuxSample.CheckAsync(Missing(false), "packages.dependencies")).Repairs is [Id], "The check names the repair.");
        LinuxSample.Require((await desk.LookAsync(Missing(true))).Changes is [{ Value: "libreadline8.x86_64=8.2.13-160100.2.1", Detail: "new, 8.2.13-160100.2.1" }], "Every package is shown with its version.");
        foreach (int done in new[] { 0, 102, 103 }) await desk.RepairedAsync(Missing(true), Missing(true).Change(VerifyNow, AllThere, done), VerifyNow);
        await desk.UnprovenAsync(Missing(true), Missing(true).Change(VerifyNow, _ => { }), "libreadline8");
        var healthy = Missing(true);
        AllThere(healthy);
        await desk.NothingAsync(healthy, RecipeRunOutcome.Clear, "Everything fits together.");

        const string Bash = "<solvable type=\"package\" name=\"bash\" edition=\"5.2.36-1\" arch=\"x86_64\" edition-old=\"5.2.37-160100.2.1\" arch-old=\"x86_64\"/>\n";
        // Recorded: with only a removal as the way out, it asks which one to take and gives up by itself.
        const string Asks = "<?xml version='1.0'?>\n<stream>\n<message type=\"info\">Loading repository data...</message>\n<message type=\"info\">Reading installed packages...</message>\n<prompt id=\"1\">\n<description>Problem: 1: Detailed information: \n- the installed zypper-1.14.101-160100.1.1.x86_64 requires &apos;libreadline.so.8()(64bit)&apos;, but this requirement cannot be provided\nnot installable providers: libreadline8-8.2.13-160100.2.1.x86_64[openSUSE:repo-oss]\n\n Solution 1: Following actions will be done:\n  deinstallation of zypper-1.14.101-160100.1.1.x86_64\n</description>\n<text>Choose from above solutions by number or cancel</text>\n<option default=\"1\" value=\"c\" desc=\"Choose no solution and cancel.\"/>\n</prompt>\n</stream>\n";
        foreach (var (why, answer, exit, says) in new[]
        {
            ("Only a removal would help.", Asks, 4, "the installed zypper-1.14.101-160100.1.1.x86_64 requires 'libreadline.so.8()(64bit)'"),
            ("Nothing offers it.", "<?xml version='1.0'?>\n<stream>\n<message type=\"info\">Loading repository data...</message>\n<message type=\"info\">80 Problems:</message>\n<message type=\"info\">Problem: 1: nothing provides &apos;libreadline.so.8()(64bit)&apos; needed by the installed bash-5.2.37-160100.2.1.x86_64</message>\n</stream>\n", 4, "nothing provides 'libreadline.so.8()(64bit)' needed by"),
            ("A program would go.", Zypp(Readline + "<to-remove>\n<solvable type=\"package\" name=\"cups\" edition=\"2.4.16-1\" arch=\"x86_64\"/>\n</to-remove>\n", 2), 0, "cups.x86_64"),
            ("Something would become older.", Zypp(Readline + "<to-downgrade>\n" + Bash + "</to-downgrade>\n", 2), 0, "bash.x86_64"),
            // It stands in both lists and counts once.
            ("Something would come from somebody else.", Zypp(Readline + "<to-upgrade>\n" + Bash + "</to-upgrade>\n<to-change-vendor>\n" + Bash + "</to-change-vendor>\n", 2), 0, "bash.x86_64"),
            ("The computer starts with it.", Zypp(Readline.Replace("libreadline8", "kbd", StringComparison.Ordinal), 1), 0, "kbd.x86_64")
        })
        {
            var refused = await desk.LookAsync(Missing(true).Answer(VerifyPlan, answer, exit));
            LinuxSample.Require(refused is { Outcome: RecipeRunOutcome.NeedsAttention, Confirmation: null, Next: { } next } && next.Contains("sudo zypper verify --dry-run", StringComparison.Ordinal) && refused.Detail.Contains(says, StringComparison.Ordinal), why + " Then it isn't done: " + refused.Outcome + " " + refused.Detail + " " + refused.Next);
        }
        // zypper calls that a removal of glibc. It only takes the old entry out of the list, and that has to be said.
        var twice = await desk.LookAsync(Missing(true).Answer(Everything, Installed + "glibc.x86_64|0|2.40-160100.3.1\nglibc.x86_64|0|2.40-160100.4.1\n").Answer(@"rpm -q --whatprovides --queryformat %{NAME}.%{ARCH}\n multiversion(kernel)", "no package provides multiversion(kernel)\n", 1));
        LinuxSample.Require(twice is { Outcome: RecipeRunOutcome.NeedsAttention, Confirmation: null } && twice.Detail.Contains("glibc.x86_64", StringComparison.Ordinal) && twice.Detail.Contains("old", StringComparison.Ordinal), "What is there twice is explained: " + twice.Detail);

        // The same version from somebody else is another package.
        await using var again = new RepairSample(scratch, "packages.reinstall", "package");
        var vendor = await again.LookAsync(Damaged(false).Answer(ZypperPlan, Zypp(ZypperSame + ZypperSame.Replace("to-reinstall", "to-change-vendor", StringComparison.Ordinal), 1)), CxxOnLeap);
        LinuxSample.Require(vendor is { Outcome: RecipeRunOutcome.NeedsAttention, Confirmation: null }, "A package of another vendor isn't the same one: " + vendor.Outcome + " " + vendor.Detail);
        // On Fedora there is no such command. There the check shows what is wrong.
        LinuxSample.Require(LinuxRepairs.Find(Id) is { } fit && !LinuxRepairs.IsOffered(fit, Dnf(true)), "Fedora has no repair for this.");
    }

    internal static RecordedLinux Dnf(bool root) => Computer(root, Fedora).Tool("dnf", "dnf5", "rpm");
    internal static RecordedLinux Zypper(bool root) => Computer(root, Leap).Tool("zypper", "rpm");

    private static RecordedLinux Computer(bool root, string about) => new RecordedLinux { IsRoot = root, UserId = root ? 0u : 1000 }.File("/etc/os-release", about)
        .File("/proc/locks", "").File("/proc/self/mountinfo", "28 1 8:1 / / rw,relatime shared:1 - ext4 /dev/sda1 rw\n");

    internal const string Verify = "rpm -Va --nodeps", Library = "/usr/lib64/libstdc++.so.6.0.35", Cxx = "libstdc++.x86_64", CxxOnLeap = "libstdc++6.x86_64";
    private const string CxxVersion = "16.0.1-0.10.fc44", CxxVersionOnLeap = "16.2.0+git9497-160100.2.1";
    private const string DnfPlan = "dnf --setopt=cacheonly=metadata --setopt=install_weak_deps=0 reinstall --assumeno libstdc++-" + CxxVersion + ".x86_64";
    private const string ZypperPlan = "zypper --non-interactive --no-refresh --xmlout install --dry-run --force --no-recommends --download in-advance " + CxxOnLeap + "=" + CxxVersionOnLeap;
    // It says all of this and then ends with 1, because the answer to its question is no.
    private const string DnfSame = "Package                Arch   Version            Repository      Size\nReinstalling:\n libstdc++             x86_64 0:16.0.1-0.10.fc44 fedora       2.9 MiB\n   replacing libstdc++ x86_64 0:16.0.1-0.10.fc44 <unknown>    2.9 MiB\n\nTransaction Summary:\n Reinstalling:       1 package\n Replacing:          1 package\n\n";
    private const string DnfNo = "Updating and loading repositories:\nRepositories loaded.\nTotal size of inbound packages is 947 KiB. Need to download 947 KiB.\nAfter this operation, 0 B extra will be used (install 3 MiB, remove 3 MiB).\nOperation aborted by the user.\n";
    private const string ZypperSame = "<to-reinstall>\n<solvable type=\"package\" name=\"libstdc++6\" edition=\"" + CxxVersionOnLeap + "\" arch=\"x86_64\" repository=\"openSUSE:repo-oss\" edition-old=\"" + CxxVersionOnLeap + "\" arch-old=\"x86_64\" summary=\"The standard C++ shared library\">\n<description>The standard C++ library, needed for dynamically linked C++ programs.</description></solvable>\n</to-reinstall>\n";

    private static string Zypp(string groups, int packages, string after = "") => "<?xml version='1.0'?>\n<stream>\n<message type=\"info\">Loading repository data...</message>\n<message type=\"info\">Reading installed packages...</message>\n<install-summary download-size=\"735964\" space-usage-diff=\"0\" space-usage-installed=\"1241376\" space-usage-removed=\"1241376\" packages-to-change=\"" + packages + "\" need-restart=\"0\" need-reboot=\"0\">\n"
        + groups + "</install-summary>\n" + after + "<prompt id=\"0\">\n<text>Backend:  classic_rpmtrans --dry-run\nContinue?</text>\n<option default=\"1\" value=\"y\" desc=\"Yes, accept the summary and proceed with installation/removal of packages.\"/>\n</prompt>\n</stream>\n";

    /// <summary>A computer with damaged files of the C++ library and of the kernel, as root sees it.</summary>
    internal static RecordedLinux Damaged(bool fedora, bool root = true)
    {
        string package = fedora ? Cxx : CxxOnLeap, kernel = fedora ? "kernel-core.x86_64" : "kernel-default.x86_64", image = "/usr/lib/modules/7.3.10/vmlinuz";
        var computer = (fedora ? Dnf(root) : Zypper(root))
            .Answer(Verify, "S.5....T.    " + Library + "\nmissing     /usr/share/gcc-16/python/libstdcxx/__init__.py\nS.5....T.  c /etc/dnf/dnf.conf\n.......T.    /usr/bin/ls\nS.5....T.    " + image + "\n", 1)
            .Answer("rpm -qf --queryformat %{NAME}.%{ARCH}\\n " + Library + " /usr/share/gcc-16/python/libstdcxx/__init__.py " + image, package + "\n" + package + "\n" + kernel + "\n")
            .Answer("rpm -V --nodeps " + package, "S.5....T.    " + Library + "\nmissing     /usr/share/gcc-16/python/libstdcxx/__init__.py\n", 1)
            .Answer("rpm -q --queryformat %{EPOCHNUM}|%{VERSION}-%{RELEASE}\\n " + package, "0|" + (fedora ? CxxVersion : CxxVersionOnLeap) + "\n")
            .Answer("rpm -q --scripts " + package, "postinstall program: /sbin/ldconfig\n");
        return fedora ? computer.Answer(DnfPlan, DnfSame, 1, DnfNo) : computer.Answer(ZypperPlan, Zypp(ZypperSame, 1));
    }

    private static async Task ReinstallAsync(string scratch)
    {
        const string Id = "packages.reinstall";
        await using var desk = new RepairSample(scratch, Id, "package");
        foreach (var (fedora, package, version, change, command) in new[]
        {
            (true, Cxx, CxxVersion, "dnf --setopt=cacheonly=metadata --setopt=install_weak_deps=0 reinstall --assumeyes libstdc++-" + CxxVersion + ".x86_64", "sudo dnf reinstall "),
            (false, CxxOnLeap, CxxVersionOnLeap, "zypper --non-interactive --no-refresh install --force --no-recommends --download in-advance " + CxxOnLeap + "=" + CxxVersionOnLeap, "sudo zypper install --force ")
        })
        {
            string check = "rpm -V --nodeps " + package, versions = "rpm -q --queryformat %{EPOCHNUM}|%{VERSION}-%{RELEASE}\\n " + package, scripts = "rpm -q --scripts " + package, plan = fedora ? DnfPlan : ZypperPlan;
            var found = await desk.LookAsync(Damaged(fedora));
            LinuxSample.Require(found.Choices is [{ Detail: "2 files" } only] && only.Value == package && found.Detail.Contains(fedora ? "kernel-core" : "kernel-default", StringComparison.Ordinal), "The package can be picked, and the kernel is named as one that can't: " + found.Outcome + " " + found.Detail);
            LinuxSample.Require((await desk.LookAsync(Damaged(fedora), package)).Changes is [var same] && same.Value == package + "=" + version, "The very same version comes back.");
            var scan = await LinuxSample.CheckAsync(Damaged(fedora), "packages.damaged");
            LinuxSample.Require(scan.Repairs is [Id] && scan.Next?.Contains(command + "NAME", StringComparison.Ordinal) == true, "The check names the repair and the command: " + scan.Next);

            await desk.RepairedAsync(Damaged(fedora), Damaged(fedora).Change(change, computer => computer.Answer(check, "")), change, package);
            await desk.UnprovenAsync(Damaged(fedora), Damaged(fedora).Change(change, _ => { }), "libstdc++.so", package);
            // The power went between the new entry and the removal of the old one.
            await desk.UnprovenAsync(Damaged(fedora), Damaged(fedora).Change(change, computer => computer.Answer(check, "").Answer(versions, "0|" + version + "\n0|" + version + "\n")), "2 times", package);

            // The way out was measured: dnf puts the newer one in place of both, and zypper takes the old entry away.
            var twice = await desk.LookAsync(Damaged(fedora).Answer(versions, "0|99.10-1\n0|99.9-1\n"), package);
            LinuxSample.Require(twice is { Outcome: RecipeRunOutcome.NeedsAttention, Confirmation: null } && twice.Next?.Contains(fedora ? "sudo dnf reinstall libstdc++-99.10-1.x86_64" : "sudo zypper verify", StringComparison.Ordinal) == true, "What is there twice needs another way out: " + twice.Detail + " " + twice.Next);

            // Without a real Fedora or openSUSE to start, nobody has tried what happens to the startup files.
            foreach (var starts in new[] { Damaged(fedora).Answer(scripts, "posttrans scriptlet (using /bin/sh):\nif test -x /usr/lib/module-init-tools/regenerate-initrd-posttrans; then\n"), Damaged(fedora).Answer(scripts, "posttrans scriptlet (using /bin/sh):\ndracut -f --kver x\n") })
                LinuxSample.Require(await desk.LookAsync(starts, package) is { Outcome: RecipeRunOutcome.NeedsAttention, Confirmation: null, Next: { } next } && next.Contains(command, StringComparison.Ordinal), "A package that writes startup files is left to a person, with the command.");
            string kernel = fedora ? "kernel-core.x86_64" : "kernel-default.x86_64";
            LinuxSample.Require(await desk.LookAsync(Damaged(fedora), kernel) is { Outcome: RecipeRunOutcome.NeedsAttention, Confirmation: null, Next: { } line } && line.Contains(command + kernel.Split('.')[0], StringComparison.Ordinal), "The kernel gets only its command, even when someone asks for it.");

            foreach (var (why, answer, exit, error) in fedora ? new[]
            {
                ("The version isn't offered any more.", "", 1, "Updating and loading repositories:\nRepositories loaded.\nFailed to resolve the transaction:\nPackages for argument 'libstdc++-16.0.1-0.10.fc44.x86_64' installed, but not available.\n"),
                ("Nothing knows it.", "", 1, "Updating and loading repositories:\nRepositories loaded.\nFailed to resolve the transaction:\nNo match for argument: libstdc++-16.0.1-0.10.fc44.x86_64\n"),
                ("Something else would come with it.", DnfSame.Replace("\n\nTransaction Summary:\n", "\nInstalling dependencies:\n libgcc                x86_64 0:16.0.1-0.10.fc44 fedora     266.6 KiB\n\nTransaction Summary:\n Installing:         1 package\n", StringComparison.Ordinal), 1, DnfNo),
                ("Something would go.", DnfSame.Replace("\n\nTransaction Summary:\n", "\nRemoving dependent packages:\n cups                  x86_64 1:2.4.16-3.fc44    fedora       7.8 MiB\n\nTransaction Summary:\n Removing:           1 package\n", StringComparison.Ordinal), 1, DnfNo),
                ("It takes the place of another package.", DnfSame.Replace("\n\nTransaction Summary:", "\n   replacing libstdcxx x86_64 0:15.0-1.fc43      <unknown>    2.9 MiB\n\nTransaction Summary:", StringComparison.Ordinal).Replace("Replacing:          1 package", "Replacing:          2 packages", StringComparison.Ordinal), 1, DnfNo)
            }
            : new[]
            {
                ("The version isn't offered any more.", "<?xml version='1.0'?>\n<stream>\n<message type=\"info\">Loading repository data...</message>\n<message type=\"error\">No provider of &apos;libstdc++6.x86_64=16.2.0+git9497-160100.2.1&apos; found.</message>\n</stream>\n", 104, ""),
                ("It would become another version.", Zypp(ZypperSame.Replace("to-reinstall", "to-upgrade", StringComparison.Ordinal).Replace(" edition=\"" + CxxVersionOnLeap, " edition=\"16.3.0-160100.1.1", StringComparison.Ordinal), 1), 0, ""),
                ("Something else would come with it.", Zypp(ZypperSame + "<to-install>\n<solvable type=\"package\" name=\"libgcc_s1\" edition=\"16.2.0-1\" arch=\"x86_64\"/>\n</to-install>\n", 2), 0, ""),
                ("Something would go.", Zypp(ZypperSame + "<to-remove>\n<solvable type=\"package\" name=\"cups\" edition=\"2.4.16-1\" arch=\"x86_64\"/>\n</to-remove>\n", 2), 0, "")
            })
            {
                var refused = await desk.LookAsync(Damaged(fedora).Answer(plan, answer, exit, error), package);
                LinuxSample.Require(refused is { Outcome: RecipeRunOutcome.NeedsAttention, Confirmation: null, Next: not null }, why + " Then it isn't done: " + refused.Outcome + " " + refused.Detail);
            }
            // zypper calls it a success when no source has the package at all. Recorded on Leap 16.1.
            if (!fedora)
            {
                const string Gone = "<?xml version='1.0'?>\n<stream>\n<message type=\"info\">Package &apos;libstdc++6&apos; is not available in your repositories. Cannot reinstall, upgrade, or downgrade.</message>\n<install-summary download-size=\"0\" space-usage-diff=\"0\" space-usage-installed=\"0\" space-usage-removed=\"0\" packages-to-change=\"0\" need-restart=\"0\" need-reboot=\"0\">\n</install-summary>\n<message type=\"info\">Nothing to do.</message>\n</stream>\n";
                var gone = await desk.LookAsync(Damaged(fedora).Answer(plan, Gone), package);
                LinuxSample.Require(gone is { Outcome: RecipeRunOutcome.NeedsAttention, Confirmation: null } && gone.Detail.Contains("don't have " + package, StringComparison.Ordinal), "It says that no source has it: " + gone.Detail);
            }
            // An answer that doesn't add up isn't believed.
            foreach (var (answer, exit, error) in fedora ? new[] { (DnfSame.Replace(" Reinstalling:       1 package\n", " Reinstalling:       2 packages\n", StringComparison.Ordinal), 1, DnfNo), ("", 1, "Updating and loading repositories:\nCache-only enabled but no cache for repository \"fedora\"\n"), ("Nothing to do.\n", 0, "") }
                : new[] { (Zypp(ZypperSame, 2), 0, ""), ("", 7, "System management is locked by the application with pid 812 (zypper).\n"), ("<stream>", 0, "") })
                LinuxSample.Require(await desk.LookAsync(Damaged(fedora).Answer(plan, answer, exit, error), package) is { Outcome: RecipeRunOutcome.Unknown, Confirmation: null }, "What can't be read isn't a plan: " + answer + error);

            // The download failed. Nothing was changed, and that is certain.
            var stopped = await desk.RepairAsync(Damaged(fedora), fedora ? Damaged(fedora).Change(change, _ => { }, 1, "Updating and loading repositories:\nRepositories loaded.\nTotal size of inbound packages is 947 KiB. Need to download 947 KiB.\nFailed to download packages\n Librepo error: Cannot download libstdc++: All mirrors were tried\n")
                : Damaged(fedora).Change(change, _ => { }, 8, "Problem retrieving the package file from the repository:\nCurl error 7: Failed to connect to cdn.opensuse.org\n"), package);
            LinuxSample.Require(stopped.Repair is { Outcome: RecipeRunOutcome.Blocked, Uncertain: false } && desk.Open.Count == 0 && stopped.Repair.Detail.Contains(fedora ? "Failed to download packages" : "Curl error 7", StringComparison.Ordinal), "Without the download nothing was changed: " + stopped.Repair?.Outcome + " " + stopped.Repair?.Detail);
            // rpm had started. Nobody knows how far it came.
            var broken = await desk.RepairAsync(Damaged(fedora), Damaged(fedora).Change(change, _ => { }, fedora ? 1 : 8, fedora ? "Transaction failed: Rpm transaction failed.\n" : "Installation of libstdc++6 failed:\nError: Subprocess failed.\n"), package);
            LinuxSample.Require(broken.Repair is { Uncertain: true } && desk.Open.Count == 1, "After rpm has started, a failure stays open: " + broken.Repair?.Outcome + " " + broken.Repair?.Detail);
            await desk.CloseAsync(Damaged(fedora));
        }

        // dnf writes a zero where there is no epoch, and zypper leaves it out. The number itself counts for both.
        var epoch = Damaged(true).Answer("rpm -q --queryformat %{EPOCHNUM}|%{VERSION}-%{RELEASE}\\n " + Cxx, "1|" + CxxVersion + "\n").Answer(DnfPlan.Replace("libstdc++-", "libstdc++-1:", StringComparison.Ordinal), DnfSame.Replace(" 0:", " 1:", StringComparison.Ordinal), 1, DnfNo);
        LinuxSample.Require((await desk.LookAsync(epoch, Cxx)).Changes is [{ Value: Cxx + "=1:" + CxxVersion }], "The number before the version is part of it.");
    }

    private static async Task ListsAsync(string scratch)
    {
        const string Id = "packages.refresh-lists";
        static FileFacts Days(double ago) => new(0, 0, new DateTimeOffset(2026, 12, 23, 18, 0, 0, TimeSpan.Zero).AddDays(-ago));
        await using var desk = new RepairSample(scratch, Id);
        // The first lines are the ones that dnf says every time, so the reason is further down.
        const string DnfDead = """
            Updating and loading repositories:
             Fedora 44 - x86_64                     100% |  57.4 KiB/s |  21.0 KiB |  00m00s
             dead                                   ???% |   0.0   B/s |   0.0   B |  00m00s
            >>> Curl error (7): Could not connect to server for http://127.0.0.1:9/repodata/repomd.xml [Failed to connect to 127.0.0.1 port 9 after 11 ms: Could not connect to server] - http://127.0.0.1:9/repodata/repomd.xml
            >>> Usable URL not found
            Failed to download metadata (baseurl: "http://127.0.0.1:9/") for repository "dead": Usable URL not found

            """;
        const string ZypperDead = """
            Repository 'dead' is invalid.
            [dead|http://127.0.0.1:9/] Failed to retrieve new repository metadata.
            History:
             - [|] Error trying to read from 'http://127.0.0.1:9/'
            Please check if the URIs defined for this repository are pointing to a valid repository.
            Skipping repository 'dead' because of the above error.
            Some of the repositories have not been refreshed because of an error.

            """;
        foreach (var (computer, lists, refresh, exit, dead) in new (Func<bool, RecordedLinux>, string, string, int, string)[]
        {
            // Fedora's sources may be missing without an error, and that is switched off here.
            (Dnf, DnfLists + "repodata/repomd.xml", "dnf --refresh --setopt=*.skip_if_unavailable=0 makecache", 1, DnfDead),
            (Zypper, ZypperLists + "repodata/repomd.xml", "zypper --non-interactive refresh", 4, ZypperDead)
        })
        {
            RecordedLinux Old(bool root) => computer(root).Fact(lists, Days(40));
            LinuxSample.Require((await LinuxSample.CheckAsync(Old(false), "packages.lists")).Repairs is [Id], "The check names the repair.");
            await desk.RepairedAsync(Old(false), Old(true).Change(refresh, system => system.Fact(lists, Days(0))), refresh);
            await desk.UnprovenAsync(Old(false), Old(true).Change(refresh, _ => { }), "40 days");
            await desk.NothingAsync(computer(false).Fact(lists, Days(2)), RecipeRunOutcome.Clear, "New lists are left alone.");
            var answer = await desk.RepairAsync(Old(false), Old(true).Change(refresh, _ => { }, exit, dead));
            LinuxSample.Require(answer.Repair is { Outcome: RecipeRunOutcome.Blocked } && answer.Repair.Detail.Contains("dead", StringComparison.Ordinal) && desk.Open.Count == 0, "The source that doesn't answer is named: " + answer.Repair?.Outcome + " " + answer.Repair?.Detail);
        }

        // dnf downloads for minutes before it takes the lock of rpm. Its own lock says so earlier.
        const string Lock = "/usr/lib/sysimage/libdnf5/system-repo.lock";
        var busy = Dnf(false).Fact(DnfLists + "repodata/repomd.xml", Days(40)).Fact(Lock, new FileFacts(0, 0, default) { Inode = 77, DeviceMajor = 8, DeviceMinor = 1 })
            .File("/proc/locks", "1: POSIX  ADVISORY  WRITE 4711 08:01:77 0 EOF\n").File("/proc/4711/comm", "dnf\n").File("/proc/4711/stat", "4711 (dnf) S 1 1 1 0 -1 0 0 0 0 0 0 0 0 0 20 0 1 0 100 0 0\n").File("/proc/uptime", "9000 1\n");
        LinuxSample.Require((await desk.LookAsync(busy)) is { Confirmation: null } waits && waits.Detail.Contains("dnf is working on packages", StringComparison.Ordinal), "It waits for a dnf that only downloads so far.");
    }

    private static async Task DownloadsAsync(string scratch)
    {
        const string Id = "packages.clear-downloads", Folder = "/var/cache/zypp/packages/openSUSE:repo-oss/";
        await using var desk = new RepairSample(scratch, Id);
        // zypper keeps them in folders of different depth, one of them hidden, and beside what isn't a package.
        foreach (var (computer, files, clean) in new (Func<bool, RecordedLinux>, string[], string)[]
        {
            (Dnf, [DnfLists + "packages/cups-2.4.16-3.fc44.x86_64.rpm", "/var/cache/libdnf5/gone-0123456789abcdef/packages/acl-2.3.2-6.fc44.x86_64.rpm"], "dnf clean packages"),
            (Zypper, [Folder + "%2E%2E/x86_64/cups-2.4.16-160100.2.1.x86_64.rpm", Folder + ".preload/acl-2.3.2-160100.2.1.x86_64.rpm"], "zypper --non-interactive clean")
        })
        {
            RecordedLinux Kept(bool root) => computer(root).Fact(files[0], new(310_000_000, 0, default)).Fact(files[1], new(40_000_000, 0, default)).File(DnfLists + "repodata/repomd.xml", "").File(Folder + "x86_64/notes.txt", "");
            LinuxSample.Require((await desk.LookAsync(Kept(false))).Detail.Contains("350 MB", StringComparison.Ordinal), "It says how much room it makes: " + (await desk.LookAsync(Kept(false))).Detail);
            await desk.RepairedAsync(Kept(false), Kept(true).Change(clean, system => system.Gone(files[0]).Gone(files[1])), clean);
            await desk.UnprovenAsync(Kept(false), Kept(true).Change(clean, system => system.Gone(files[0])), "still there: 1");
            await desk.NothingAsync(Kept(false).Gone(files[0]).Gone(files[1]), RecipeRunOutcome.Clear, "Nothing was downloaded.");
        }
    }
}
