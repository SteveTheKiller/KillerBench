using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using KillerBench.Engine.Core.Symptoms;

namespace KillerBench.Engine.Linux;

/// <summary>The results as JSON, in the same style as the Windows command line. A native build has no reflection, so each type is declared.</summary>
public static class LinuxJson
{
    // For reading by programs and people, never inside a web page, so umlauts and quotes stay as they are.
    private static readonly LinuxJsonContext Context = new(new(LinuxJsonContext.Default.Options) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

    public static string Write(ScanResult result) => JsonSerializer.Serialize(result, Context.ScanResult);
    public static string Write(GoalReport report) => JsonSerializer.Serialize(report, Context.GoalReport);
}

[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ScanResult))]
[JsonSerializable(typeof(GoalReport))]
internal sealed partial class LinuxJsonContext : JsonSerializerContext;
