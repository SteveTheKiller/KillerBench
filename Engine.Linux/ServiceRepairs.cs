using System.Text.Json;

namespace KillerBench.Engine.Linux;

/// <summary>Starts a failed service of the system again.</summary>
internal static class ServiceRepairs
{
    private const int MostLooks = 120, LooksToStay = 5;
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(2);
    // Starting one of these again throws people out of their session, or cuts every program off from the system.
    // The names of all of a service's aliases are compared, because the sign-in screen has a different one on every desktop.
    private static readonly HashSet<string> Never = new(["display-manager.service", "dbus.service", "dbus-broker.service", "systemd-logind.service"], StringComparer.Ordinal);

    internal static readonly LinuxRepair Restart = new("services.restart", "services.failed", "Restart a failed service", "Starts the service that you pick again. Programs that wait for it may start too.",
        "the service has kept running for ten seconds, or has ended without an error if it only runs once", TestedSystems.Debian13 | TestedSystems.Ubuntu2604 | TestedSystems.Ubuntu2404 | TestedSystems.Fedora44 | TestedSystems.Leap16,
        new(LookAsync, (_, service) => new("systemctl", "restart", "--no-block", "--", service), ProofAsync))
    {
        Choice = new("service", "The name of the failed service", @"[A-Za-z0-9:_][A-Za-z0-9:_.\\@-]*\.service"),
        Undo = (_, service) => "sudo systemctl stop " + ShellText.Quote(service),
        ByHand = (_, service) => "sudo systemctl restart " + ShellText.Quote(service),
        InContainers = true
    };

    // Only the system's own services. A person's failed ones are visible to them and not to root. Failed mounts are left out,
    // because their cause is in /etc/fstab or on another computer.
    private static async Task<PrimitiveResult> LookAsync(ILinuxSystem system, CancellationToken token)
    {
        var services = (await ServiceChecks.FailedUnitsAsync(system, own: false, token).ConfigureAwait(false)).Where(unit => unit.Value.EndsWith(".service", StringComparison.Ordinal)).ToArray();
        if (services.Length > 0)
        {
            string shown = (await system.RunAsync(new("systemctl", ["show", "--property=Id,Names,CanStart,RefuseManualStart", "--", .. services.Select(service => service.Value)]), token).ConfigureAwait(false)).Output;
            var allowed = ServiceChecks.Blocks(shown).Where(about => about["CanStart"] == "yes" && about["RefuseManualStart"] == "no" && !about["Names"].Split(' ').Any(Never.Contains)).Select(about => about["Id"]).ToHashSet(StringComparer.Ordinal);
            services = [.. services.Where(service => allowed.Contains(service.Value))];
        }
        return services.Length == 0 ? Evidence.Good($"No service that KillerBench can restart has failed.") : Evidence.Fixable($"Failed: {List(services.Select(service => service.Label))}.", services);
    }

    private static async Task<PrimitiveResult> ProofAsync(ILinuxSystem system, string service, CancellationToken token)
    {
        string? restarts = null;
        for (int look = 0, stayed = 0; look < MostLooks; look++)
        {
            var now = ServiceChecks.Blocks((await system.RunAsync(new("systemctl", "show", "--property=ActiveState,SubState,Result,NRestarts,Job,Type", "--", service), token).ConfigureAwait(false)).Output).FirstOrDefault() ?? throw new FormatException("systemctl show.");
            // Until the queued start has run, everything else is still from before.
            if (now["SubState"] == "auto-restart") return Again();
            if (now["Job"].Length == 0)
            {
                switch (now["ActiveState"])
                {
                    case "failed": return Again();
                    case "inactive": return now["Type"] == "oneshot" ? Evidence.Good($"{Exact(service)} ran and ended without an error.") : Evidence.Bad($"{Exact(service)} ended again right away, without an error.");
                    case "active":
                        restarts ??= now["NRestarts"];
                        if (restarts != now["NRestarts"]) return Evidence.Bad($"{Exact(service)} started, and then it restarted itself.");
                        if (stayed++ == LooksToStay) return Evidence.Good($"{Exact(service)} is running.");
                        break;
                }
            }
            await system.WaitAsync(Pause, token).ConfigureAwait(false);

            PrimitiveResult Again() => Evidence.Bad($"{Exact(service)} failed again: {Exact(now["Result"])}.", $"See why with: {Exact("systemctl status " + ShellText.Quote(service))}");
        }
        return Evidence.Bad($"{Exact(service)} is still starting.", $"Look at it again later with: {Exact("systemctl status " + ShellText.Quote(service))}");
    }
}
