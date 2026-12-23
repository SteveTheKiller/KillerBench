using KillerBench.Engine.Infrastructure;

namespace KillerBench.Engine.Linux;

/// <summary>One repair: what it is for, what it does, and the systems on which it was tried.</summary>
public sealed record LinuxRepair(string Id, string Check, string Title, string Effects, TestedSystems Systems)
{
    /// <summary>How a person takes it back. Null when there is nothing to take back.</summary>
    public string? Undo { get; init; }
    public RecipeRisk Risk { get; init; } = RecipeRisk.Reversible;
    /// <summary>True for a repair that needs nothing of the computer around a container.</summary>
    public bool InContainers { get; init; }
    /// <summary>The engine's name for the change, and for the look that proves it.</summary>
    public required string Action { get; init; }
    public required string Proof { get; init; }
    /// <summary>What a proven result means, written as it stands behind "Verified:".</summary>
    public required string Scope { get; init; }
}

/// <summary>
/// All repairs. They stay apart from the checks, so a scan can't repair anything. Which ones a system gets is decided here and
/// nowhere else: the window asks to show them, and the helper asks again as root.
/// </summary>
public static class LinuxRepairs
{
    public static IReadOnlyList<LinuxRepair> All { get; } = [ClockRepair.TurnOn];

    public static LinuxRepair? Find(string id) => All.FirstOrDefault(repair => repair.Id == id);

    /// <summary>The repair for what a check found here. Null when there is none, or when it was never tried on this system.</summary>
    public static LinuxRepair? For(string check, ILinuxSystem system) => All.FirstOrDefault(repair => repair.Check == check && IsOffered(repair, system));

    public static bool IsOffered(LinuxRepair repair, ILinuxSystem system)
    {
        ArgumentNullException.ThrowIfNull(repair);
        try { return (repair.Systems & LinuxHost.Tested(system)) != 0 && (repair.InContainers || LinuxHost.Kind(system) == HostKind.Computer); }
        // A system that doesn't say what it is gets no repairs.
        catch (Exception error) when (IncompleteException.Explain(error) is not null) { return false; }
    }

    public static PrimitiveLibrary Library(ILinuxSystem system)
    {
        var library = new PrimitiveLibrary("linux");
        foreach (var check in LinuxChecks.All) library.AddProbe(new LinuxProbe(check, system));
        library.AddProbe(new LinuxProbe(ClockRepair.Answered, system));
        return library.AddAction(new LinuxAction(ClockRepair.Switch, RecipeRisk.Reversible, system, _ => new("timedatectl", "--no-ask-password", "set-ntp", "true")));
    }

    /// <summary>The repairs as recipes. Where one isn't offered, its recipe can only look.</summary>
    public static RecipePack Pack(ILinuxSystem system)
    {
        var none = new Dictionary<string, string>();
        return new(RecipePack.CurrentSchemaVersion, "linux.repairs", 1, "linux", "Linux repairs", [.. All.Select(repair =>
        {
            bool offered = IsOffered(repair, system);
            var check = LinuxChecks.Find(repair.Check) ?? throw new InvalidOperationException("There is no check named " + repair.Check + ".");
            return new RecipeDefinition(repair.Id, 1, repair.Title, check.Area, repair.Scope, new(check.Id, none, LinuxCheck.Expect(repairable: offered ? ProbeVerdict.Repairable : ProbeVerdict.Attention)))
            {
                Action = offered ? new ActionSpec(repair.Action, none) { Effects = repair.Effects } : null,
                Verify = new(repair.Proof, none, LinuxCheck.Expect()),
                Risk = offered ? repair.Risk : RecipeRisk.ReadOnly,
                RequiresElevation = offered
            };
        })]);
    }
}

/// <summary>Runs one tool that changes something, once, and reports what is certain about it: not started, finished, failed or still working.</summary>
internal sealed class LinuxAction(string name, RecipeRisk risk, ILinuxSystem system, Func<IReadOnlyDictionary<string, string>, ToolCall> call) : IActionPrimitive
{
    public string Name => name;
    public IReadOnlyList<PrimitiveParameter> Parameters { get; init; } = [];
    public RecipeRisk Risk => risk;
    public bool RequiresElevation => true;

    public async Task<ActionResult> ExecuteAsync(IReadOnlyDictionary<string, string> parameters, TimeSpan timeout, IProgress<string>? progress, CancellationToken token)
    {
        if (token.IsCancellationRequested) throw new ToolStartCanceledException(token);
        // Every exit code is looked at here, because a tool that failed may still have changed something.
        var change = call(parameters);
        change = change with { Changes = true, Expected = [], Limit = timeout, TakesLong = () => progress?.Report(change.Tool + " takes longer than usual. KillerBench waits for it, because stopping it could do damage.") };
        try
        {
            var answer = await system.RunAsync(change, token).ConfigureAwait(false);
            return new(true, answer.ExitCode == 0, answer.Output, answer.ExitCode == 0 ? null : change.Failure(answer));
        }
        catch (IncompleteException error) when (!error.Started) { throw new ToolNotStartedException(error.Message, error); }
        catch (IncompleteException error) { return new(true, false, "", error.Message); }
    }
}
