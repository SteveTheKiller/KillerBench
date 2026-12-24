using System.Text.Json.Serialization;

namespace KillerFamily.Compat;

/// <summary>Every type the window saves as JSON. Native builds can't work these out at run time.</summary>
[JsonSerializable(typeof(Dictionary<string, string>))]
internal sealed partial class SavedTypes : JsonSerializerContext;
