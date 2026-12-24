using System.Text.Json;
using System.Text.Json.Serialization;

namespace KillerBench.Engine.Linux;

/// <summary>The few things the helper can be asked for. The first four only look.</summary>
public enum HelperTask { Deeper, Records, Review, Preview, Repair, Close }

/// <summary>A request that the helper doesn't carry out. The message is shown to the person. What only a program with a mistake in it gets to hear is an Exact, and stays English.</summary>
public sealed class HelperRefusedException(Phrase message) : Exception(message);

/// <summary>
/// One request to the program that runs as root. It takes names from KillerBench's own lists and nothing else: there is no field
/// for a command, a file or a folder. Whoever sends it may be a hostile program, so everything unexpected is refused.
/// </summary>
public sealed record HelperRequest(string Version, HelperTask Task)
{
    public const int MostBytes = 16_384;
    private const int MostCharacters = 256;

    /// <summary>For a deeper look: the checks that need root for their full answer.</summary>
    public IReadOnlyList<string>? Checks { get; init; }
    /// <summary>For a repair: its name, what it was given, and the fingerprint of the finding that the person confirmed.</summary>
    public string? Repair { get; init; }
    public Dictionary<string, string>? Options { get; init; }
    public string? Confirmed { get; init; }
    /// <summary>For a review: the record, and for closing it also the fingerprint of what the person saw in it.</summary>
    public string? Record { get; init; }
    public string? Fingerprint { get; init; }

    /// <summary>The window and the helper come in one package, so they have to be the same version.</summary>
    public static string CurrentVersion { get; } = typeof(HelperRequest).Assembly.GetName().Version?.ToString(3) ?? "unknown";

    /// <summary>The permission that a task needs: "look" or "repair".</summary>
    public static string ModeOf(HelperTask task) => task is HelperTask.Repair or HelperTask.Close ? "repair" : "look";

    /// <summary>Reads a request that came in with one of the two permissions.</summary>
    public static HelperRequest Read(string mode, byte[] text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length is 0 or > MostBytes) throw Mistake("The request is empty or too long.");
        HelperRequest request;
        try { request = JsonSerializer.Deserialize(text, HelperJson.Default.HelperRequest) ?? throw Mistake("The request is empty."); }
        catch (JsonException) { throw Mistake("The request has a form that the helper doesn't know."); }
        request.Check(mode);
        return request;
    }

    public byte[] Write() => JsonSerializer.SerializeToUtf8Bytes(this, HelperJson.Default.HelperRequest);

    private void Check(string mode)
    {
        if (Version != CurrentVersion) throw new HelperRefusedException($"The window and the helper are not the same version. Close KillerBench and open the installed one from the menu.");
        if (!Enum.IsDefined(Task)) throw Mistake("The helper doesn't know this task.");
        if (ModeOf(Task) != mode) throw Mistake("The permission that was given isn't the one for this task.");
        Only(Checks is not null, HelperTask.Deeper);
        Only(Repair is not null || Options is not null, HelperTask.Preview, HelperTask.Repair);
        Only(Confirmed is not null, HelperTask.Repair);
        Only(Record is not null, HelperTask.Review, HelperTask.Close);
        Only(Fingerprint is not null, HelperTask.Close);
        switch (Task)
        {
            case HelperTask.Deeper:
                if (Checks is not { Count: > 0 } names || names.Distinct(StringComparer.Ordinal).Count() != names.Count || !names.All(DeeperLook.Needs)) throw Mistake("The helper only runs checks that need it.");
                break;
            case HelperTask.Preview or HelperTask.Repair:
                if (Repair is null || LinuxRepairs.Find(Repair) is not { } repair) throw Mistake("There is no repair with this name.");
                if (repair.Personal) throw Mistake("This repair belongs to the person who asks and not to root.");
                if (Task == HelperTask.Preview && repair.RootLooks == TestedSystems.None) throw Mistake("This repair can be looked at without root.");
                if (Task == HelperTask.Repair && !IsFingerprint(Confirmed)) throw Mistake("Nobody confirmed this repair.");
                // Null can come in here although the type says otherwise.
                if (Options?.Any(option => option.Value is null || option.Key.Length > MostCharacters || option.Value.Length > MostCharacters || (option.Key + option.Value).Any(char.IsControl)) == true) throw Mistake("An option has a value that the helper doesn't take.");
                break;
            case HelperTask.Review or HelperTask.Close:
                if (!IsFingerprint(Record) || Task == HelperTask.Close && !IsFingerprint(Fingerprint)) throw Mistake("That isn't the name of a repair record.");
                break;
        }
    }

    private void Only(bool given, params ReadOnlySpan<HelperTask> tasks)
    {
        if (given && !tasks.Contains(Task)) throw Mistake("The request holds something that doesn't belong to this task.");
    }

    // KillerBench never sends such a request, so only somebody who tries something reads this.
    private static HelperRefusedException Mistake(string why) => new(Exact(why));

    private static bool IsFingerprint(string? text) => text is { Length: 64 } && text.All(char.IsAsciiHexDigitUpper);
}

// Strict on purpose: no unknown field, no field twice, nothing missing, nothing deep.
[JsonSourceGenerationOptions(UseStringEnumConverter = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, AllowDuplicateProperties = false,
    RespectRequiredConstructorParameters = true, RespectNullableAnnotations = true, MaxDepth = 8, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(HelperRequest))]
[JsonSerializable(typeof(HelperReply))]
[JsonSerializable(typeof(string[]))]
internal sealed partial class HelperJson : JsonSerializerContext;
