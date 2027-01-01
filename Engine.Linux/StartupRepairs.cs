using System.Text.RegularExpressions;

namespace KillerBench.Engine.Linux;

/// <summary>
/// Repairs of what the computer starts with: the kernels, their startup files and the boot menu. A mistake here means that it
/// doesn't start any more, so each one looks at the whole result and not only at the end of its tool.
/// </summary>
internal static partial class StartupRepairs
{
    private const TestedSystems Machines = TestedSystems.Debian13 | TestedSystems.Ubuntu2604;
    private const string Menu = "/boot/grub/grub.cfg", OldMenu = Menu + ".killerbench", Back = "sudo cp " + OldMenu + " " + Menu;
    private const ulong RoomForMenu = 10_000_000;
    private static readonly RepairChoice Kernel = new("kernel", "The version of the kernel", @"\d[A-Za-z0-9.+~_-]*");

    internal static IReadOnlyList<LinuxRepair> All { get; } =
    [
        new("boot.remove-kernel", "storage.boot", "Remove an old kernel", "Removes the kernel that you pick, with its drivers. The one that is running and the newest one stay, and there are always two left.",
            "the kernel is gone, and so is its line in the boot menu", Machines, new(OldKernelsAsync, PurgeAsync, KernelGoneAsync) { LookAt = OldKernelAsync }) { Choice = Kernel, Risk = RecipeRisk.Destructive, NoWayBack = true, NeedsPower = true },
        new("boot.write-startup-file", "boot.startup-files", "Create the startup file of a kernel", "Creates the file with the drivers that the kernel needs until it finds its disk. Other kernels stay as they are.",
            "the file holds the drivers of this kernel, and the boot menu uses it", Machines, new(WithoutFileAsync, (_, kernel) => new("update-initramfs", "-c", "-k", kernel), FileWorksAsync)) { Choice = Kernel, Risk = RecipeRisk.Persistent, NeedsPower = true, ByHand = (_, kernel) => "sudo update-initramfs -c -k " + kernel },
        new("boot.write-menu", "boot.menu", "Write the boot menu again", "Writes the list of kernels and systems that you can start. A copy of the old one stays beside it. If the new one doesn't start anything, press c in GRUB and type: configfile $prefix/grub.cfg.killerbench",
            "the menu starts every kernel and still has every other system", Machines, new(MenuLacksAsync, WriteMenuAsync, MenuWorksAsync)) { Undo = (_, _) => Back, RootLooks = Machines, NeedsPower = true, ByHand = (_, _) => "sudo update-grub" }
    ];

    // The running and the newest one. When that is only one, or nobody knows the running one, the next newest stays too, so that there is another one to start when an update goes wrong.
    private static string[] Kept(ILinuxSystem system, IReadOnlyList<string> kernels)
    {
        string running = Kernels.Running(system);
        return kernels.Contains(running) && running != kernels[^1] ? [running, kernels[^1]] : [.. kernels.TakeLast(2)];
    }

    private sealed record KernelPackage(string Name, string Version, string State, ulong Size);

    // Everything that belongs to one kernel ends with its version. What is only called after it, such as linux-image-amd64, doesn't.
    private static async Task<ILookup<string, KernelPackage>> PackagesAsync(ILinuxSystem system, IReadOnlyList<string> kernels, CancellationToken token)
    {
        var answer = await system.RunAsync(new("dpkg-query", "--show", @"--showformat=${db:Status-Abbrev}|${binary:Package}|${Version}|${Installed-Size}\n", "linux-*") { Expected = [0, 1] }, token).ConfigureAwait(false);
        return answer.Lines.Select(line => line.Split('|')).Where(words => words is [[_, not 'n', ..], _, _, _])
            .Select(words => new KernelPackage(words[1], words[2], words[0], ulong.TryParse(words[3], out ulong kilobytes) ? kilobytes * 1024 : 0))
            .SelectMany(package => kernels.Where(kernel => package.Name.EndsWith("-" + kernel, StringComparison.Ordinal)), (package, kernel) => (package, kernel)).ToLookup(pair => pair.kernel, pair => pair.package, StringComparer.Ordinal);
    }

    private static async Task<PrimitiveResult> OldKernelsAsync(ILinuxSystem system, CancellationToken token)
    {
        if (PackageManager.Of(system) is not PackageKind.Apt) return Evidence.Absent($"This repair is for systems with apt.");
        PackageManager.RequireIdle(system);
        var kernels = Kernels.Installed(system);
        if (kernels.Count == 0) return Evidence.Absent(BootChecks.NoKernel);
        string[] kept = Kept(system, kernels), old = [.. kernels.Except(kept)];
        var stay = List(kept);
        if (old.Length == 0) return Evidence.Good($"No kernel is installed that isn't needed. These stay: {stay}.");
        // After an update that filled /boot, the newest one is half done. Then the other one has to be whole.
        if (!kept.Any(kernel => Kernels.StartupFile(system, kernel) is { Whole: true })) return Evidence.Bad($"The kernels that would stay have no complete startup file, so the computer couldn't start: {stay}.", $"Create the startup file of one of them first.");
        var packages = await PackagesAsync(system, old, token).ConfigureAwait(false);
        // What a person put on hold, or brought here without a package, isn't for KillerBench to take away.
        ProbeChoice[] possible = [.. old.Where(kernel => packages[kernel].Any(package => package.State[1] == 'i' && package.Name.StartsWith("linux-image-", StringComparison.Ordinal)) && packages[kernel].All(package => package.State[0] != 'h'))
            .Select(kernel => new ProbeChoice(kernel, kernel) { Detail = Say.Size((ulong)packages[kernel].Sum(package => (decimal)package.Size) + (ulong)Kernels.StartupFiles(kernel).Sum(file => system.Facts(file)?.Size ?? 0)) })];
        return possible.Length > 0 ? Evidence.Fixable($"Kernels that aren't needed anymore: {possible.Length}. These stay: {stay}.", possible)
            : Evidence.Good($"The older kernels are on hold or didn't come from a package, so they stay: {List(old)}.");
    }

    private static async Task<PrimitiveResult> OldKernelAsync(ILinuxSystem system, string kernel, CancellationToken token)
    {
        var list = await OldKernelsAsync(system, token).ConfigureAwait(false);
        if (list is not { Complete: true, Value: Evidence.Repairable }) return list;
        if (list.Choices?.FirstOrDefault(item => item.Value == kernel) is not { Detail: { } size }) return Evidence.Bad($"Kernel {Exact(kernel)} isn't on the list of what can be removed here.");
        KernelPackage[] packages = [.. (await PackagesAsync(system, [kernel], token).ConfigureAwait(false))[kernel]];
        // dpkg ends well even when it wouldn't do it, so every package has to be in its answer.
        var practice = await system.RunAsync(new("dpkg", ["--dry-run", "--purge", .. packages.Select(package => package.Name)]) { Expected = [] }, token).ConfigureAwait(false);
        var goes = WouldGo().Matches(practice.Output).Select(line => line.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
        if (practice.ExitCode != 0 || !goes.SetEquals(packages.Select(package => package.Name)))
        {
            string? why = practice.Error.Split('\n').FirstOrDefault(line => line.Contains(" depends on ", StringComparison.Ordinal))?.Trim();
            return Evidence.Bad(why is null ? (Phrase)$"dpkg refuses to remove kernel {Exact(kernel)}." : (Phrase)$"dpkg refuses to remove kernel {Exact(kernel)}: {Exact(why)}", $"See why with: {Exact("dpkg --dry-run --purge " + string.Join(' ', packages.Select(package => package.Name)))}");
        }
        // Only one of the others may be able to start, and a person has to know that before they agree.
        string[] kept = Kept(system, Kernels.Installed(system)), start = [.. kept.Where(other => Kernels.StartupFile(system, other) is { Whole: true })];
        return Evidence.Fixable(Sentences($"Kernel {Exact(kernel)} takes {Phrase.From(size)}.", start is [var last] ? (Phrase)$"Without it, only {Exact(last)} can start, until {Exact(kept.First(other => other != last))} is finished." : null), [.. packages.Select(package => new ProbeChoice(package.Name + "=" + package.Version, package.Name) { Detail = package.Version })])
            // Not apt-get, which can bring another package in for one that goes.
            with { Next = LinuxRepairs.ByCommand("sudo dpkg --purge " + string.Join(' ', packages.Select(package => package.Name))) };
    }

    private static async Task<ToolCall> PurgeAsync(ILinuxSystem system, string kernel, CancellationToken token)
    {
        if (Kept(system, Kernels.Installed(system)).Contains(kernel)) throw new IncompleteException($"Kernel {Exact(kernel)} is needed, so it stays.");
        return Apt.Change("dpkg", ["--purge", .. (await PackagesAsync(system, [kernel], token).ConfigureAwait(false))[kernel].Select(package => package.Name)]);
    }

    private static async Task<PrimitiveResult> KernelGoneAsync(ILinuxSystem system, string kernel, CancellationToken token)
    {
        string[] left = [.. (await PackagesAsync(system, [kernel], token).ConfigureAwait(false))[kernel].Select(package => package.Name)];
        if (left.Length > 0) return Evidence.Bad($"Packages that are still there: {List(left)}.");
        if (Kernels.Installed(system).Contains(kernel) || Kernels.StartupFile(system, kernel) is not null) return Evidence.Bad($"The packages of kernel {Exact(kernel)} are gone, but some of its files are still there.");
        if (!Kernels.Installed(system).Any(other => Kernels.StartupFile(system, other) is { Whole: true }))
            return Evidence.Bad($"The kernel is gone, but no kernel is left that can start.", $"Don't restart before one of them has its startup file again.");
        return BootChecks.Menu(system) is { } menu && BootChecks.Names(menu.Text, kernel) ? Evidence.Bad($"The kernel is gone, but the boot menu still lists {Exact(kernel)}.", $"Write the menu again with: {Exact("sudo update-grub")}") : Evidence.Good($"Kernel {Exact(kernel)} is gone.");
    }

    private static string[] WithoutFile(ILinuxSystem system) => [.. Kernels.Installed(system).Where(kernel => system.Exists("/boot/vmlinuz-" + kernel) && Kernels.StartupFile(system, kernel) is not { Whole: true })];

    private static Task<PrimitiveResult> WithoutFileAsync(ILinuxSystem system, CancellationToken token)
    {
        return Task.FromResult(Look());

        PrimitiveResult Look()
        {
            if (!system.HasTool("update-initramfs")) return Evidence.Absent($"This repair is for systems with update-initramfs.");
            if (PackageManager.Of(system) is not null) PackageManager.RequireIdle(system);
            if (Kernels.Installed(system).Count == 0) return Evidence.Absent(BootChecks.NoKernel);
            string[] without = WithoutFile(system);
            if (without.Length == 0) return Evidence.Good($"Every kernel has its startup file.");
            // The new file is written beside the old one and takes its place at the end.
            if (!Kernels.HasRoomForStartupFile(system)) return Evidence.Bad($"A startup file is missing, and {Exact("/boot")} has no room for it: {List(without)}.", PackageRepairs.RoomInBoot(system));
            ProbeChoice[] possible = [.. without.Where(kernel => system.Exists("/lib/modules/" + kernel + "/modules.dep")).Select(kernel => new ProbeChoice(kernel, kernel))];
            return possible.Length > 0 ? Evidence.Fixable($"Kernels without a complete startup file: {List(possible.Select(item => item.Label))}.", possible)
                : Evidence.Bad($"The drivers of these kernels are missing, so a startup file wouldn't help: {List(without)}.", $"Install the kernel again with: {Exact("sudo apt install --reinstall linux-image-" + without[^1])}");
        }
    }

    private static async Task<PrimitiveResult> FileWorksAsync(ILinuxSystem system, string kernel, CancellationToken token)
    {
        if (Kernels.StartupFile(system, kernel) is not { Whole: true } file) return Evidence.Bad($"The startup file of kernel {Exact(kernel)} is still missing or cut off.");
        // The tools of initramfs-tools and of dracut. Both name every file that is in it.
        var inside = await system.RunAsync(new(system.HasTool("lsinitramfs") ? "lsinitramfs" : "lsinitrd", file.Path) { Limit = TimeSpan.FromMinutes(4) }, token).ConfigureAwait(false);
        if (!inside.Output.Contains("lib/modules/" + kernel + "/", StringComparison.Ordinal)) return Evidence.Bad($"The new startup file has no drivers of kernel {Exact(kernel)}.", $"Don't restart with this kernel.");
        // When the menu was written without the file, it doesn't load it, and the kernel stops before it finds its disk.
        return BootChecks.Menu(system) is { } menu && BootChecks.NotStarted(system, menu.Text).Any(wrong => wrong.Kernel == kernel)
            ? Evidence.Bad($"The startup file is complete, but the boot menu doesn't use it yet.", $"Write the boot menu again before the next restart.") : Evidence.Good($"The startup file of kernel {Exact(kernel)} is complete.");
    }

    private static Task<PrimitiveResult> MenuLacksAsync(ILinuxSystem system, CancellationToken token)
    {
        return Task.FromResult(Look());

        PrimitiveResult Look()
        {
            if (!system.HasTool("update-grub") || BootChecks.Menu(system) is not { Path: Menu } menu) return Evidence.Absent($"This repair is for the boot menu GRUB on Debian and Ubuntu.");
            if (PackageManager.Of(system) is not null) PackageManager.RequireIdle(system);
            var wrong = BootChecks.NotStarted(system, menu.Text);
            if (wrong.Count == 0) return Evidence.Good($"The boot menu starts every kernel.");
            // The newest kernel starts by itself. One that can't start is better off the menu than on it.
            string[] without = WithoutFile(system);
            if (without.Length > 0) return Evidence.Bad($"These kernels have no complete startup file, and a new menu could start one of them by itself: {List(without)}.", $"Create the startup file first.");
            // GRUB writes over the old menu, so a full disk would cut it off.
            if (system.Space(Mounts.Read(system).Any(mount => mount.Point == "/boot") ? "/boot" : "/").Available < RoomForMenu) return Evidence.Bad($"The disk with the boot menu is full, so the menu could be cut off.", $"Make room there first.");
            return Evidence.Fixable($"Kernels that the boot menu doesn't start as it should: {List(wrong.Select(item => item.Kernel))}.", [.. wrong.Select(item => new ProbeChoice(item.Kernel, item.Kernel) { Detail = item.What })]);
        }
    }

    // GRUB can write the new menu to its output. Only when that is as it should be, and the old one is copied, the real one is written.
    private static async Task<ToolCall> WriteMenuAsync(ILinuxSystem system, string nothing, CancellationToken token)
    {
        // It looks for other systems on all disks. Stopping it in the middle could leave one of them mounted.
        string practice = (await system.RunAsync(new("grub-mkconfig") { Limit = TimeSpan.FromMinutes(10) }, CancellationToken.None).ConfigureAwait(false)).Output;
        if (BootChecks.NotStarted(system, practice) is { Count: > 0 } wrong) throw new IncompleteException($"The new menu wouldn't start these kernels as it should either: {List(wrong.Select(item => item.Kernel))}. The old one stays.");
        if (Lost(system.ReadText(Menu), practice) is { Length: > 0 } lost)
            throw new IncompleteException($"The new menu wouldn't have these systems anymore: {List(lost)}. The old one stays. Let GRUB look for other systems with {Exact("GRUB_DISABLE_OS_PROBER=false")} in {Exact("/etc/default/grub")}, and try again.");
        await system.RunAsync(new("cp", "--force", "--preserve", "--", Menu, OldMenu) { Changes = true }, token).ConfigureAwait(false);
        return new("update-grub");
    }

    private static async Task<PrimitiveResult> MenuWorksAsync(ILinuxSystem system, string nothing, CancellationToken token)
    {
        Phrase back = $"Put the old menu back before the next restart: {Exact(Back)}";
        var valid = await system.RunAsync(new("grub-script-check", Menu) { Expected = [] }, token).ConfigureAwait(false);
        if (valid.ExitCode != 0) return Evidence.Bad($"GRUB can't read its new menu: {Exact(valid.Error.Split('\n')[0])}", back);
        string menu = system.ReadText(Menu);
        if (BootChecks.NotStarted(system, menu) is { Count: > 0 } wrong) return Evidence.Bad($"The boot menu still doesn't start these kernels as it should: {List(wrong.Select(item => item.Kernel))}.");
        return system.Exists(OldMenu) && Lost(system.ReadText(OldMenu), menu) is { Length: > 0 } lost ? Evidence.Bad($"These systems aren't on the menu anymore: {List(lost)}.", back) : Evidence.Good($"The boot menu starts every kernel.");
    }

    // The other systems that GRUB found on the disks, by the id that it gives them. The title can change.
    private static string[] Lost(string before, string after)
    {
        var there = OtherSystem().Matches(after).Select(entry => entry.Groups[2].Value).ToHashSet(StringComparer.Ordinal);
        return [.. OtherSystem().Matches(before).Where(entry => !there.Contains(entry.Groups[2].Value)).Select(entry => entry.Groups[1].Value)];
    }

    [GeneratedRegex(@"^Would remove or purge (\S+) \(", RegexOptions.Multiline)]
    private static partial Regex WouldGo();

    // Another Linux has one entry for itself and more for each of its kernels. Those change with its updates and don't count.
    [GeneratedRegex(@"^[ \t]*menuentry '(.*?)' .*'(osprober-(?!gnulinux-(?!simple-))[^']+)'", RegexOptions.Multiline)]
    private static partial Regex OtherSystem();
}
