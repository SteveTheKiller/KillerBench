using System.Text.Json.Serialization;
using KillerBench.Engine.Core.Symptoms;

namespace KillerBench.Engine.Core.Recipes;

// A native build has no reflection for JSON, so every type that is written or read is declared here. The three sets stay
// apart because each file format has its own rules. Property names and their order are part of the saved text.

/// <summary>The text behind the fingerprint that names a pending record.</summary>
internal sealed record RecipeKeyText(string RecipeId, string Machine)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Target { get; init; }
}

/// <summary>The text behind the fingerprint of one resolved action.</summary>
internal sealed record RecipeTargetText(string Primitive, KeyValuePair<string, string>[] Parameters);

/// <summary>A pending record: the repair was started and nothing has confirmed its result.</summary>
internal sealed record PreparedRecipeRecord(int Schema, RecipeOperationIdentity Identity, DateTimeOffset PreparedUtc);

/// <summary>A pending record whose repair succeeded and waits for a restart.</summary>
internal sealed record RestartRecipeRecord(int Schema, RecipeOperationIdentity Identity, DateTimeOffset PreparedUtc,
    string? RestartRequiredBootIdentity, IReadOnlyDictionary<string, string> RecoveryParameters);

[JsonSerializable(typeof(RecipeKeyText))]
[JsonSerializable(typeof(RecipeTargetText))]
[JsonSerializable(typeof(PreparedRecipeRecord))]
[JsonSerializable(typeof(RestartRecipeRecord))]
[JsonSerializable(typeof(Dictionary<string, string>))]
internal sealed partial class RecipeRecordJson : JsonSerializerContext;

[JsonSourceGenerationOptions(UseStringEnumConverter = true)]
[JsonSerializable(typeof(RecipeJournalEntry))]
internal sealed partial class RecipeJournalJson : JsonSerializerContext;

/// <summary>For writing only. Read through this, a pack would lose the default of every value it leaves out.</summary>
[JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata, WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, UseStringEnumConverter = true)]
[JsonSerializable(typeof(RecipePack))]
[JsonSerializable(typeof(SymptomCatalog))]
internal sealed partial class PackJson : JsonSerializerContext;
