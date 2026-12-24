using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace KillerBench.Engine.Linux;

/// <summary>What the computer needs for its next start.</summary>
internal static partial class BootChecks
{
    private const string Area = "Starting up";

    public static IReadOnlyList<LinuxCheck> All { get; } =
    [
        new("boot.startup-files", Area, "Startup files", StartupFilesAsync),
        new("boot.menu", Area, "Boot menu", MenuAsync) { Access = CheckAccess.Password },
        new("boot.last-shutdown", Area, "Last shutdown", LastShutdownAsync) { Access = CheckAccess.LogGroup },
        new("boot.secure", Area, "Secure Boot and extra drivers", SecureAsync) { Access = CheckAccess.LogGroup }
    ];

    internal static Phrase NoKernel => $"This system starts without a kernel of its own, as in WSL and in containers.";

    private static Task<PrimitiveResult> StartupFilesAsync(ILinuxSystem system, CancellationToken token)
    {
        var kernels = Kernels.Installed(system);
        if (kernels.Count == 0) return Task.FromResult(Evidence.Absent(NoKernel));
        var found = new Evidence();
        foreach (string kernel in kernels)
            found.Read(() =>
            {
                var file = Kernels.StartupFile(system, kernel);
                if (file is null && !system.Exists("/boot/vmlinuz-" + kernel) && Elsewhere(system, kernel)) return;
                if (file is null) found.Found(kernel, detail: $"It has no startup file");
                else if (!file.Value.Whole) found.Found(kernel, detail: $"Its startup file is empty or was cut off");
            });
        return Task.FromResult(found.Result($"Every kernel has its startup file.", names => $"The computer can't start with these kernels, because their startup file is missing or damaged: {names}.",
            system.HasTool("update-initramfs") ? (Phrase)$"Create the files again before the next restart: {Exact("sudo update-initramfs -c -k all")}" : (Phrase)$"Create the files again before the next restart: {Exact("sudo dracut --regenerate-all --force")}"));
    }

    // Some systems copy the kernel and its startup file to the EFI disk, where only root may look.
    private static bool Elsewhere(ILinuxSystem system, string kernel) =>
        new[] { "/boot/efi/loader/entries", "/efi/loader/entries", "/boot/loader/entries" }.Any(folder => system.List(folder).Any(entry => Names(system.ReadText(folder + "/" + entry), kernel)));

    private static Task<PrimitiveResult> MenuAsync(ILinuxSystem system, CancellationToken token)
    {
        if (Kernels.Installed(system).Count == 0) return Task.FromResult(Evidence.Absent(NoKernel));
        if (Menu(system) is not { } menu) return Task.FromResult(Evidence.Absent($"This computer doesn't use the boot menu GRUB."));
        var found = new Evidence();
        foreach (var (kernel, what) in NotStarted(system, menu.Text)) found.Found(kernel, detail: what);
        Phrase next = $"Write the menu again with: {Exact(system.HasTool("update-grub") ? "sudo update-grub" : "sudo grub2-mkconfig -o " + menu.Path)}";
        // Fedora's menu only says that there is a file for each kernel. Writing the menu again leaves those files as they are.
        if (menu.Text.Contains(SmallFiles, StringComparison.Ordinal))
            next = found.Values.FirstOrDefault() is { } kernel && found.Count == 1 ? (Phrase)$"Put it on the menu with: {Exact("sudo kernel-install add " + kernel + " /lib/modules/" + kernel + "/vmlinuz")}"
                : (Phrase)$"Put every kernel on the menu with: {Exact("sudo kernel-install add-all")}";
        return Task.FromResult(found.Result($"The boot menu starts every kernel.", names => $"The boot menu doesn't start these kernels as it should: {names}.", next));
    }

    private const string SmallFiles = "blscfg";

    /// <summary>GRUB's menu, with the small files that it reads for each kernel. Null when this computer doesn't use GRUB.</summary>
    internal static (string Path, string Text)? Menu(ILinuxSystem system)
    {
        if (new[] { "/boot/grub/grub.cfg", "/boot/grub2/grub.cfg" }.FirstOrDefault(system.Exists) is not { } file) return null;
        string menu = system.ReadText(file);
        if (menu.Contains(SmallFiles, StringComparison.Ordinal))
            menu += string.Concat(system.List("/boot/loader/entries").Where(entry => entry.EndsWith(".conf", StringComparison.Ordinal)).Select(entry => "\n" + system.ReadText("/boot/loader/entries/" + entry)));
        return (file, menu);
    }

    /// <summary>The kernels that this menu doesn't start, and those that it starts without their startup file. GRUB leaves that out when it was missing while the menu was written.</summary>
    internal static IReadOnlyList<(string Kernel, Phrase What)> NotStarted(ILinuxSystem system, string menu)
    {
        var wrong = new List<(string, Phrase)>();
        foreach (string kernel in Kernels.Installed(system))
        {
            if (!Names(menu, kernel)) wrong.Add((kernel, (Phrase)$"It isn't on the menu"));
            else if (Kernels.StartupFile(system, kernel) is { } file && !Names(menu, file.Path[(file.Path.LastIndexOf('/') + 1)..])) wrong.Add((kernel, (Phrase)$"The menu starts it without its startup file"));
        }
        return wrong;
    }

    // 7.0.0-5 must not be found in 7.0.0-56 or in 17.0.0-5.
    internal static bool Names(string text, string kernel) => Regex.IsMatch(text, @"(?<![\w.])" + Regex.Escape(kernel) + @"(?![\w.\-])", RegexOptions.CultureInvariant);

    private static async Task<PrimitiveResult> LastShutdownAsync(ILinuxSystem system, CancellationToken token)
    {
        var answer = await SystemLog.ReadAsync(system, token, "--list-boots", "--output=json").ConfigureAwait(false);
        using var starts = JsonDocument.Parse(answer.Output);
        long? last = starts.RootElement.EnumerateArray().Where(start => start.GetProperty("index").GetInt32() == -1).Select(start => (long?)start.GetProperty("last_entry").GetInt64()).FirstOrDefault();
        if (last is null) throw new IncompleteException($"The system log doesn't go back to the time before this start.");
        var end = await SystemLog.ReadAsync(system, token, "--boot=-1", "--lines=30", "--output=cat").ConfigureAwait(false);
        string date = DateTimeOffset.FromUnixTimeMilliseconds(last.Value / 1000).ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        return ShutDown().IsMatch(end.Output) ? Evidence.Good($"The computer was shut down properly the last time, on {Exact(date)}.")
            : Evidence.Bad($"The computer stopped without shutting down on {Exact(date)}. A power cut, a crash or holding the power button does that.", $"See the last messages before it with: {Exact("journalctl -b -1 -n 50")}");
    }

    private static async Task<PrimitiveResult> SecureAsync(ILinuxSystem system, CancellationToken token)
    {
        const string Setting = "/sys/firmware/efi/efivars/SecureBoot-8be4df61-93ca-11d2-aa0d-00e098032b8c";
        // Four bytes about the setting, then the setting itself.
        bool? on = system.Exists(Setting) ? system.ReadText(Setting)[^1] == '\u0001' : null;
        Phrase state = on is true ? (Phrase)$"Secure Boot is on." : on is false ? (Phrase)$"Secure Boot is off." : system.Exists("/sys/firmware/efi") ? (Phrase)$"This computer doesn't have Secure Boot." : (Phrase)$"This computer starts without UEFI, so there is no Secure Boot.";
        if (!system.HasTool("dkms") || Kernels.Installed(system) is not [.., var newest]) return Evidence.Info(state);

        var found = new Evidence();
        // Either nvidia/580.95.05, 7.0.0-56-generic, x86_64: installed or, on older systems, with a comma after the name.
        var drivers = BuiltDriver().Matches((await system.RunAsync(new("dkms", "status"), token).ConfigureAwait(false)).Output)
            .Select(line => (Name: line.Groups[1].Value + "/" + line.Groups[2].Value, Kernel: line.Groups[3].Value, State: line.Groups[4].Value)).GroupBy(driver => driver.Name, StringComparer.Ordinal).ToArray();
        if (drivers.Length == 0) return Evidence.Info(state);
        foreach (var driver in drivers.Where(driver => !driver.Any(build => build.Kernel == newest && build.State == "installed"))) found.Found(driver.Key, $"{Exact(driver.Key)} for kernel {Exact(newest)}", $"It wasn't built for this kernel");
        if (on is true)
            await found.ReadAsync(async () =>
            {
                var refused = await SystemLog.ReadAsync(system, token, "--dmesg", "--boot", "--grep=Loading of .*module.* is rejected|unsigned module loading is restricted", "--lines=1", "--output=cat").ConfigureAwait(false);
                if (refused.Lines.LastOrDefault() is { } message) found.Found("unsigned", $"a driver that Secure Boot refused", Exact(message));
            }).ConfigureAwait(false);
        var result = found.Result(Sentences(state, $"These drivers are built on this computer, and every one fits the newest kernel: {List(drivers.Select(driver => driver.Key))}."), names => Sentences(state, $"Drivers that are built on this computer won't load: {names}."),
            $"Build them again with: {Exact("sudo dkms autoinstall -k " + newest)}. With Secure Boot, the key they are signed with has to be registered too.");
        return result.Value == Evidence.Healthy ? result with { Value = Evidence.Information } : result;
    }

    [GeneratedRegex(@"Journal stopped|Shutting down\.|Reached target .*(?:Reboot|Power.?Off|Halt)", RegexOptions.IgnoreCase)]
    private static partial Regex ShutDown();

    [GeneratedRegex(@"^([^,:/\s]+)(?:/|, )([^,:\s]+)(?:, ([^,\s]+), [^:]+)?: (\w+)", RegexOptions.Multiline)]
    private static partial Regex BuiltDriver();
}
