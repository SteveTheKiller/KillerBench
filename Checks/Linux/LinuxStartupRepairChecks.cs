using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Recipes;
using KillerBench.Engine.Linux;

/// <summary>The repairs of what the computer starts with. The answers follow the sources of dpkg, initramfs-tools and GRUB. That a computer really starts afterwards is a matter for the lab.</summary>
internal static class LinuxStartupRepairChecks
{
    private const string Older = "6.12.90+deb13.1-amd64", Old = "6.12.117+deb13-amd64", Second = "6.12.121+deb13-amd64", Newest = "6.12.130+deb13-amd64";
    private const string Menu = "/boot/grub/grub.cfg", Copy = "/boot/grub/grub.cfg.killerbench";
    private const string Packages = @"dpkg-query --show --showformat=${db:Status-Abbrev}|${binary:Package}|${Version}|${Installed-Size}\n linux-*";

    internal static async Task RunAsync(string scratch)
    {
        await KernelAsync(scratch);
        await StartupFileAsync(scratch);
        await MenuAsync(scratch);
        Console.WriteLine("PASS: an old Linux kernel is removed only when two others stay, a startup file is written only where it fits, and the boot menu only when it keeps every kernel and every other system; handwritten answers only.");
    }

    private static FileFacts Megabytes(int size) => new(size * 1_000_000L, 0, default);

    private static RecordedLinux Computer(bool root, string running, params string[] kernels)
    {
        var computer = LinuxPackageRepairChecks.Apt(root).File("/proc/sys/kernel/osrelease", running + "\n").File("/proc/self/mountinfo", "80 65 8:2 / / rw,relatime - ext4 /dev/sda2 rw\n85 80 8:1 / /boot rw,relatime - ext4 /dev/sda1 rw\n")
            .Space("/boot", new(1_000_000_000, 300_000_000, 60000, 59000)).Tool("update-initramfs", "update-grub");
        foreach (string kernel in kernels) computer.File("/lib/modules/" + kernel + "/modules.dep", "").Fact("/boot/vmlinuz-" + kernel, Megabytes(12)).Fact("/boot/initrd.img-" + kernel, Megabytes(60));
        return computer.Answer(Packages, Owned(kernels));
    }

    private static string Owned(params string[] kernels) => "un |linux-doc||\nii |linux-base|4.12|200\nii |linux-image-amd64|6.12.130-1|14\n" + string.Concat(kernels.Select(kernel => "ii |linux-image-" + kernel + "|" + Version(kernel) + "|100000\nrc |linux-headers-" + kernel + "|" + Version(kernel) + "|\n"));
    private static string Version(string kernel) => kernel.Split('+')[0] + "-1";
    private static string Dry(string kernel) => "dpkg --dry-run --purge linux-image-" + kernel + " linux-headers-" + kernel;
    private static string Purge(string kernel) => "dpkg --purge linux-image-" + kernel + " linux-headers-" + kernel;
    private static string Would(string kernel) => "Would remove or purge linux-image-" + kernel + " (" + Version(kernel) + ") ...\nWould remove or purge linux-headers-" + kernel + " (" + Version(kernel) + ") ...\n";
    private static string Entry(string kernel, bool startupFile = true) => "menuentry 'Debian GNU/Linux, with Linux " + kernel + "' --class debian {\n\tlinux\t/vmlinuz-" + kernel + " root=UUID=1111 ro quiet\n" + (startupFile ? "\tinitrd\t/initrd.img-" + kernel + "\n" : "") + "}\n";

    private static async Task KernelAsync(string scratch)
    {
        const string Id = "boot.remove-kernel";
        static RecordedLinux Four(bool root, string running = Second) => Computer(root, running, Older, Old, Second, Newest).Answer(Dry(Old), Would(Old)).File(Menu, Entry(Newest) + Entry(Second) + Entry(Old) + Entry(Older));
        static void Removed(RecordedLinux computer) => computer.Gone("/boot/vmlinuz-" + Old).Gone("/boot/initrd.img-" + Old).Gone("/lib/modules/" + Old + "/modules.dep").Answer(Packages, Owned(Older, Second, Newest)).File(Menu, Entry(Newest) + Entry(Second) + Entry(Older));
        await using var desk = new RepairSample(scratch, Id, "kernel");

        // The running and the newest one stay. When that is the same one, the next newest stays too, and so it does when nobody knows which one runs.
        LinuxSample.Require((await desk.LookAsync(Four(false))).Choices is [{ Value: Older }, { Value: Old, Detail: "162 MB" }], "Only what isn't needed can be picked.");
        foreach (string running in new[] { Newest, "6.18.0-custom" }) LinuxSample.Require((await desk.LookAsync(Four(false, running))).Choices is [{ Value: Older }, { Value: Old }], "Two always stay, with " + running + ".");
        LinuxSample.Require((await desk.LookAsync(Four(false, Older))).Choices is [{ Value: Old }, { Value: Second }], "An old one that is running stays.");
        await desk.NothingAsync(Computer(false, Newest, Second, Newest), RecipeRunOutcome.Clear, "With two there is nothing to remove.");
        LinuxSample.Require((await LinuxSample.CheckAsync(Four(false).Space("/boot", new(500_000_000, 40_000_000, 60000, 59000)), "storage.boot")).Repairs is [Id], "The check names the repair.");

        // What a person put on hold, and what no package brought, is theirs.
        LinuxSample.Require((await desk.LookAsync(Four(false).Answer(Packages, Owned(Old, Second, Newest).Replace("ii |linux-image-" + Old, "hi |linux-image-" + Old, StringComparison.Ordinal)))).Choices is null, "A held kernel and one from elsewhere stay.");
        // The computer has to start with one of those that stay.
        await desk.NothingAsync(Four(false).Gone("/boot/initrd.img-" + Second).Fact("/boot/initrd.img-" + Newest, Megabytes(0)), RecipeRunOutcome.NeedsAttention, "None of the others can start.");
        LinuxSample.Require((await desk.LookAsync(Four(false).Gone("/boot/initrd.img-" + Newest))).Choices?.Count == 2, "A full /boot leaves the newest one half done. That is what this is for.");

        LinuxSample.Require((await desk.LookAsync(Four(false), Old)).Changes is [{ Value: "linux-image-" + Old + "=6.12.117-1" }, { Value: "linux-headers-" + Old + "=6.12.117-1" }], "Every package is shown.");
        var needed = await desk.LookAsync(Four(false).Answer(Dry(Old), "", 0, "dpkg: dependency problems prevent removal of linux-image-" + Old + ":\n wireguard-old depends on linux-image-" + Old + ".\n\ndpkg: error processing package linux-image-" + Old + " (--purge):\n dependency problems - not removing\nErrors were encountered while processing:\n linux-image-" + Old + "\n"), Old);
        LinuxSample.Require(needed is { Outcome: RecipeRunOutcome.NeedsAttention, Confirmation: null } && needed.Detail.Contains("wireguard-old", StringComparison.Ordinal), "What something else needs stays: " + needed.Outcome + " " + needed.Detail);

        LinuxSample.Require((await desk.LookAsync(Four(false).Gone("/boot/initrd.img-" + Newest), Old)).Detail.Contains("only " + Second + " can start", StringComparison.Ordinal), "Before a person confirms, it says that one kernel is left that can start.");
        LinuxSample.Require(!(await desk.LookAsync(Four(false), Old)).Detail.Contains("can start", StringComparison.Ordinal), "With two that can start there is nothing to say.");

        await desk.RepairedAsync(Four(false), Four(true).Change(Purge(Old), Removed), Purge(Old), Old);
        await desk.UnprovenAsync(Four(false), Four(true).Change(Purge(Old), computer => { Removed(computer); foreach (string other in new[] { Older, Second, Newest }) computer.Gone("/boot/initrd.img-" + other); }), "no kernel is left", Old);
        await desk.UnprovenAsync(Four(false), Four(true).Change(Purge(Old), _ => { }), Old, Old);
        await desk.UnprovenAsync(Four(false), Four(true).Change(Purge(Old), computer => { Removed(computer); computer.File(Menu, Entry(Newest) + Entry(Old)); }), "boot menu", Old);
        // Whoever asks, the helper looks for itself. Here the old one is running, and there the newest one is called old.
        foreach (var (target, claimed, root) in new[]
        {
            (Old, Four(false), Four(true, Old)),
            (Newest, Computer(false, Second, Second, Newest, "6.12.140+deb13-amd64").Answer(Dry(Newest), Would(Newest)), Four(true).Answer(Dry(Newest), Would(Newest)))
        })
        {
            LinuxSample.Require((await desk.LookAsync(claimed, target)).Confirmation is not null, "The claim itself has to fit: " + target);
            var answer = await desk.LieAsync(claimed, root.Change(Purge(target), Removed), target);
            LinuxSample.Require(answer.Repair is { Outcome: not RecipeRunOutcome.Repaired } && !root.Asked.Contains(Purge(target)), "The running and the newest kernel stay: " + target + " " + answer.Repair?.Detail);
        }
    }

    private static async Task StartupFileAsync(string scratch)
    {
        const string Id = "boot.write-startup-file", File = "/boot/initrd.img-" + Newest, Create = "update-initramfs -c -k " + Newest, List = "lsinitramfs " + File;
        const string Whole = "usr/lib/modules/" + Newest + "/kernel/drivers/ata/ahci.ko.xz\ninit\n";
        static RecordedLinux Without(bool root) => Computer(root, Second, Second, Newest).Gone(File).File(Menu, Entry(Newest) + Entry(Second));
        static void Written(RecordedLinux computer) => computer.Fact(File, Megabytes(60)).Answer(List, Whole);
        await using var desk = new RepairSample(scratch, Id, "kernel");

        LinuxSample.Require((await desk.LookAsync(Without(false))).Choices is [{ Value: Newest }], "Only the kernel without its file can be picked.");
        LinuxSample.Require((await desk.LookAsync(Without(false).Fact(File, Megabytes(0)))).Choices is [{ Value: Newest }], "A file that was cut off counts as missing.");
        LinuxSample.Require((await LinuxSample.CheckAsync(Without(false), "boot.startup-files")).Repairs is [Id], "The check names the repair.");
        await desk.NothingAsync(Computer(false, Second, Second, Newest), RecipeRunOutcome.Clear, "Every kernel has its file.");
        await desk.NothingAsync(Without(false).Space("/boot", new(500_000_000, 50_000_000, 60000, 59000)), RecipeRunOutcome.NeedsAttention, "It wouldn't fit.");
        LinuxSample.Require((await desk.LookAsync(Without(false).Space("/boot", new(500_000_000, 50_000_000, 60000, 59000)))).Next is { } stuck && stuck.Contains("nothing that can be removed", StringComparison.Ordinal), "With only two kernels it doesn't send anyone in a circle.");
        await desk.NothingAsync(Without(false).Gone("/lib/modules/" + Newest + "/modules.dep").File("/lib/modules/" + Newest + "/build", ""), RecipeRunOutcome.NeedsAttention, "Without its drivers the file would be useless.");

        await desk.RepairedAsync(Without(false), Without(true).Change(Create, Written), Create, Newest);
        await desk.UnprovenAsync(Without(false), Without(true).Change(Create, _ => { }), "still", Newest);
        await desk.UnprovenAsync(Without(false), Without(true).Change(Create, computer => computer.Fact(File, Megabytes(60)).Answer(List, "usr/lib/modules/" + Second + "/kernel/drivers/ata/ahci.ko.xz\n")), "drivers", Newest);
        // The menu was written while the file was missing, so it starts this kernel without it.
        await desk.UnprovenAsync(Without(false), Without(true).File(Menu, Entry(Newest, startupFile: false) + Entry(Second)).Change(Create, Written), "boot menu", Newest);
        LinuxSample.Require((await desk.LieAsync(Without(false), Computer(true, Second, Second, Newest), Newest)).Repair?.Outcome is RecipeRunOutcome.Clear or RecipeRunOutcome.NeedsAttention, "A file that is there isn't written again.");
        // dracut lists its files with another tool.
        await desk.RepairedAsync(Without(false), Without(true).Change(Create, computer => computer.Fact(File, Megabytes(60)).Answer("lsinitrd " + File, "-rw-r--r--   1 root     root        12345 Dec 23 08:00 usr/lib/modules/" + Newest + "/kernel/drivers/ata/ahci.ko.zst\n")), Create, Newest);
    }

    private static async Task MenuAsync(string scratch)
    {
        const string Id = "boot.write-menu", Write = "update-grub", Practice = "grub-mkconfig", Keep = "cp --force --preserve -- " + Menu + " " + Copy, Valid = "grub-script-check " + Menu;
        const string Windows = "menuentry 'Windows Boot Manager (on /dev/nvme0n1p1)' --class windows --class os $menuentry_id_option 'osprober-efi-7A1B-2C3D' {\n\tchainloader /EFI/Microsoft/Boot/bootmgfw.efi\n}\n";
        static string Both() => Entry(Newest) + Entry(Second);
        static RecordedLinux Lacks(bool root, string more = "", string? practice = null) => Computer(root, Second, Second, Newest).File(Menu, Entry(Second) + more).Answer(Practice, practice ?? Both() + more).Answer(Valid, "");
        static RecordedLinux Keeps(RecordedLinux computer) => computer.Change(Keep, kept => kept.File(Copy, kept.ReadText(Menu)));
        await using var desk = new RepairSample(scratch, Id);

        LinuxSample.Require((await desk.LookAsync(Lacks(true))).Changes is [{ Value: Newest }], "It shows which kernel comes onto the menu.");
        var check = await LinuxSample.CheckAsync(Lacks(true), "boot.menu");
        LinuxSample.Is(check, CheckStatus.Problem, Newest);
        LinuxSample.Require(check.Repairs is [Id], "The check names the repair.");
        // Listed, but without its startup file: that kernel stops before it finds its disk.
        check = await LinuxSample.CheckAsync(Computer(true, Second, Second, Newest).File(Menu, Entry(Newest, startupFile: false) + Entry(Second)), "boot.menu");
        LinuxSample.Is(check, CheckStatus.Problem, Newest);
        LinuxSample.Require(check.Items is [{ Detail: { } detail }] && detail.Contains("startup file", StringComparison.Ordinal), "It says what is missing.");

        await desk.NothingAsync(Computer(true, Second, Second, Newest).File(Menu, Both()), RecipeRunOutcome.Clear, "The menu is complete.");
        await desk.NothingAsync(Lacks(true).Gone("/boot/initrd.img-" + Newest), RecipeRunOutcome.NeedsAttention, "First that kernel needs its startup file, because the newest one starts by itself.");
        await desk.NothingAsync(Lacks(true).Space("/boot", new(500_000_000, 1_000_000, 60000, 59000)), RecipeRunOutcome.NeedsAttention, "On a full disk the menu would be cut off.");

        var works = Keeps(Lacks(true)).Change(Write, computer => computer.File(Menu, Both()));
        await desk.RepairedAsync(Lacks(true), works, Write);
        LinuxSample.Require(works.ReadText(Copy) == Entry(Second) && works.Asked.IndexOf(Keep) < works.Asked.IndexOf(Write), "The old menu is kept first.");
        await desk.RepairedAsync(Lacks(true, Windows), Keeps(Lacks(true, Windows)).Change(Write, computer => computer.File(Menu, Both() + Windows)), Write);
        await desk.UnprovenAsync(Lacks(true), Keeps(Lacks(true)).Change(Write, _ => { }), Newest);
        await desk.UnprovenAsync(Lacks(true), Keeps(Lacks(true)).Change(Write, computer => computer.File(Menu, Both()).Answer(Valid, "", 1, "error: syntax error.\n")), "syntax error");
        await desk.UnprovenAsync(Lacks(true, Windows), Keeps(Lacks(true, Windows)).Change(Write, computer => computer.File(Menu, Both())), "Windows Boot Manager");

        // Nothing is written when the practice run already shows that something would be missing, or when there is no copy to go back to.
        foreach (var (why, says, root) in new[]
        {
            ("Windows would be gone.", "Windows Boot Manager", Keeps(Lacks(true, Windows, Both()))), ("The new menu lacks it too.", Newest, Keeps(Lacks(true, "", Entry(Second)))),
            ("The practice run failed.", "bad substitution", Keeps(Lacks(true).Answer(Practice, "", 1, "/etc/default/grub: 12: bad substitution\n"))),
            // Ubuntu's says first which settings it reads.
            ("The settings have a mistake.", "Syntax error", Keeps(Lacks(true).Answer(Practice, "", 2, "Sourcing file `/etc/default/grub'\n/usr/sbin/grub-mkconfig: 163: /etc/default/grub: Syntax error: end of file unexpected (expecting \")\")\n"))), ("There is no copy.", "No space left", Lacks(true).Change(Keep, _ => { }, 1, "cp: error writing: No space left on device\n"))
        })
        {
            root.Change(Write, _ => throw new InvalidOperationException("The menu was written."));
            var answer = await desk.RepairAsync(Lacks(true, says.StartsWith("Windows", StringComparison.Ordinal) ? Windows : ""), root);
            LinuxSample.Require(answer.Repair is { Outcome: RecipeRunOutcome.Blocked, Uncertain: false } && !root.Asked.Contains(Write) && answer.Repair.Detail.Contains(says, StringComparison.Ordinal) && desk.Open.Count == 0, why + " Then the menu stays as it is: " + answer.Repair?.Outcome + " " + answer.Repair?.Detail);
        }
    }
}
