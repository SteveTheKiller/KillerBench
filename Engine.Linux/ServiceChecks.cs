using System.Text.Json;

namespace KillerBench.Engine.Linux;

/// <summary>Services and startup.</summary>
internal static class ServiceChecks
{
    private const string Area = "Services and startup";
    /// <summary>Asking the log about each of a hundred failed services would take too long.</summary>
    private const int MostReasons = 10;

    public static IReadOnlyList<LinuxCheck> All { get; } =
    [
        new("services.failed", Area, "Failed services", FailedAsync)
    ];

    // Disks and network shares that didn't mount are units too, so they show up here.
    private static async Task<PrimitiveResult> FailedAsync(ILinuxSystem system, CancellationToken token)
    {
        var found = new Evidence();
        await found.ReadAsync(() => ReadAsync(own: false)).ConfigureAwait(false);
        // Root has no session here, so a person's own services can only be read from their account.
        if (!system.IsRoot) await found.ReadAsync(() => ReadAsync(own: true)).ConfigureAwait(false);
        return found.Result(system.IsRoot ? (FormattableString)$"No system service has failed." : $"No service has failed.",
            names => $"These didn't start or ended with an error: {names}.", $"See why with: systemctl status NAME");

        async Task ReadAsync(bool own)
        {
            string[] scope = own ? ["--user"] : [];
            var answer = await system.RunAsync(new("systemctl", [.. scope, "list-units", "--failed", "--output=json", "--no-pager"]), token).ConfigureAwait(false);
            using var units = JsonDocument.Parse(answer.Output);
            foreach (var unit in units.RootElement.EnumerateArray())
            {
                string name = unit.GetProperty("unit").GetString() ?? throw new FormatException("A service without a name.");
                string? about = unit.GetProperty("description").GetString();
                string? last = found.Count < MostReasons ? await LastMessageAsync(name, own).ConfigureAwait(false) : null;
                found.Found(own ? "user/" + name : name, name, last is null ? about : about + ". Last message: " + last);
            }
        }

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
}
