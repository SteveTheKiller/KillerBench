using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace KillerBench.Engine.Linux;

/// <summary>What is built in and plugged in.</summary>
internal static partial class DeviceChecks
{
    private const string Area = "Devices";
    private const double WornBatteryShare = 0.6;
    /// <summary>In thousandths of a degree, as the kernel counts. The limit is for sensors that name none.</summary>
    private const int UsualLimit = 100_000, NearTheLimit = 5_000, Nonsense = 150_000;
    /// <summary>Processors, graphics cards and drives, which measure themselves.</summary>
    private static readonly string[] OwnSensors = ["coretemp", "k10temp", "zenpower", "cpu_thermal", "amdgpu", "nouveau", "nvme", "drivetemp"];

    public static IReadOnlyList<LinuxCheck> All { get; } =
    [
        new("devices.drivers", Area, "Drivers", DriversAsync) { Access = CheckAccess.LogGroup },
        new("devices.graphics", Area, "NVIDIA driver", GraphicsAsync),
        new("devices.firmware-updates", Area, "Firmware updates", FirmwareAsync),
        new("devices.printing", Area, "Printing", PrintingAsync),
        new("devices.sound", Area, "Sound", SoundAsync),
        new("devices.power", Area, "Battery and temperature", PowerAsync)
    ];

    // Many parts of a board need no driver. A network adapter, a drive controller, a graphics card or a sound card always does.
    private static async Task<PrimitiveResult> DriversAsync(ILinuxSystem system, CancellationToken token)
    {
        var found = new Evidence();
        string log = "";
        await found.ReadAsync(async () => log = (await SystemLog.ReadAsync(system, token, "--dmesg", "--boot", "--grep=irmware", "--output=cat").ConfigureAwait(false)).Output).ConfigureAwait(false);
        var missing = MissingFirmware().Matches(log).GroupBy(line => line.Groups[1].Value, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.Last().Groups[2].Value, StringComparer.Ordinal);
        found.Read(() =>
        {
            foreach (string slot in system.List("/sys/bus/pci/devices"))
            {
                string folder = "/sys/bus/pci/devices/" + slot + "/", kind = system.ReadText(folder + "class").Trim();
                (Phrase? what, string sign) = (kind.Length < 4 ? "" : kind[..4]) switch { "0x01" => ((Phrase?)$"drive controller", ""), "0x02" => ((Phrase?)$"network adapter", "net"), "0x03" => ((Phrase?)$"graphics card", "drm"), "0x04" => ((Phrase?)$"sound or video device", "sound"), _ => (null, "") };
                if (what is null) continue;
                if (!system.Exists(folder + "driver")) found.Found(slot, Name(folder, what), missing.TryGetValue(slot, out string? file) ? (Phrase)$"Its firmware file is missing: {Exact(file)}" : (Phrase)$"It has no driver");
                // Drivers ask for newer files than there are, so a missing file only counts when the device didn't come up.
                else if (sign.Length > 0 && missing.TryGetValue(slot, out string? wanted) && !system.Exists(folder + sign)) found.Found(slot, Name(folder, what), $"Its firmware file is missing: {Exact(wanted)}");
            }
        });
        if (BluetoothFailed().Match(log) is { Success: true } bluetooth) found.Found("bluetooth", Exact("Bluetooth"), Exact(bluetooth.Value));
        return found.Result($"Every network adapter, drive controller, graphics card and sound card has its driver.", names => $"These devices don't work, because their driver or firmware is missing: {names}.",
            PackageManager.Of(system) switch
            {
                PackageKind.Apt => (Phrase)$"Look in your update program for additional drivers. Firmware is in packages whose names start with {Exact("firmware")} or {Exact("linux-firmware")}.",
                _ => (Phrase)$"Install all updates and the package {Exact("linux-firmware")}, or {Exact("kernel-firmware")} on openSUSE. Then restart the computer."
            });

        Phrase Name(string folder, Phrase what)
        {
            string vendor = system.ReadText(folder + "vendor").Trim()[2..], device = system.ReadText(folder + "device").Trim()[2..];
            foreach (string list in new[] { "/usr/share/misc/pci.ids", "/usr/share/hwdata/pci.ids" }.Where(system.Exists))
            {
                bool here = false;
                string maker = "";
                foreach (string line in system.ReadText(list).Split('\n'))
                {
                    if (line.StartsWith(vendor + "  ", StringComparison.OrdinalIgnoreCase)) { here = true; maker = line[6..].Trim(); }
                    else if (here && line.StartsWith("\t" + device + "  ", StringComparison.OrdinalIgnoreCase)) return Exact(maker + " " + line[7..].Trim());
                    else if (here && line.Length > 0 && line[0] is not ('\t' or '#')) break;
                }
            }
            return $"{what} {Exact(vendor + ":" + device)}";
        }
    }

    private static Task<PrimitiveResult> GraphicsAsync(ILinuxSystem system, CancellationToken token)
    {
        const string Loaded = "/proc/driver/nvidia/version";
        if (!system.Exists(Loaded)) return Task.FromResult(Evidence.Absent($"NVIDIA's own driver isn't in use."));
        if (DriverVersion().Match(system.ReadText(Loaded)) is not { Success: true } running) throw new FormatException(Loaded);
        // The part that programs use names its version in the file it links to.
        string installed = new[] { "/usr/lib/x86_64-linux-gnu/", "/usr/lib64/", "/usr/lib/aarch64-linux-gnu/" }.Select(folder => LibraryVersion().Match(Last(folder + "libnvidia-ml.so.1"))).FirstOrDefault(name => name.Success)?.Groups[1].Value
            ?? throw new IncompleteException($"The version of the installed NVIDIA driver isn't known.");
        return Task.FromResult(installed == running.Value ? Evidence.Good($"The NVIDIA driver {Exact(installed)} is in use.")
            : Evidence.Bad($"The NVIDIA driver was updated to {Exact(installed)}, and {Exact(running.Value)} is still running. Programs that use the graphics card fail until the next restart.", $"Save your work and restart the computer."));

        // From link to link, with an end for links that lead in a circle.
        string Last(string path)
        {
            for (int step = 0; step < 8 && system.LinkTarget(path) is { } target; step++)
                path = target.StartsWith('/') ? target : target.StartsWith("../", StringComparison.Ordinal) ? "/" + target.TrimStart('.', '/') : path[..(path.LastIndexOf('/') + 1)] + target;
            return path;
        }
    }

    private static async Task<PrimitiveResult> FirmwareAsync(ILinuxSystem system, CancellationToken token)
    {
        if (!system.HasTool("fwupdmgr")) return Evidence.Absent($"The program that looks for firmware updates (fwupd) isn't installed.");
        // 2 means that there is nothing to do. The other words keep it from asking its server and from asking questions.
        var answer = await system.RunAsync(new("fwupdmgr", "get-updates", "--json", "--no-metadata-check", "--no-unreported-check", "--no-remote-check") { Expected = [0, 2] }, token).ConfigureAwait(false);
        Phrase none = $"No firmware update is waiting, according to the list on this computer.";
        if (answer.ExitCode == 2) return Evidence.Good(none);
        using var list = JsonDocument.Parse(answer.Output);
        var devices = list.RootElement.GetProperty("Devices").EnumerateArray().Where(device => device.TryGetProperty("Releases", out var releases) && releases.GetArrayLength() > 0)
            .Select(device => new ProbeChoice(device.GetProperty("Name").GetString() ?? "", device.GetProperty("Name").GetString() ?? "") { Detail = (Phrase)$"New version: {Exact(device.GetProperty("Releases")[0].GetProperty("Version").GetString() ?? "")}" }).ToArray();
        return devices.Length == 0 ? Evidence.Good(none)
            : Evidence.Info($"Firmware updates are waiting for: {List(devices.Select(device => device.Label))}.", $"Install them in the Software program, or with: {Exact("fwupdmgr update")}. Plug a laptop in first.") with { Choices = devices };
    }

    private static async Task<PrimitiveResult> PrintingAsync(ILinuxSystem system, CancellationToken token)
    {
        if (await PrintServiceAsync(system, token).ConfigureAwait(false) is { } problem) return problem;
        if (await PausedPrintersAsync(system, token).ConfigureAwait(false) is not { } printers) return Evidence.Info($"No printer is set up.");
        var found = new Evidence();
        foreach (var (name, reason) in printers) found.Found(name, detail: reason.Length > 0 ? (Phrase)$"It is paused: {Exact(reason)}" : (Phrase)$"It is paused");
        // Only how many there are, and the first word of the first line: its printer and number. The rest of a line holds the name of a person.
        string[] waiting = [.. (await system.RunAsync(new("lpstat", "-o"), token).ConfigureAwait(false)).Lines];
        Phrase? jobs = waiting.Length == 0 ? null : (Phrase)$"Documents are waiting to be printed: {waiting.Length}.";
        if (found.Count == 0 && waiting.Length > 0) return Evidence.Info($"Documents are waiting to be printed: {waiting.Length}.", $"If they don't move, see the list with: {Exact("lpstat -o")}. Remove the first one with: {Exact("cancel " + ShellText.Quote(waiting[0].Split(' ')[0]))}");
        return found.Result($"Every printer is ready.", names => Sentences($"These printers are paused: {names}.", jobs), first => $"Check paper and cable, then let {Exact(first.Label)} print again with: {Exact("sudo cupsenable " + ShellText.Quote(first.Value))}");
    }

    /// <summary>Why nothing can be printed at all. Null when the print service runs.</summary>
    internal static async Task<PrimitiveResult?> PrintServiceAsync(ILinuxSystem system, CancellationToken token)
    {
        if (!system.HasTool("lpstat")) return Evidence.Absent($"The print system CUPS isn't installed.");
        string scheduler = (await system.RunAsync(new("lpstat", "-r") { Expected = [0, 1] }, token).ConfigureAwait(false)).Output;
        if (scheduler.Contains("not running", StringComparison.Ordinal)) return Evidence.Bad($"The print service isn't running, so nothing can be printed.", $"Start it with: {Exact("sudo systemctl start cups.service")}");
        return scheduler.Contains("is running", StringComparison.Ordinal) ? null : throw new FormatException("lpstat -r.");
    }

    /// <summary>Null when no printer is set up.</summary>
    internal static async Task<IReadOnlyList<(string Name, string Reason)>?> PausedPrintersAsync(ILinuxSystem system, CancellationToken token)
    {
        var printers = await system.RunAsync(new("lpstat", "-p") { Expected = [0, 1] }, token).ConfigureAwait(false);
        if (printers.ExitCode == 1)
        {
            if (!printers.Error.Contains("No destinations added", StringComparison.Ordinal)) new ToolCall("lpstat").Accept(printers);
            return null;
        }
        if (!printers.Lines.Any(line => line.StartsWith("printer ", StringComparison.Ordinal))) throw new FormatException("lpstat -p.");
        return [.. PausedPrinter().Matches(printers.Output).Select(paused => (paused.Groups[1].Value, paused.Groups[2].Value.Trim()))];
    }

    private const string Cards = "/proc/asound/cards", Devices = "/dev/snd", Streams = "/proc/asound/pcm";
    private static bool HasSoundCard(ILinuxSystem system) => system.Exists(Cards) && !system.ReadText(Cards).Contains("no soundcards", StringComparison.Ordinal);

    /// <summary>Whether a card has anything to play to, as the kernel lists it. Only then can starting the sound service again help.</summary>
    internal static bool CanPlay(ILinuxSystem system) => HasSoundCard(system) && (!system.Exists(Streams) || system.ReadText(Streams).Contains("playback", StringComparison.Ordinal));

    internal static async Task<PrimitiveResult> SoundAsync(ILinuxSystem system, CancellationToken token)
    {
        const string Restart = "systemctl --user restart pipewire pipewire-pulse wireplumber";
        bool service = new[] { "pactl", "pipewire", "wpctl", "pulseaudio" }.Any(system.HasTool);
        if (!service) return Evidence.Absent($"No sound service is installed, as on most servers.");
        if (system.IsRoot) throw new IncompleteException($"Sound belongs to the person who is signed in. Run this check without {Exact("sudo")}.");
        // Ubuntu 26.04 comes with PipeWire and without pactl.
        var (answers, output) = system.HasTool("pactl") || !system.HasTool("wpctl") ? await PulseOutputAsync(system, token).ConfigureAwait(false) : await WireOutputAsync(system, token).ConfigureAwait(false);
        if (!answers) return Evidence.Bad($"The sound service doesn't answer.", $"Start it again with: {Exact(Restart)}. With PulseAudio: {Exact("systemctl --user restart pulseaudio")}");
        if (output is null)
        {
            if (!HasSoundCard(system)) return Evidence.Bad($"The system sees no sound card.", $"Look at the check for drivers. If it finds nothing, look in the computer's firmware settings.");
            // The kernel says this to everyone, whoever the card belongs to.
            if (!CanPlay(system)) return Evidence.Bad($"The sound card has nothing to play to: no speakers and no headphone jack.", $"In a virtual machine, turn on sound in the machine's settings. On any other computer, look at the check for drivers.");
            // The system gives the card to the person at the screen. Everyone else has no output, and nothing is wrong with that.
            if (!system.List(Devices).Any(name => name.StartsWith("controlC", StringComparison.Ordinal) && system.CanRead(Devices + "/" + name)))
                throw new IncompleteException($"This account may not use the sound card. It belongs to whoever is signed in at the screen. Sign in there and run this check again.");
            return Evidence.Bad($"There is a sound card, but no output to play to.", $"Start the sound service again with: {Exact(Restart)}");
        }
        return output.Muted ? Evidence.Info($"Sound goes to {Exact(output.Name)}, which is muted.", $"Turn the sound on in the sound settings.")
            : output.Silent ? Evidence.Info($"Sound goes to {Exact(output.Name)}, and its volume is at zero.", $"Turn the volume up in the sound settings.")
            : Evidence.Good($"Sound goes to {Exact(output.Name)}.");
    }

    private sealed record SoundOutput(string Name, bool Muted, bool Silent);

    // It answers at once or not at all.
    private static readonly TimeSpan SoundAnswers = TimeSpan.FromSeconds(5);

    // The service makes this one up when there is no other, so that programs have something to play to.
    private const string MadeUpOutput = "auto_null";

    private static async Task<(bool Answers, SoundOutput? Output)> PulseOutputAsync(ILinuxSystem system, CancellationToken token)
    {
        var outputs = await system.RunAsync(new("pactl", "--format=json", "list", "sinks") { Expected = [0, 1], Limit = SoundAnswers }, token).ConfigureAwait(false);
        if (outputs.ExitCode == 1) return (false, null);
        using var list = JsonDocument.Parse(outputs.Output);
        var real = list.RootElement.EnumerateArray().Where(output => output.GetProperty("name").GetString() != MadeUpOutput).ToArray();
        if (real.Length == 0) return (true, null);
        string standard = (await system.RunAsync(new("pactl", "get-default-sink") { Limit = SoundAnswers }, token).ConfigureAwait(false)).Output.Trim();
        var used = real.FirstOrDefault(output => output.GetProperty("name").GetString() == standard) is { ValueKind: JsonValueKind.Object } chosen ? chosen : real[0];
        return (true, new(used.GetProperty("description").GetString() ?? "", used.GetProperty("mute").GetBoolean(), used.GetProperty("volume").EnumerateObject().All(side => side.Value.GetProperty("value").GetInt64() == 0)));
    }

    private static async Task<(bool Answers, SoundOutput? Output)> WireOutputAsync(ILinuxSystem system, CancellationToken token)
    {
        const string Used = "@DEFAULT_AUDIO_SINK@";
        var node = await system.RunAsync(new("wpctl", "inspect", Used) { Expected = [0, 2], Limit = SoundAnswers }, token).ConfigureAwait(false);
        if (node.ExitCode == 2) return (false, null);
        var values = NodeValue().Matches(node.Output).ToDictionary(line => line.Groups[1].Value, line => line.Groups[2].Value, StringComparer.Ordinal);
        if (!values.TryGetValue("node.name", out string? name)) throw new FormatException("wpctl inspect.");
        if (name == MadeUpOutput) return (true, null);
        // It ends with 0 even when it can't tell the volume.
        var volume = NodeVolume().Match((await system.RunAsync(new("wpctl", "get-volume", Used) { Limit = SoundAnswers }, token).ConfigureAwait(false)).Output);
        if (!volume.Success) throw new FormatException("wpctl get-volume.");
        return (true, new(values.GetValueOrDefault("node.description") ?? name, volume.Groups[2].Success, double.Parse(volume.Groups[1].Value, CultureInfo.InvariantCulture) == 0));
    }

    private static Task<PrimitiveResult> PowerAsync(ILinuxSystem system, CancellationToken token)
    {
        var found = new Evidence();
        var says = new List<Phrase>();
        foreach (string name in system.List("/sys/class/power_supply"))
            found.Read(() =>
            {
                if (Battery.Read(system, name) is not { } values) return;
                foreach (string unit in new[] { "ENERGY", "CHARGE" })
                {
                    if (!values.TryGetValue("POWER_SUPPLY_" + unit + "_FULL", out string? full) || !values.TryGetValue("POWER_SUPPLY_" + unit + "_FULL_DESIGN", out string? design)) continue;
                    double now = double.Parse(full, CultureInfo.InvariantCulture), once = double.Parse(design, CultureInfo.InvariantCulture);
                    if (now <= 0 || once <= 0) continue;
                    double percent = Math.Min(100, now / once * 100);
                    if (now / once < WornBatteryShare) found.Found(name, $"a worn battery ({percent:0} percent)", $"It holds {percent:0} percent of what it held when it was new");
                    else says.Add($"The battery holds {percent:0} percent of what it held when it was new.");
                    break;
                }
            });
        int hottest = 0;
        foreach (string chip in system.List("/sys/class/hwmon"))
            foreach (string file in system.List("/sys/class/hwmon/" + chip).Where(file => file.StartsWith("temp", StringComparison.Ordinal) && file.EndsWith("_input", StringComparison.Ordinal)))
            {
                string start = "/sys/class/hwmon/" + chip + "/" + file[..^"_input".Length];
                string name = system.ReadText("/sys/class/hwmon/" + chip + "/name").Trim();
                // A board has places for sensors where nothing is connected. They show 127 degrees and name no limit.
                if ((Degrees(start + "_crit") ?? (OwnSensors.Contains(name, StringComparer.Ordinal) ? UsualLimit : null)) is not { } limit || Degrees(start + "_input") is not { } now) continue;
                hottest = Math.Max(hottest, now);
                if (now >= limit - NearTheLimit) found.Found(chip + "/" + file, $"{Exact(name)} at {Celsius(now)}", $"It is close to its limit");
            }
        if (hottest > 0) says.Add($"The hottest sensor shows {Celsius(hottest)}.");
        if (found.Count == 0 && says.Count == 0) return Task.FromResult(Evidence.Absent($"This computer has no battery and shows no temperatures."));
        // There may be nothing to say, when all there is to report is a problem.
        Phrase healthy = says.Count == 0 ? (Phrase)$"" : says.Aggregate((said, more) => Sentences(said, more));
        return Task.FromResult(found.Result(healthy, names => $"These need attention: {names}.", $"Clean the fans and keep the air slots free. A worn battery has to be replaced."));

        static Phrase Celsius(int thousandths) => $"{thousandths / 1000} degrees Celsius";

        // A sensor of a part that sleeps doesn't answer, and a broken one shows values that can't be.
        int? Degrees(string file)
        {
            try { return system.Exists(file) && int.TryParse(system.ReadText(file).Trim(), CultureInfo.InvariantCulture, out int value) && value is > 0 and < Nonsense ? value : null; }
            catch (IOException) { return null; }
        }
    }

    [GeneratedRegex(@"([0-9a-f]{4}:[0-9a-f]{2}:[0-9a-f]{2}\.[0-7]): (?:Direct firmware load for|firmware: failed to load) (\S+)", RegexOptions.IgnoreCase)]
    private static partial Regex MissingFirmware();

    [GeneratedRegex(@"Bluetooth: hci\d+: .*(?:failed|can't).*firmware.*", RegexOptions.IgnoreCase)]
    private static partial Regex BluetoothFailed();

    [GeneratedRegex(@"\b\d{3}\.\d+(?:\.\d+)?\b")]
    private static partial Regex DriverVersion();

    [GeneratedRegex(@"^[ *]*(node\.name|node\.description) = ""(.*)""", RegexOptions.Multiline)]
    private static partial Regex NodeValue();

    [GeneratedRegex(@"^Volume: (\d+\.\d+)( \[MUTED\])?")]
    private static partial Regex NodeVolume();

    [GeneratedRegex(@"/libnvidia-ml\.so\.(\d{3}\.\d+(?:\.\d+)?)$")]
    private static partial Regex LibraryVersion();

    [GeneratedRegex(@"^printer (\S+) disabled since [^\n]*(?:\n\t([^\n]*))?", RegexOptions.Multiline)]
    private static partial Regex PausedPrinter();
}
