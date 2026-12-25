using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace KillerBench.Engine.Linux;

/// <summary>Services and startup.</summary>
internal static partial class ServiceChecks
{
    private const string Area = "Services and startup", OwnUnit = "user/";
    /// <summary>Asking the log about each of a hundred failed services would take too long.</summary>
    private const int MostReasons = 10;
    /// <summary>A service that restarted this often and did it again just now isn't settling down.</summary>
    private const int ManyRestarts = 3, JustNowSeconds = 600;
    /// <summary>From the kernel's start to the finished system, without the time the firmware takes.</summary>
    private const int SlowStartSeconds = 60;

    public static IReadOnlyList<LinuxCheck> All { get; } =
    [
        new("services.failed", Area, "Services", FailedAsync),
        new("services.restarting", Area, "Service restarts", RestartingAsync),
        new("services.timers", Area, "Timers", TimersAsync),
        new("services.startup-time", Area, "Startup time", StartupTimeAsync),
        new("services.autostart", Area, "Startup programs", AutostartAsync)
    ];

    // Disks and network shares that didn't mount are units too, so they show up here.
    private static async Task<PrimitiveResult> FailedAsync(ILinuxSystem system, CancellationToken token)
    {
        var found = new Evidence();
        await EachScopeAsync(system, found, async own =>
        {
            foreach (var unit in await FailedUnitsAsync(system, own, token).ConfigureAwait(false))
            {
                string? last = found.Count < MostReasons ? await LastMessageAsync(unit.Value, own).ConfigureAwait(false) : null;
                Phrase description = Exact(unit.Detail ?? "");
                found.Found(own ? OwnUnit + unit.Value : unit.Value, Exact(unit.Label), last is null ? description : (Phrase)$"{description}. Last message: {Exact(last)}");
            }
        }).ConfigureAwait(false);
        return found.Result(system.IsRoot ? (Phrase)$"No system service has failed." : (Phrase)$"No service has failed.",
            names => $"These didn't start or ended with an error: {names}.", first => $"To see why {Exact(first.Label)} failed, run: {Exact("systemctl " + (IsOwn(first) ? "--user " : "") + "status " + ShellText.Quote(first.Label))}");

        // Only an extra. The failed service counts with or without it.
        async Task<string?> LastMessageAsync(string unit, bool own)
        {
            if (!own && !SystemLog.CanRead(system)) return null;
            try
            {
                var answer = await SystemLog.AskAsync(system, token, (own ? "--user-unit=" : "--unit=") + unit, "--boot", "--lines=1", "--output=cat").ConfigureAwait(false);
                return answer.Lines.LastOrDefault();
            }
            catch (IncompleteException) { return null; }
        }
    }

    /// <summary>Whether it is one of the person's own services and not one of the system.</summary>
    private static bool IsOwn(ProbeChoice unit) => unit.Value.StartsWith(OwnUnit, StringComparison.Ordinal);

    internal static async Task<IReadOnlyList<ProbeChoice>> FailedUnitsAsync(ILinuxSystem system, bool own, CancellationToken token)
    {
        using var units = JsonDocument.Parse(await AskAsync(system, own, token, "list-units", "--failed", "--output=json", "--no-pager").ConfigureAwait(false));
        return [.. units.RootElement.EnumerateArray().Select(unit => new ProbeChoice(Text(unit, "unit"), Text(unit, "unit")) { Detail = Text(unit, "description") })];
    }

    private static async Task<PrimitiveResult> RestartingAsync(ILinuxSystem system, CancellationToken token)
    {
        var found = new Evidence();
        double uptime = double.Parse(system.ReadText("/proc/uptime").Split(' ')[0], CultureInfo.InvariantCulture);
        await EachScopeAsync(system, found, async own =>
        {
            string text = await AskAsync(system, own, token, "show", "--type=service", "--property=Id,NRestarts,SubState,ExecMainStartTimestampMonotonic", "--no-pager", "*.service").ConfigureAwait(false);
            foreach (var service in Blocks(text))
            {
                // The sign-in prompt of a text console starts again after every sign-out. That is how it should be.
                if (!service.TryGetValue("Id", out string? name) || name.Contains("getty", StringComparison.Ordinal)) continue;
                int restarts = int.Parse(service["NRestarts"], CultureInfo.InvariantCulture);
                double started = long.Parse(service["ExecMainStartTimestampMonotonic"], CultureInfo.InvariantCulture) / 1_000_000d;
                if (restarts >= ManyRestarts && (service["SubState"] == "auto-restart" || service["SubState"] == "running" && uptime - started < JustNowSeconds))
                    found.Found(own ? OwnUnit + name : name, Exact(name), $"Restarted {restarts} times");
            }
        }).ConfigureAwait(false);
        return found.Result($"No service is caught in restarts.", names => $"These stop and start again and again: {names}.", first => $"To see why {Exact(first.Label)} doesn't keep running, run: {Exact("journalctl " + (IsOwn(first) ? "--user " : "") + "-u " + ShellText.Quote(first.Label) + " -b")}");
    }

    private static async Task<PrimitiveResult> TimersAsync(ILinuxSystem system, CancellationToken token)
    {
        var found = new Evidence();
        string failed = "";
        await EachScopeAsync(system, found, async own =>
        {
            using var timers = JsonDocument.Parse(await AskAsync(system, own, token, "list-timers", "--all", "--output=json", "--no-pager").ConfigureAwait(false));
            var jobs = timers.RootElement.EnumerateArray().Select(timer => (Timer: Text(timer, "unit"), Job: Text(timer, "activates"))).ToArray();
            if (jobs.Length == 0) return;
            // Several timers can start the same job.
            var results = Blocks(await AskAsync(system, own, token, ["show", .. jobs.Select(job => job.Job).Distinct(StringComparer.Ordinal), "--property=Id,Result", "--no-pager"]).ConfigureAwait(false))
                .GroupBy(block => block["Id"], StringComparer.Ordinal).ToDictionary(same => same.Key, same => same.First().GetValueOrDefault("Result", "success"), StringComparer.Ordinal);
            foreach (var (timer, job) in jobs)
            {
                if (results.GetValueOrDefault(job, "success") is not "success" and var how)
                {
                    if (found.Count == 0) failed = job;
                    found.Found(own ? OwnUnit + timer : timer, Exact(timer), $"{Exact(job)} ended with: {Exact(how)}");
                }
            }
        }).ConfigureAwait(false);
        return found.Result($"Every job that runs on a timer ended well the last time.", names => $"The last run of these ended with an error: {names}.",
            first => $"To see why {Exact(failed)} failed, run: {Exact("journalctl " + (IsOwn(first) ? "--user " : "") + "-u " + ShellText.Quote(failed) + " -b")}");
    }

    private static async Task<PrimitiveResult> StartupTimeAsync(ILinuxSystem system, CancellationToken token)
    {
        var time = await system.RunAsync(new("systemd-analyze", "time", "--no-pager"), token).ConfigureAwait(false);
        double seconds = StartPart().Matches(time.Output).Where(part => part.Groups[2].Value is "kernel" or "initrd" or "userspace").Sum(part => Seconds(part.Groups[1].Value));
        if (seconds <= 0) throw new FormatException(time.Output.Split('\n')[0]);
        if (seconds < SlowStartSeconds) return Evidence.Good($"The system started in {Say.Time(TimeSpan.FromSeconds(Math.Max(1, Math.Round(seconds))))}.");
        var found = new Evidence();
        var chain = await system.RunAsync(new("systemd-analyze", "critical-chain", "--no-pager"), token).ConfigureAwait(false);
        foreach (var step in ChainStep().Matches(chain.Output).Select(step => (Unit: step.Groups[1].Value, Took: Seconds(step.Groups[2].Value))).Where(step => step.Took >= 1).OrderByDescending(step => step.Took).Take(10))
            found.Found(step.Unit, detail: Say.Seconds(step.Took));
        return found.Count == 0 ? Evidence.Bad($"The system needed {Say.Seconds(seconds)} to start.")
            : found.Result($"", names => $"The system needed {Say.Seconds(seconds)} to start. It waited longest for: {names}.", $"Look at the whole order with: {Exact("systemd-analyze critical-chain")}");
    }

    private static Task<PrimitiveResult> AutostartAsync(ILinuxSystem system, CancellationToken token)
    {
        var found = new Evidence();
        if (system.IsRoot) found.Missed($"The startup programs of a person can only be read from their account. Run this check without sudo.");
        // A person's own file replaces the system's file of the same name.
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var left = new List<ProbeChoice>();
        foreach (string folder in new[] { system.Home + "/.config/autostart", "/etc/xdg/autostart" })
            found.Read(() =>
            {
                foreach (string file in system.List(folder).Where(name => name.EndsWith(".desktop", StringComparison.Ordinal) && seen.Add(name)))
                    found.Read(() => Look(folder + "/" + file));
            });
        var result = found.Result($"Every startup program is there.", names => $"These are set to start with the desktop, and their program is gone: {names}.",
            $"Remove them in the desktop's startup settings, or delete the file.");
        // A package that was removed leaves its settings behind. Nobody chose that program, so nobody misses it.
        return Task.FromResult(result.Value != Evidence.Healthy || left.Count == 0 ? result
            : Evidence.Info($"Removed programs left startup entries that do nothing: {List(left.Select(entry => entry.Label))}.") with { Choices = left });

        void Look(string path)
        {
            var entry = DesktopEntry.Read(system.ReadText(path));
            if (entry.GetValueOrDefault("Hidden") == "true" || entry.GetValueOrDefault("X-GNOME-Autostart-enabled") == "false" || !entry.TryGetValue("Exec", out string? command)) return;
            // A file with TryExec says itself that its program may be missing.
            if (entry.ContainsKey("TryExec")) return;
            string? program = DesktopEntry.Program(command);
            if (program is null || Programs.Exists(system, program)) return;
            bool own = path.StartsWith(system.Home + "/", StringComparison.Ordinal);
            string name = entry.GetValueOrDefault("Name") ?? Path.GetFileName(path);
            Phrase detail = $"{Exact(program)} isn't there. File: {Exact(own ? "~" + path[system.Home.Length..] : path)}";
            if (own) found.Found(path, Exact(name), detail);
            else left.Add(new(path, name) { Detail = detail });
        }
    }

    /// <summary>The system's services, and the person's own ones. Root has no session here, so theirs can only be read from their account.</summary>
    private static async Task EachScopeAsync(ILinuxSystem system, Evidence found, Func<bool, Task> read)
    {
        await found.ReadAsync(() => read(false)).ConfigureAwait(false);
        if (!system.IsRoot) await found.ReadAsync(() => read(true)).ConfigureAwait(false);
    }

    private static async Task<string> AskAsync(ILinuxSystem system, bool own, CancellationToken token, params string[] arguments) =>
        (await system.RunAsync(new("systemctl", own ? ["--user", .. arguments] : arguments), token).ConfigureAwait(false)).Output;

    /// <summary>The answer of "systemctl show": one block of NAME=VALUE lines for each unit.</summary>
    internal static IEnumerable<Dictionary<string, string>> Blocks(string text)
    {
        foreach (string block in text.Split("\n\n", StringSplitOptions.RemoveEmptyEntries))
        {
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string line in block.Split('\n'))
                if (line.Split('=', 2) is [var name, var value]) values[name] = value;
            if (values.Count > 0) yield return values;
        }
    }

    private static string Text(JsonElement element, string name) => element.GetProperty(name).GetString() ?? throw new FormatException((Phrase)$"{Exact(name)} is empty.");

    /// <summary>"1min 33.504s" and "850ms", as systemd writes them.</summary>
    private static double Seconds(string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Sum(part => part switch
    {
        [.. var number, 'm', 's'] => double.Parse(number, CultureInfo.InvariantCulture) / 1000,
        [.. var number, 'u', 's'] => double.Parse(number, CultureInfo.InvariantCulture) / 1_000_000,
        [.. var number, 'm', 'i', 'n'] => double.Parse(number, CultureInfo.InvariantCulture) * 60,
        [.. var number, 's'] => double.Parse(number, CultureInfo.InvariantCulture),
        [.. var number, 'h'] => double.Parse(number, CultureInfo.InvariantCulture) * 3600,
        _ => throw new FormatException((Phrase)$"'{Exact(part)}' is not a length of time.")
    });

    [GeneratedRegex(@"((?:\d[\d.]*(?:h|min|s|ms|us) ?)+)\((\w+)\)")]
    private static partial Regex StartPart();

    [GeneratedRegex(@"([A-Za-z0-9:_.\\@-]+) @(?:\d[\d.]*(?:h|min|s|ms|us) ?)+\+((?:\d[\d.]*(?:h|min|s|ms|us) ?)+)")]
    private static partial Regex ChainStep();
}
