using System.Globalization;
using System.Text.RegularExpressions;

namespace KillerBench.Engine.Linux;

/// <summary>Repairs of printing and sound.</summary>
internal static partial class DeviceRepairs
{
    private const string UserUnits = "/usr/lib/systemd/user/";
    private const TestedSystems Machines = TestedSystems.Debian13 | TestedSystems.Ubuntu2604, Everywhere = Machines | TestedSystems.Ubuntu2404 | TestedSystems.Fedora44 | TestedSystems.Leap16;
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(2);

    // CUPS allows every letter in the name of a printer except a space, / and #. One that starts with a dash would be an option.
    private const string PrinterName = @"[^\s/#\p{C}-][^\s/#\p{C}]*";

    internal static IReadOnlyList<LinuxRepair> All { get; } =
    [
        new("devices.printer-resume", "devices.printing", "Let a paused printer print again", "Switches the printer on again. Documents that wait for it start to print.",
            "the printer has stayed ready for six seconds. Whether paper came out is for you to see", Everywhere, new(PausedAsync, (_, printer) => new("cupsenable", printer), ReadyAsync))
        {
            Choice = new("printer", "The name of the paused printer", PrinterName),
            Undo = (_, printer) => "sudo cupsdisable " + ShellText.Quote(printer),
            ByHand = (_, printer) => "sudo cupsenable " + ShellText.Quote(printer),
            InContainers = true
        },
        new("devices.print-job-cancel", "devices.printing", "Cancel a stuck print job", "Removes the document that you pick from the list. It has to be printed again.",
            "the job is gone from the list", Everywhere, new(JobsAsync, (_, job) => new("cancel", job), CanceledAsync))
        {
            Choice = new("job", "The name of the print job", PrinterName + @"-\d+"),
            ByHand = (_, job) => "sudo cancel " + ShellText.Quote(job),
            InContainers = true
        },
        new("devices.sound-restart", "devices.sound", "Restart sound", "Starts your own sound service again. Whatever plays stops, and it can take a minute until the service answers.",
            "the sound service answers and has an output. Whether you hear it is for you to say", Machines, new(SilentAsync, (system, _) => new("systemctl", ["--user", "restart", .. SoundUnits(system)]), SoundAsync)) { Personal = true }
    ];

    private static async Task<PrimitiveResult> PausedAsync(ILinuxSystem system, CancellationToken token)
    {
        if (await DeviceChecks.PrintServiceAsync(system, token).ConfigureAwait(false) is { } problem) return problem;
        var paused = await DeviceChecks.PausedPrintersAsync(system, token).ConfigureAwait(false);
        if (paused is not { Count: > 0 }) return Evidence.Good($"No printer is paused.");
        var jobs = await WaitingAsync(system, token).ConfigureAwait(false);
        return Evidence.Fixable($"Paused: {List(paused.Select(printer => printer.Name))}.", [.. paused.Select(printer => new ProbeChoice(printer.Name, printer.Name) { Detail = About(printer) })]);

        Phrase About((string Name, string Reason) printer)
        {
            int waiting = jobs.Count(job => job.Value[..job.Value.LastIndexOf('-')] == printer.Name);
            return Sentences(printer.Reason.Length == 0 || printer.Reason == "reason unknown" ? null : (Phrase)Exact(printer.Reason.TrimEnd('.') + "."),
                waiting == 0 ? (Phrase)$"No document waits." : Plural(waiting, $"{1} document waits and starts to print.", $"{waiting} documents wait and start to print."));
        }
    }

    private static async Task<PrimitiveResult> ReadyAsync(ILinuxSystem system, string printer, CancellationToken token)
    {
        // A printer without paper takes the order and pauses again at the first page.
        for (int look = 0; ; look++)
        {
            var paused = await DeviceChecks.PausedPrintersAsync(system, token).ConfigureAwait(false) ?? throw new IncompleteException($"The print service doesn't know any printer now.");
            if (paused.FirstOrDefault(other => other.Name == printer) is { Name: not null } again) return Evidence.Bad(again.Reason.Length == 0 ? (Phrase)$"{Exact(printer)} is paused again: no reason was given." : (Phrase)$"{Exact(printer)} is paused again: {Exact(again.Reason)}.");
            if (look == 3) return Evidence.Good($"{Exact(printer)} is ready.");
            await system.WaitAsync(Pause, token).ConfigureAwait(false);
        }
    }

    private static async Task<PrimitiveResult> JobsAsync(ILinuxSystem system, CancellationToken token)
    {
        if (await DeviceChecks.PrintServiceAsync(system, token).ConfigureAwait(false) is { } problem) return problem;
        var jobs = await WaitingAsync(system, token).ConfigureAwait(false);
        return jobs.Count == 0 ? Evidence.Good($"No document waits to be printed.") : Evidence.Fixable($"Documents that wait to be printed: {jobs.Count}.", jobs);
    }

    private static async Task<PrimitiveResult> CanceledAsync(ILinuxSystem system, string job, CancellationToken token)
    {
        for (int look = 0; ; look++)
        {
            if (!(await WaitingAsync(system, token).ConfigureAwait(false)).Any(other => other.Value == job)) return Evidence.Good($"{Exact(job)} is gone.");
            if (look == 7) return Evidence.Bad($"{Exact(job)} is still there.");
            await system.WaitAsync(Pause, token).ConfigureAwait(false);
        }
    }

    // The line also holds the name of the person who sent it. That stays out of every record.
    private static async Task<IReadOnlyList<ProbeChoice>> WaitingAsync(ILinuxSystem system, CancellationToken token) =>
        [.. (await system.RunAsync(new("lpstat", "-o"), token).ConfigureAwait(false)).Lines.Select(line => PrintJob().Match(line) is { Success: true } job
            ? new ProbeChoice(job.Groups[1].Value, job.Groups[1].Value) { Detail = (Phrase)$"{Say.Size(ulong.Parse(job.Groups[2].Value, CultureInfo.InvariantCulture))}, waiting since {Exact(job.Groups[3].Value)}" } : throw new FormatException("lpstat -o."))];

    private static async Task<PrimitiveResult> SilentAsync(ILinuxSystem system, CancellationToken token)
    {
        var sound = await DeviceChecks.SoundAsync(system, token).ConfigureAwait(false);
        return sound is { Value: Evidence.Problem, Detail: { } detail } && DeviceChecks.CanPlay(system) && SoundUnits(system).Length > 0 ? Evidence.Fixable(Phrase.From(detail)) : sound;
    }

    private static async Task<PrimitiveResult> SoundAsync(ILinuxSystem system, string nothing, CancellationToken token)
    {
        // A service that was dead first waits for the desktop, and the desktop waits for it. Until both give up after about 75 seconds, no question gets an answer.
        for (int answers = 0, silences = 0; ;)
        {
            try
            {
                var sound = await DeviceChecks.SoundAsync(system, token).ConfigureAwait(false);
                if (sound.Value != Evidence.Problem || ++answers > 5) return sound;
            }
            catch (IncompleteException) when (++silences < 18) { }
            await system.WaitAsync(Pause, token).ConfigureAwait(false);
        }
    }

    // Where PipeWire speaks for PulseAudio, a PulseAudio that is also installed has to stay off.
    private static string[] SoundUnits(ILinuxSystem system) =>
        [.. (system.Exists(UserUnits + "pulseaudio.service") && !system.Exists(UserUnits + "pipewire-pulse.service") ? new[] { "pulseaudio.service" } : ["pipewire.service", "pipewire-pulse.service", "wireplumber.service"]).Where(unit => system.Exists(UserUnits + unit))];

    [GeneratedRegex(@"^(\S+-\d+) .*? (\d+)   (\S.*)$")]
    private static partial Regex PrintJob();
}
