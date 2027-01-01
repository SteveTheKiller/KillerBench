using System.Text.RegularExpressions;
using KillerBench.Engine.Infrastructure;

namespace KillerBench.Engine.Linux;

/// <summary>What a repair needs a person to pick, such as one service. The option is its name in a request and on the command line.</summary>
public sealed record RepairChoice(string Option, string Description, string Pattern);

/// <summary>
/// The three parts of a repair. Look says whether it can do something here and lists what there is to pick. A person and root
/// must get the same list from it, so it asks only for what both can see. Change is one tool call. When it can't be put together,
/// nothing was changed. Proof looks whether it worked. The text is what was picked, and empty when there is nothing to pick.
/// </summary>
public sealed record RepairSteps(Func<ILinuxSystem, CancellationToken, Task<PrimitiveResult>> Look, Func<ILinuxSystem, string, CancellationToken, Task<ToolCall>> Change,
    Func<ILinuxSystem, string, CancellationToken, Task<PrimitiveResult>> Proof)
{
    /// <summary>For a change that needs no further look at the computer.</summary>
    public RepairSteps(Func<ILinuxSystem, CancellationToken, Task<PrimitiveResult>> look, Func<ILinuxSystem, string, ToolCall> change, Func<ILinuxSystem, string, CancellationToken, Task<PrimitiveResult>> proof)
        : this(look, (system, picked, _) => Task.FromResult(change(system, picked)), proof) { }

    /// <summary>A closer look at what was picked. It lists everything that will change, so that a person confirms exactly that. Without it, what was picked says it all.</summary>
    public Func<ILinuxSystem, string, CancellationToken, Task<PrimitiveResult>>? LookAt { get; init; }
}

/// <summary>One repair: the check it belongs to, what it does, what a proven result means (as it stands behind "Verified:"), and the systems on which it was tried.</summary>
public sealed record LinuxRepair(string Id, string Check, string Title, string Effects, string Scope, TestedSystems Systems, RepairSteps Steps)
{
    public RepairChoice? Choice { get; init; }
    /// <summary>The command that takes it back, for what was picked. Asked before the repair. Null when there is no way back or none is needed.</summary>
    public Func<ILinuxSystem, string, string?>? Undo { get; init; }
    /// <summary>What a person types to do the same, for what was picked. Null where the look names the command itself, and for what needs no password, because that works from every copy.</summary>
    public Func<ILinuxSystem, string, string>? ByHand { get; init; }
    public RecipeRisk Risk { get; init; } = RecipeRisk.Reversible;
    /// <summary>True where the page says that it can't be undone, because the effects don't.</summary>
    public bool NoWayBack { get; init; }
    /// <summary>True for a repair that needs nothing of the computer around a container.</summary>
    public bool InContainers { get; init; }
    /// <summary>True for what belongs to the person. It needs no password, and root can't do it for them.</summary>
    public bool Personal { get; init; }
    /// <summary>The systems on which only root sees what this is about. The helper then looks first, and a scan believes its check, because a second look would take too long or a password.</summary>
    public TestedSystems RootLooks { get; init; }
    /// <summary>True for what does damage when the power goes in the middle. It doesn't start on a nearly empty battery.</summary>
    public bool NeedsPower { get; init; }
    /// <summary>How long the proof may take, together with everything that waits in it.</summary>
    public TimeSpan Patience { get; init; } = TimeSpan.FromMinutes(5);
}

/// <summary>
/// All repairs. They stay apart from the checks, so a scan can't repair anything. Which ones a system gets is decided here and
/// nowhere else: the window asks to show them, and the helper asks again as root.
/// </summary>
public static class LinuxRepairs
{
    private const string Target = "target";

    public static IReadOnlyList<LinuxRepair> All { get; } = [ServiceRepairs.Restart, .. NetworkRepairs.All, ClockRepair.TurnOn, .. DeviceRepairs.All, SignInRepair.MoveAside, .. SpaceRepairs.All, .. PackageRepairs.All, ReinstallRepair.Again, .. StartupRepairs.All];

    public static LinuxRepair? Find(string id) => All.FirstOrDefault(repair => repair.Id == id);

    public static bool IsOffered(LinuxRepair repair, ILinuxSystem system)
    {
        ArgumentNullException.ThrowIfNull(repair);
        ArgumentNullException.ThrowIfNull(system);
        if (repair.Personal && system.IsRoot) return false;
        try { return (repair.Systems & LinuxHost.Tested(system)) != 0 && (repair.InContainers || LinuxHost.Kind(system) == HostKind.Computer); }
        // A system that doesn't say what it is gets no repairs.
        catch (Exception error) when (IncompleteException.Explain(error) is not null) { return false; }
    }

    /// <summary>The sentence with the command that does the same. Null as long as something has to be picked for it, and where none is known.</summary>
    internal static Phrase? Yourself(LinuxRepair repair, ILinuxSystem system, IReadOnlyDictionary<string, string> options)
    {
        string? picked = repair.Choice is { } choice ? options.GetValueOrDefault(choice.Option) : "";
        return picked is not null && repair.ByHand?.Invoke(system, picked) is { } command ? ByCommand(command) : null;
    }

    internal static Phrase ByCommand(string command) => $"Or do it yourself with: {Exact(command)}";

    /// <summary>True when only root can look what this repair would do here. Ask it only about a repair that is offered.</summary>
    internal static bool OnlyRootLooks(LinuxRepair repair, ILinuxSystem system) => (repair.RootLooks & LinuxHost.Tested(system)) != 0;

    /// <summary>The names of the repairs that can do something about what this check found. A repair that can't tell isn't offered.</summary>
    internal static async Task<IReadOnlyList<string>> FittingAsync(string check, ILinuxSystem system, CancellationToken token)
    {
        var fitting = new List<string>();
        foreach (var repair in All.Where(repair => repair.Check == check && IsOffered(repair, system)))
        {
            try { if (OnlyRootLooks(repair, system) || await repair.Steps.Look(system, token).ConfigureAwait(false) is { Complete: true, Value: Evidence.Repairable }) fitting.Add(repair.Id); }
            catch (Exception error) when (IncompleteException.Explain(error) is not null) { }
        }
        return fitting;
    }

    public static PrimitiveLibrary Library(ILinuxSystem system)
    {
        var library = new PrimitiveLibrary("linux");
        foreach (var repair in All)
        {
            PrimitiveParameter[] picked = repair.Choice is { } choice ? [new(Target, true, choice.Description)] : [];
            library.AddProbe(new RepairProbe(repair.Id + ".look", [.. picked.Select(parameter => parameter with { Required = false })], (target, token) => LookAsync(repair, system, target, token)));
            library.AddProbe(new RepairProbe(repair.Id + ".proof", picked, (target, token) => repair.Steps.Proof(system, target ?? "", token)));
            library.AddAction(new LinuxAction(repair, picked, system));
        }
        return library;
    }

    /// <summary>The repairs as recipes. Where one isn't offered, its recipe can only look.</summary>
    public static RecipePack Pack(ILinuxSystem system) => new(RecipePack.CurrentSchemaVersion, "linux.repairs", 1, "linux", "Linux repairs", [.. All.Select(repair => Recipe(repair, IsOffered(repair, system)))]);

    private static RecipeDefinition Recipe(LinuxRepair repair, bool offered)
    {
        var none = new Dictionary<string, string>();
        var picked = repair.Choice is { } choice ? new Dictionary<string, string> { [Target] = "${" + choice.Option + "}" } : none;
        var expect = LinuxCheck.Expect(repairable: offered ? ProbeVerdict.Repairable : ProbeVerdict.Attention);
        string area = LinuxChecks.Find(repair.Check)?.Area ?? throw new InvalidOperationException("There is no check named " + repair.Check + ".");
        return new(repair.Id, 1, repair.Title, area, repair.Scope, new(repair.Id + ".look", picked, expect))
        {
            Options = repair.Choice is { } pick ? [new(pick.Option, pick.Description) { Pattern = pick.Pattern, ChooseFrom = new(repair.Id + ".look", none, expect) }] : [],
            Action = offered ? new ActionSpec(repair.Id + ".change", picked) { Effects = repair.Effects } : null,
            TargetParameter = offered && repair.Choice is not null ? Target : null,
            Verify = new(repair.Id + ".proof", picked, LinuxCheck.Expect()),
            Risk = offered ? repair.Risk : RecipeRisk.ReadOnly,
            RequiresElevation = offered && !repair.Personal,
            RequiresExplicitOptions = repair.Choice is not null,
            InspectionTimeout = repair.Patience
        };
    }

    // With something picked, only that counts. What else is on the list, or has come onto it since, changes nothing about it.
    private static async Task<PrimitiveResult> LookAsync(LinuxRepair repair, ILinuxSystem system, string? target, CancellationToken token)
    {
        if (target is not null && repair.Steps.LookAt is { } closer) return await closer(system, target, token).ConfigureAwait(false);
        var found = await repair.Steps.Look(system, token).ConfigureAwait(false);
        // A name that a request can't carry isn't shown either.
        if (repair.Choice is { } choice && found is { Complete: true, Value: Evidence.Repairable, Choices: { } listed })
        {
            ProbeChoice[] possible = [.. listed.Where(item => Regex.IsMatch(item.Value, "^(?:" + choice.Pattern + @")\z"))];
            found = possible.Length > 0 ? found with { Choices = possible } : Evidence.Bad(Phrase.From(found.Detail ?? ""));
        }
        if (target is null || found is not { Complete: true, Value: Evidence.Repairable }) return found;
        return found.Choices?.FirstOrDefault(item => item.Value == target) is { } item ? found with { Choices = [item], Detail = item.Detail is { } more ? (Phrase)$"{Phrase.From(item.Label)}: {Phrase.From(more)}" : item.Label }
            : Evidence.Bad($"'{Exact(target)}' isn't on the list of what can be repaired here.");
    }
}

/// <summary>One look of a repair as the recipe engine sees it.</summary>
internal sealed class RepairProbe(string name, IReadOnlyList<PrimitiveParameter> parameters, Func<string?, CancellationToken, Task<PrimitiveResult>> look) : IProbePrimitive
{
    public string Name => name;
    public IReadOnlyList<PrimitiveParameter> Parameters => parameters;

    public async Task<PrimitiveResult> ObserveAsync(IReadOnlyDictionary<string, string> parameters, TimeSpan timeout, CancellationToken token)
    {
        try { return await look(parameters.GetValueOrDefault("target"), token).ConfigureAwait(false); }
        catch (Exception error) when (IncompleteException.Explain(error) is { } why) { return PrimitiveResult.Unavailable(why); }
    }
}

/// <summary>Runs one tool that changes something, once, waits for its end, and reports what is certain about it: not started, finished or failed.</summary>
internal sealed class LinuxAction(LinuxRepair repair, IReadOnlyList<PrimitiveParameter> parameters, ILinuxSystem system) : IActionPrimitive
{
    public string Name => repair.Id + ".change";
    public IReadOnlyList<PrimitiveParameter> Parameters => parameters;
    public RecipeRisk Risk => repair.Risk;
    public bool RequiresElevation => !repair.Personal;

    public async Task<ActionResult> ExecuteAsync(IReadOnlyDictionary<string, string> parameters, TimeSpan timeout, IProgress<string>? progress, CancellationToken token)
    {
        if (token.IsCancellationRequested) throw new ToolStartCanceledException(token);
        if (repair.NeedsPower && Battery.NearlyEmpty(system) is { } empty) throw new ToolNotStartedException(empty);
        ToolCall change;
        try { change = await repair.Steps.Change(system, parameters.GetValueOrDefault("target", ""), token).ConfigureAwait(false); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw new ToolStartCanceledException(token); }
        catch (Exception error) when (IncompleteException.Explain(error) is { } why) { throw new ToolNotStartedException(why, error); }
        // Every exit code is looked at here, because a tool that failed may still have changed something.
        change = change with { Changes = true, Expected = [], Limit = timeout, TakesLong = () => progress?.Report((Phrase)$"{Exact(change.Tool)} takes longer than usual. KillerBench waits for it, because stopping it could do damage.") };
        try
        {
            var answer = await system.RunAsync(change, token).ConfigureAwait(false);
            bool worked = change.Works.Contains(answer.ExitCode);
            if (!worked && change.Untouched?.Invoke(answer) == true) throw new ToolNotStartedException(change.Failure(answer));
            return new(true, worked, answer.Output, worked ? null : change.Failure(answer)) { Repeatable = change.Repeatable };
        }
        catch (IncompleteException error) when (!error.Started) { throw new ToolNotStartedException(error.Message, error); }
        catch (IncompleteException error) { return new(true, false, "", error.Message); }
    }
}
