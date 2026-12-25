using System.Text.Json.Serialization;

namespace KillerBench.Engine.Core.Primitives;

/// <summary>Raw evidence returned by a primitive. Value is the observation the expectation is matched against; Raw is retained verbatim.</summary>
public sealed record PrimitiveResult(bool Complete, string? Value, string Raw, string? Error = null)
{
    public bool TimedOut { get; init; }
    public bool Truncated { get; init; }
    /// <summary>Human-readable explanation of the observation, used when the matched expectation clause has no detail of its own.</summary>
    public string? Detail { get; init; }
    /// <summary>What a list probe found to pick from. Null means that this probe doesn't list anything.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ProbeChoice>? Choices { get; init; }
    /// <summary>How full each disk is. Null means that this probe doesn't measure that.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<DiskRoom>? Disks { get; init; }
    /// <summary>What a person can do about it. Null when there is nothing to say.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Next { get; init; }
    public static PrimitiveResult Unavailable(string error) => new(false, null, "", error);
}

/// <summary>One thing a person can pick: the value a recipe option takes, the name to show, and what is wrong with it.</summary>
public sealed record ProbeChoice(string Value, string Label)
{
    public string? Detail { get; init; }
}

/// <summary>Result of a machine-changing primitive.</summary>
public sealed record ActionResult(bool Dispatched, bool Succeeded, string Raw, string? Error = null)
{
    /// <summary>Small nonsecret observation watermarks used only for operation-specific restart verification.</summary>
    public IReadOnlyDictionary<string, string> RecoveryParameters { get; init; } = new Dictionary<string, string>();
    public bool RestartRequired { get; init; }
    public bool TimedOut { get; init; }
    /// <summary>True when a failed action may have done a part of its work and there is no harm in doing it again.</summary>
    public bool Repeatable { get; init; }
}

/// <summary>Describes one parameter a primitive accepts, for validation before any execution.</summary>
public sealed record PrimitiveParameter(string Name, bool Required, string Description)
{
    /// <summary>Regular expression the value must match. Null accepts any non-empty value.</summary>
    public string? Pattern { get; init; }
}

/// <summary>A read-only observation primitive such as service state, registry value, file presence or a bounded command.</summary>
public interface IProbePrimitive
{
    string Name { get; }
    IReadOnlyList<PrimitiveParameter> Parameters { get; }
    Task<PrimitiveResult> ObserveAsync(IReadOnlyDictionary<string, string> parameters, TimeSpan timeout, CancellationToken token);
}

/// <summary>A machine-changing primitive. Implementations must be bounded, must not retry on their own and must report whether the change was dispatched.</summary>
public interface IActionPrimitive
{
    string Name { get; }
    IReadOnlyList<PrimitiveParameter> Parameters { get; }
    RecipeRisk Risk { get; }
    bool RequiresElevation { get; }
    Task<ActionResult> ExecuteAsync(IReadOnlyDictionary<string, string> parameters, TimeSpan timeout, IProgress<string>? progress, CancellationToken token);
}

/// <summary>The whitelisted primitives one platform provides. Packs may only reference primitives present here.</summary>
public sealed class PrimitiveLibrary
{
    private readonly Dictionary<string, IProbePrimitive> probes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IActionPrimitive> actions = new(StringComparer.Ordinal);

    public PrimitiveLibrary(string platform)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(platform);
        Platform = platform;
    }

    public string Platform { get; }
    /// <summary>The name of what the person restarts, such as Windows. Null when a message just says "the computer".</summary>
    public string? SystemName { get; init; }
    /// <summary>Stable platform boot identity. Null means automatic restart reconciliation is unavailable.</summary>
    public Func<string?>? BootIdentity { get; init; }
    public IReadOnlyCollection<IProbePrimitive> Probes => probes.Values;
    public IReadOnlyCollection<IActionPrimitive> Actions => actions.Values;

    public PrimitiveLibrary AddProbe(IProbePrimitive probe)
    {
        ArgumentNullException.ThrowIfNull(probe);
        ValidateName(probe.Name);
        if (!probes.TryAdd(probe.Name, probe)) throw new ArgumentException("A probe primitive named " + probe.Name + " is already registered.", nameof(probe));
        return this;
    }

    public PrimitiveLibrary AddAction(IActionPrimitive action)
    {
        ArgumentNullException.ThrowIfNull(action);
        ValidateName(action.Name);
        if (!actions.TryAdd(action.Name, action)) throw new ArgumentException("An action primitive named " + action.Name + " is already registered.", nameof(action));
        return this;
    }

    public IProbePrimitive? FindProbe(string name) => probes.GetValueOrDefault(name);
    public IActionPrimitive? FindAction(string name) => actions.GetValueOrDefault(name);

    /// <summary>Primitive names are lower-case dotted identifiers such as service.state.</summary>
    public static bool IsValidName(string name) =>
        !string.IsNullOrEmpty(name) && name.Length <= 64 &&
        name.Split('.').All(part => part.Length > 0 && part.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-'));

    private static void ValidateName(string name)
    {
        if (!IsValidName(name)) throw new ArgumentException("Primitive names are lower-case dotted identifiers.", nameof(name));
    }
}
