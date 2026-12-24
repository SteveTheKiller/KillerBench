using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Linux;

/// <summary>Devices. The virtual computers here have no sound card, no printer, no battery and no sensors, so these samples are handwritten after the manuals and the
/// kernel's documentation until the lab confirms them.</summary>
internal static class LinuxDeviceChecks
{
    internal static async Task RunAsync()
    {
        await DriversAsync();
        await GraphicsAsync();
        await FirmwareAsync();
        await PrintingAsync();
        await SoundAsync();
        await PowerAsync();
        Console.WriteLine("PASS: Linux devices: each check finds its problem and stays incomplete when a part can't be read; handwritten output only.");
    }

    private const string Log = "journalctl --dmesg --boot --grep=irmware --output=cat --no-pager --quiet";
    private static RecordedLinux Logged() => new RecordedLinux().File("/etc/machine-id", "0123\n").File("/var/log/journal/0123/system.journal", "");
    private static RecordedLinux Card(RecordedLinux computer, string slot, string kind, string vendor, string device, string? driver, string? works = null)
    {
        string folder = "/sys/bus/pci/devices/" + slot + "/";
        computer.File(folder + "class", kind + "\n").File(folder + "vendor", vendor + "\n").File(folder + "device", device + "\n");
        if (driver is not null) computer.Link(folder + "driver", "../../../bus/pci/drivers/" + driver);
        if (works is not null) computer.File(folder + works + "/uevent", "");
        return computer;
    }

    private static async Task DriversAsync()
    {
        const string Id = "devices.drivers";
        const string Names = "# comment\n8086  Intel Corporation\n\t2725  Wi-Fi 6E(802.11ax) AX210/AX1675* 2x2 [Typhoon Peak]\n\t\t8086 0020  Wi-Fi 6E AX210\n10de  NVIDIA Corporation\n\t2725  Something else\n";
        RecordedLinux Wireless(string? driver, string? works) => Card(Card(Logged(), "0000:00:00.0", "0x060000", "0x8086", "0x4660", null), "0000:00:14.3", "0x028000", "0x8086", "0x2725", driver, works).File("/usr/share/misc/pci.ids", Names);
        LinuxSample.Is(await LinuxSample.CheckAsync(Wireless("iwlwifi", "net").Answer(Log, "", 1), Id), CheckStatus.Healthy);
        // iwlwifi asks for newer files first and is content with an older one. The adapter works, so this is no problem.
        const string Asked = "iwlwifi 0000:00:14.3: Direct firmware load for iwlwifi-ty-a0-gf-a0-89.ucode failed with error -2\n";
        LinuxSample.Is(await LinuxSample.CheckAsync(Wireless("iwlwifi", "net").Answer(Log, Asked), Id), CheckStatus.Healthy);
        var silent = await LinuxSample.CheckAsync(Wireless("iwlwifi", null).Answer(Log, Asked), Id);
        LinuxSample.Is(silent, CheckStatus.Problem, "Wi-Fi 6E(802.11ax) AX210");
        LinuxSample.Require(silent.Items is [{ Detail: "Its firmware file is missing: iwlwifi-ty-a0-gf-a0-89.ucode" }], "The missing file is named: " + silent.Items[0].Detail);
        var bare = await LinuxSample.CheckAsync(Wireless(null, null).Answer(Log, "", 1), Id);
        LinuxSample.Is(bare, CheckStatus.Problem, "AX210");
        LinuxSample.Require(bare.Items is [{ Detail: "It has no driver" }], "A device without a driver is said to have none.");
        LinuxSample.Is(await LinuxSample.CheckAsync(Card(Logged(), "0000:00:14.3", "0x028000", "0x8086", "0x2725", null).Answer(Log, "", 1), Id), CheckStatus.Problem, "network adapter 8086:2725");
        LinuxSample.Is(await LinuxSample.CheckAsync(Logged().Answer(Log, "Bluetooth: hci0: Failed to load firmware file (-2)\nBluetooth: hci0: Failed to set up firmware (-2)\n"), Id), CheckStatus.Problem, "Bluetooth");
        LinuxSample.Is(await LinuxSample.CheckAsync(Card(new RecordedLinux(), "0000:00:14.3", "0x028000", "0x8086", "0x2725", "iwlwifi", "net"), Id), CheckStatus.Incomplete);
        // What the drivers do shows even without the log.
        LinuxSample.Is(await LinuxSample.CheckAsync(Card(new RecordedLinux(), "0000:00:14.3", "0x028000", "0x8086", "0x2725", null), Id), CheckStatus.Problem, "Not everything could be read");
    }

    private static async Task GraphicsAsync()
    {
        const string Id = "devices.graphics", Loaded = "/proc/driver/nvidia/version", Library = "/usr/lib/x86_64-linux-gnu/libnvidia-ml.so.1";
        const string Open = "NVRM version: NVIDIA UNIX Open Kernel Module for x86_64  580.95.05  Release Build  (dvs-builder@U22)\nGCC version:  gcc version 15.2.0\n";
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux(), Id), CheckStatus.NotPresent);
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().File(Loaded, Open).Link(Library, "libnvidia-ml.so.580.95.05"), Id), CheckStatus.Healthy, "580.95.05");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().File(Loaded, "NVRM version: NVIDIA UNIX x86_64 Kernel Module  580.82.09  Tue Aug  5 2026\n").Link(Library, "libnvidia-ml.so.580.95.05"), Id), CheckStatus.Problem, "580.82.09", "580.95.05");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().File(Loaded, Open), Id), CheckStatus.Incomplete);
        // Debian goes there in three steps, and only the last one names a version.
        static RecordedLinux Debian(string last) => new RecordedLinux().File(Loaded, Open).Link(Library, "../../../etc/alternatives/nvidia--libnvidia-ml.so.1-x86_64-linux-gnu").Link("/etc/alternatives/nvidia--libnvidia-ml.so.1-x86_64-linux-gnu", "/usr/lib/x86_64-linux-gnu/nvidia/current/libnvidia-ml.so.1").Link("/usr/lib/x86_64-linux-gnu/nvidia/current/libnvidia-ml.so.1", last);
        LinuxSample.Is(await LinuxSample.CheckAsync(Debian("libnvidia-ml.so.580.95.05"), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Debian("something-else"), Id), CheckStatus.Incomplete);
    }

    private static async Task FirmwareAsync()
    {
        const string Id = "devices.firmware-updates", Ask = "fwupdmgr get-updates --json --no-metadata-check --no-unreported-check --no-remote-check";
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux(), Id), CheckStatus.NotPresent);
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Answer(Ask, """{"Error":{"Domain":"FwupdError","Code":9,"Message":"No updates available"}}""", 2), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Answer(Ask, """{"Devices":[]}"""), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Answer(Ask, """{"Devices":[{"Name":"System Firmware","Version":"1.20.0","Releases":[{"Version":"1.24.0"},{"Version":"1.22.0"}]}]}"""), Id), CheckStatus.Information, "System Firmware");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Answer(Ask, "", 1, "Failed to connect to daemon: Timeout was reached"), Id), CheckStatus.Incomplete, "Failed to connect");
    }

    private static async Task PrintingAsync()
    {
        const string Id = "devices.printing", Printers = "lpstat -p", Jobs = "lpstat -o", Scheduler = "lpstat -r";
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux(), Id), CheckStatus.NotPresent);
        static RecordedLinux Office(string printers, string jobs) => new RecordedLinux().Answer(Scheduler, "scheduler is running\n").Answer(Printers, printers).Answer(Jobs, jobs);
        // Recorded on Ubuntu, except for the printer's name.
        const string Idle = "printer Office is idle.  enabled since Sun Dec 13 14:15:03 2026\n";
        LinuxSample.Is(await LinuxSample.CheckAsync(Office(Idle, ""), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Office("", ""), Id), CheckStatus.Incomplete);
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Answer(Scheduler, "scheduler is running\n").Answer(Printers, "", 1, "lpstat: No destinations added."), Id), CheckStatus.Information, "No printer");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Answer(Scheduler, "scheduler is not running\n"), Id), CheckStatus.Problem, "print service");
        var paused = await LinuxSample.CheckAsync(Office(Idle + "printer Label disabled since Mon 21 Dec 2026 05:00:00 PM PST -\n\tPaused\n", ""), Id);
        LinuxSample.Is(paused, CheckStatus.Problem, "Label");
        LinuxSample.Require(paused.Items is [{ Detail: "It is paused: Paused" }], "The reason is shown: " + paused.Items[0].Detail);
        LinuxSample.Says(paused, "sudo cupsenable Label");
        var waiting = await LinuxSample.CheckAsync(Office(Idle, "Office-41               person          10240   Tue 22 Dec 2026 09:14:02 AM PST\nOffice-42               person           2048   Tue 22 Dec 2026 09:20:41 AM PST\n"), Id);
        LinuxSample.Is(waiting, CheckStatus.Information, "Documents are waiting to be printed: 2");
        LinuxSample.Says(waiting, "cancel Office-41");
        // Someone else's file name or account has no place in a report.
        LinuxSample.Require(waiting.Next?.Contains("person", StringComparison.Ordinal) == false, "Who sent the document isn't said: " + waiting.Next);
        LinuxSample.Is(await LinuxSample.CheckAsync(Office("printer Label disabled since Mon 21 Dec 2026 05:00:00 PM PST -\n\tPaused\n", "Label-7 person 10 Tue 22 Dec 2026 09:14:02 AM PST\n"), Id), CheckStatus.Problem, "to be printed: 1");
    }

    private static async Task SoundAsync()
    {
        const string Id = "devices.sound", Outputs = "pactl --format=json list sinks", Standard = "pactl get-default-sink";
        const string Card = " 0 [PCH            ]: HDA-Intel - HDA Intel PCH\n                      HDA Intel PCH at 0x6015190000 irq 172\n";
        // The form was recorded on Ubuntu 26.04.
        static string Sink(string name, string text, bool muted, int volume = 65536) => """{"index":54,"state":"SUSPENDED","name":" """.TrimEnd() + name + "\",\"description\":\"" + text + "\",\"mute\":" + (muted ? "true" : "false") +
            ",\"volume\":{\"front-left\":{\"value\":" + volume + ",\"value_percent\":\"100%\",\"db\":\"0.00 dB\"},\"front-right\":{\"value\":" + volume + ",\"value_percent\":\"100%\",\"db\":\"0.00 dB\"}}}";
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux(), Id), CheckStatus.NotPresent);
        static RecordedLinux Desktop(string cards, string sinks, string standard) => new RecordedLinux().File("/proc/asound/cards", cards).File("/dev/snd/controlC0", "").Answer(Outputs, "[" + sinks + "]").Answer(Standard, standard + "\n");
        LinuxSample.Is(await LinuxSample.CheckAsync(Desktop(Card, Sink("alsa_output.pci", "Speakers", false), "alsa_output.pci"), Id), CheckStatus.Healthy, "Speakers");
        LinuxSample.Is(await LinuxSample.CheckAsync(Desktop(Card, Sink("alsa_output.pci", "Speakers", true), "alsa_output.pci"), Id), CheckStatus.Information, "muted");
        LinuxSample.Is(await LinuxSample.CheckAsync(Desktop(Card, Sink("auto_null", "Dummy Output", false), "auto_null"), Id), CheckStatus.Problem, "no output");
        // The card of a virtual machine can be there with nothing to play to, and a microphone has nothing either. No restart changes that. Recorded on SN04.
        const string Pcm = "/proc/asound/pcm";
        var silent = await LinuxSample.CheckAsync(Desktop(Card, Sink("auto_null", "Dummy Output", false), "auto_null").File(Pcm, ""), Id);
        LinuxSample.Is(silent, CheckStatus.Problem, "nothing to play to");
        LinuxSample.Require(silent.Next?.Contains("restart", StringComparison.Ordinal) == false && silent.Next.Contains("virtual machine", StringComparison.Ordinal), "A restart isn't named where it can't help: " + silent.Next);
        LinuxSample.Is(await LinuxSample.CheckAsync(Desktop(Card, Sink("auto_null", "Dummy Output", false), "auto_null").File(Pcm, "01-00: USB Audio : USB Audio : capture 1\n"), Id), CheckStatus.Problem, "nothing to play to");
        // The same card with speakers, and a service that hasn't found them.
        var lost = await LinuxSample.CheckAsync(Desktop(Card, Sink("auto_null", "Dummy Output", false), "auto_null").File(Pcm, "00-00: ALC269VC Analog : ALC269VC Analog : playback 1 : capture 1\n"), Id);
        LinuxSample.Require(lost is { Status: CheckStatus.Problem, Next: { } restart } && restart.Contains("systemctl --user restart", StringComparison.Ordinal), "There the restart can help: " + lost.Detail + " " + lost.Next);
        // Over SSH, or while the sign-in screen is up, the card belongs to someone else. Seen on Ubuntu 26.04.
        LinuxSample.Is(await LinuxSample.CheckAsync(Desktop(Card, Sink("auto_null", "Dummy Output", false), "auto_null").Deny("/dev/snd/controlC0"), Id), CheckStatus.Incomplete, "at the screen");
        LinuxSample.Is(await LinuxSample.CheckAsync(Desktop("--- no soundcards ---\n", Sink("auto_null", "Dummy Output", false), "auto_null"), Id), CheckStatus.Problem, "no sound card");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().File("/proc/asound/cards", Card).Answer(Outputs, "", 1, "Connection failure: Connection refused\npa_context_connect() failed: Connection refused"), Id), CheckStatus.Problem, "sound service");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux { IsRoot = true }.File("/proc/asound/cards", Card).Tool("pactl"), Id), CheckStatus.Incomplete, "without sudo");
        LinuxSample.Is(await LinuxSample.CheckAsync(Desktop(Card, Sink("alsa_output.pci", "Speakers", false, 0), "alsa_output.pci"), Id), CheckStatus.Information, "Speakers", "volume");

        // Ubuntu 26.04 comes without pactl. These answers were recorded there, only the name of the output is handwritten.
        const string Used = "wpctl inspect @DEFAULT_AUDIO_SINK@", Volume = "wpctl get-volume @DEFAULT_AUDIO_SINK@";
        static string Node(string name, string text) => "id 34, type PipeWire:Interface:Node\n    audio.channels = \"2\"\n  * media.class = \"Audio/Sink\"\n  * node.description = \"" + text + "\"\n    node.driver = \"true\"\n  * node.name = \"" + name + "\"\n  * object.serial = \"34\"\n";
        static RecordedLinux Wire(string node, string volume) => new RecordedLinux().File("/proc/asound/cards", Card).File("/dev/snd/controlC0", "").Answer(Used, node).Answer(Volume, volume);
        LinuxSample.Is(await LinuxSample.CheckAsync(Wire(Node("alsa_output.pci", "Speakers"), "Volume: 0.40\n"), Id), CheckStatus.Healthy, "Speakers");
        LinuxSample.Is(await LinuxSample.CheckAsync(Wire(Node("alsa_output.pci", "Speakers"), "Volume: 0.40 [MUTED]\n"), Id), CheckStatus.Information, "muted");
        LinuxSample.Is(await LinuxSample.CheckAsync(Wire(Node("alsa_output.pci", "Speakers"), "Volume: 0.00\n"), Id), CheckStatus.Information, "volume");
        LinuxSample.Is(await LinuxSample.CheckAsync(Wire(Node("auto_null", "Dummy Output"), "Volume: 1.00\n"), Id), CheckStatus.Problem, "no output");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().File("/proc/asound/cards", Card).Answer(Used, "", 2, "Could not connect to PipeWire"), Id), CheckStatus.Problem, "sound service");
        // It ends with 0 even when it found nothing.
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().File("/proc/asound/cards", Card).Answer(Used, "", 0, "Object '-1' not found"), Id), CheckStatus.Incomplete);
        LinuxSample.Is(await LinuxSample.CheckAsync(Wire(Node("alsa_output.pci", "Speakers"), "Node '34' not found\n"), Id), CheckStatus.Incomplete);
    }

    private static async Task PowerAsync()
    {
        const string Id = "devices.power";
        static RecordedLinux Battery(RecordedLinux computer, string full, string design, string unit = "energy", string scope = "") =>
            computer.File("/sys/class/power_supply/BAT0/uevent", $"POWER_SUPPLY_NAME=BAT0\nPOWER_SUPPLY_TYPE=Battery\n{scope}POWER_SUPPLY_STATUS=Discharging\nPOWER_SUPPLY_{unit.ToUpperInvariant()}_FULL_DESIGN={design}\nPOWER_SUPPLY_{unit.ToUpperInvariant()}_FULL={full}\nPOWER_SUPPLY_CAPACITY=71\n");
        static RecordedLinux Sensor(RecordedLinux computer, string now, string? limit, string chip = "coretemp") =>
            (limit is null ? computer : computer.File("/sys/class/hwmon/hwmon3/temp1_crit", limit + "\n")).File("/sys/class/hwmon/hwmon3/name", chip + "\n").File("/sys/class/hwmon/hwmon3/temp1_input", now + "\n");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux(), Id), CheckStatus.NotPresent);
        LinuxSample.Is(await LinuxSample.CheckAsync(Sensor(Battery(new RecordedLinux(), "44000000", "50000000"), "51000", "100000"), Id), CheckStatus.Healthy, "88 percent", "51 degrees");
        LinuxSample.Is(await LinuxSample.CheckAsync(Battery(new RecordedLinux(), "1900000", "4700000", "charge"), Id), CheckStatus.Problem, "40 percent");
        // A mouse has a battery too, and many report nonsense.
        LinuxSample.Is(await LinuxSample.CheckAsync(Battery(new RecordedLinux(), "1", "100", scope: "POWER_SUPPLY_SCOPE=Device\n"), Id), CheckStatus.NotPresent);
        LinuxSample.Is(await LinuxSample.CheckAsync(Sensor(new RecordedLinux(), "97000", "100000"), Id), CheckStatus.Problem, "97 degrees");
        LinuxSample.Is(await LinuxSample.CheckAsync(Sensor(new RecordedLinux(), "60000", null), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Sensor(new RecordedLinux(), "60000", "0"), Id), CheckStatus.Healthy);
        LinuxSample.Is(await LinuxSample.CheckAsync(Sensor(new RecordedLinux(), "-273150", "100000"), Id), CheckStatus.NotPresent);
        LinuxSample.Is(await LinuxSample.CheckAsync(Sensor(new RecordedLinux(), "98000", null, "k10temp"), Id), CheckStatus.Problem, "98 degrees");
        // A place on the board where nothing is connected shows 127 degrees and names no limit.
        LinuxSample.Is(await LinuxSample.CheckAsync(Sensor(new RecordedLinux(), "127000", null, "nct6798"), Id), CheckStatus.NotPresent);
    }
}
