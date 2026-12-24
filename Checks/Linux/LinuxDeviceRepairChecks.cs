using System.IO;
using KillerBench.Engine.Core.Recipes;
using KillerBench.Engine.Linux;

/// <summary>The repairs of printing and sound. The answers have the form that was recorded on Ubuntu for the checks, with other names.</summary>
internal static class LinuxDeviceRepairChecks
{
    private const string Printers = "lpstat -p", Jobs = "lpstat -o", Scheduler = "lpstat -r";
    private const string Paused = "printer Office_HP disabled since Sun Dec 13 14:15:03 2026 -\n\tOut of paper\nprinter PDF is idle.  enabled since Sun Dec 13 14:15:03 2026\nprinter Büro disabled since Sun Dec 13 14:15:03 2026 -\n\treason unknown\n";
    private const string Ready = "printer Office_HP now printing Office_HP-12.  enabled since Sun Dec 13 14:16:03 2026\nprinter PDF is idle.  enabled since Sun Dec 13 14:15:03 2026\nprinter Büro disabled since Sun Dec 13 14:15:03 2026 -\n\treason unknown\n";
    private const string Two = "Office_HP-12            someone         1024000   Tue 22 Dec 2026 09:10:11 AM CET\nOffice_HP-13            some one           2048   Tue 22 Dec 2026 09:12:00 AM CET\n";
    private const string OnlyTheOther = "Office_HP-13            some one           2048   Tue 22 Dec 2026 09:12:00 AM CET\n";

    internal static async Task RunAsync(string scratch)
    {
        await ResumeAsync(scratch);
        await CancelAsync(scratch);
        await SoundAsync(scratch);
        Console.WriteLine("PASS: a paused Linux printer, one print job and the person's own sound service are repaired one at a time, and no name of a person is shown; handwritten answers only.");
    }

    private static async Task ResumeAsync(string scratch)
    {
        const string Id = "devices.printer-resume", Resume = "cupsenable Office_HP";
        await using var desk = new RepairSample(scratch, Id, "printer");
        var preview = await desk.LookAsync(Office());
        LinuxSample.Require(preview.Choices is [{ Value: "Office_HP", Detail: "Out of paper. 2 documents wait and start to print." }, { Value: "Büro", Detail: "No document waits." }], "Paused printers can be picked, with what comes out of them: " + string.Join(" | ", (preview.Choices ?? []).Select(item => item.Value + ": " + item.Detail)) + preview.Detail);
        LinuxSample.Require((await LinuxSample.CheckAsync(Office(), "devices.printing")).Repairs is [Id, "devices.print-job-cancel"], "The check names both repairs.");
        await desk.RepairedAsync(Office(), Office(root: true).Change(Resume, computer => computer.Answer(Printers, Ready)), Resume, "Office_HP");
        // The paper is still missing, so the printer pauses again after the first page.
        await desk.UnprovenAsync(Office(), Office(root: true).Change(Resume, computer => { computer.Answer(Printers, Ready); computer.AfterWaiting(2, later => later.Answer(Printers, Paused)); }), "paused again", "Office_HP");
        await desk.NothingAsync(Office().Answer(Printers, "printer PDF is idle.  enabled since Sun Dec 13 14:15:03 2026\n"), RecipeRunOutcome.Clear, "A printer that is ready is left alone.");
        await desk.NothingAsync(Office().Answer(Scheduler, "scheduler is not running\n", 1), RecipeRunOutcome.NeedsAttention, "Without the print service, no printer can be asked.");
        await desk.NothingAsync(Office().Answer(Printers, "", 1, "lpstat: Unauthorized"), RecipeRunOutcome.Unknown, "Not knowing isn't enough.");
    }

    private static async Task CancelAsync(string scratch)
    {
        const string Id = "devices.print-job-cancel", Cancel = "cancel Office_HP-12";
        await using var desk = new RepairSample(scratch, Id, "job");
        var preview = await desk.LookAsync(Office());
        LinuxSample.Require(preview.Choices is [{ Value: "Office_HP-12", Detail: "1 MB, waiting since Tue 22 Dec 2026 09:10:11 AM CET" }, { Value: "Office_HP-13" }], "Each job can be picked, with its size and time: " + string.Join(" | ", (preview.Choices ?? []).Select(item => item.Value + ": " + item.Detail)) + preview.Detail);
        LinuxSample.Require(!(preview.Detail + string.Join("", (preview.Choices ?? []).Select(item => item.Label + item.Detail))).Contains("some", StringComparison.Ordinal), "Who sent it isn't shown.");
        await desk.RepairedAsync(Office(), Office(root: true).Change(Cancel, computer => computer.AfterWaiting(1, later => later.Answer(Jobs, OnlyTheOther))), Cancel, "Office_HP-12");
        await desk.UnprovenAsync(Office(), Office(root: true).Change(Cancel, _ => { }), "still there", "Office_HP-12");
        await desk.NothingAsync(Office().Answer(Jobs, ""), RecipeRunOutcome.Clear, "Without a job there is nothing to cancel.");
        await desk.NothingAsync(Office().Answer(Jobs, "a new form\n"), RecipeRunOutcome.Unknown, "A list in another form isn't an empty one.");
    }

    private static async Task SoundAsync(string scratch)
    {
        const string Id = "devices.sound-restart", Outputs = "pactl --format=json list sinks", Standard = "pactl get-default-sink", Cards = "/proc/asound/cards", Units = "/usr/lib/systemd/user/";
        const string Wire = "systemctl --user restart pipewire.service pipewire-pulse.service wireplumber.service", Pulse = "systemctl --user restart pulseaudio.service";
        const string Speakers = """[{"index":54,"name":"alsa_output.pci","description":"Speakers","mute":false,"volume":{"front-left":{"value":65536}}}]""";
        RecordedLinux Mute() => Computer(false).File(Cards, " 0 [PCH            ]: HDA-Intel - HDA Intel PCH\n").Answer(Outputs, "", 1, "Connection failure: Connection refused").File(Units + "pipewire.service", "").File(Units + "pipewire-pulse.service", "").File(Units + "wireplumber.service", "");
        void Plays(RecordedLinux computer) => computer.AfterWaiting(2, later => later.Answer(Outputs, Speakers).Answer(Standard, "alsa_output.pci\n"));

        await using var desk = new RepairSample(scratch, Id);
        LinuxSample.Require((await LinuxSample.CheckAsync(Mute(), "devices.sound")).Repairs is [Id], "The check names the repair.");
        await desk.RepairedAsync(Mute(), Mute().Change(Wire, Plays), Wire);
        // An older system plays through PulseAudio. When both are there, PipeWire has taken over.
        RecordedLinux Older() => Mute().Gone(Units + "pipewire-pulse.service").File(Units + "pulseaudio.service", "");
        await desk.RepairedAsync(Older(), Older().Change(Pulse, Plays), Pulse);
        await desk.RepairedAsync(Mute().File(Units + "pulseaudio.service", ""), Mute().File(Units + "pulseaudio.service", "").Change(Wire, Plays), Wire);
        await desk.UnprovenAsync(Mute(), Mute().Change(Wire, _ => { }), "doesn't answer");
        // A service that was really dead answers after 73 seconds, because it and the desktop first wait for each other. Its output comes a moment later. Measured on Ubuntu 26.04.
        const string Hung = "pactl didn't answer within 5 seconds.", MadeUp = """[{"index":34,"name":"auto_null","description":"Dummy Output","mute":false,"volume":{"front-left":{"value":65536}}}]""";
        RecordedLinux Slow() => Mute().File("/dev/snd/controlC0", "");
        await desk.RepairedAsync(Slow(), Slow().Change(Wire, computer => computer.Fail(Outputs, Hung).AfterWaiting(11, later => Plays(later.Answer(Outputs, MadeUp)))), Wire);
        await desk.UnprovenAsync(Slow(), Slow().Change(Wire, computer => computer.Fail(Outputs, Hung)), Hung);
        await desk.NothingAsync(Mute().Answer(Outputs, Speakers).Answer(Standard, "alsa_output.pci\n"), RecipeRunOutcome.Clear, "Sound that works isn't interrupted.");
        await desk.NothingAsync(Mute().File(Cards, "--- no soundcards ---\n"), RecipeRunOutcome.NeedsAttention, "A sound card doesn't appear by starting the service again.");
        // Nor does an output, on a card that has none.
        RecordedLinux Outputless(string played) => Mute().File("/dev/snd/controlC0", "").File("/proc/asound/pcm", played).Answer(Outputs, """[{"index":54,"name":"auto_null","description":"Dummy Output","mute":false,"volume":{"front-left":{"value":65536}}}]""");
        LinuxSample.Require((await LinuxSample.CheckAsync(Outputless(""), "devices.sound")).Repairs is [], "The check offers no repair that can't help.");
        await desk.NothingAsync(Outputless(""), RecipeRunOutcome.NeedsAttention, "A card with nothing to play to stays that way.");
        const string Played = "00-00: ALC269VC Analog : ALC269VC Analog : playback 1 : capture 1\n";
        LinuxSample.Require((await LinuxSample.CheckAsync(Outputless(Played), "devices.sound")).Repairs is [Id], "Where there are speakers, it does.");
        await desk.RepairedAsync(Outputless(Played), Outputless(Played).Change(Wire, Plays), Wire);
        await desk.NothingAsync(Mute().Gone(Units + "pipewire.service").Gone(Units + "pipewire-pulse.service").Gone(Units + "wireplumber.service"), RecipeRunOutcome.NeedsAttention, "A service that the session starts itself can't be started again from here.");
        LinuxSample.Require(LinuxRepairs.Find(Id) is { Personal: true }, "It needs no password.");
    }

    private static RecordedLinux Computer(bool root) => new RecordedLinux { IsRoot = root, UserId = root ? 0u : 1000u, Home = root ? "/root" : "/home/person" }.File("/etc/os-release", LinuxRepairChecks.Trixie);
    private static RecordedLinux Office(bool root = false) => Computer(root).Answer(Scheduler, "scheduler is running\n").Answer(Printers, Paused).Answer(Jobs, Two);
}
