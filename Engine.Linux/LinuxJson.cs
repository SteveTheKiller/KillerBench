using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KillerBench.Engine.Linux;

/// <summary>The results as JSON, in the same style as the Windows command line. A native build has no reflection, so each type is declared.</summary>
public static class LinuxJson
{
    // For reading by programs and people, never inside a web page, so umlauts and quotes stay as they are.
    private static readonly LinuxJsonContext Context = new(new(LinuxJsonContext.Default.Options) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

    public static string Write(ScanResult result) => JsonSerializer.Serialize(result, Context.ScanResult);
}

[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ScanResult))]
internal sealed partial class LinuxJsonContext : JsonSerializerContext;
