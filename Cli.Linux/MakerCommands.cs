using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using KillerBench.Engine;
using KillerBench.Engine.Devices;
using KillerBench.Engine.Knowledge;

namespace KillerBench.Cli.Linux;

/// <summary>Who made a device, by its number. The commands, the data files and the JSON are those of the Windows command line. Nothing is asked over
/// the network, so the person brings the data file.</summary>
internal static partial class MakerCommands
{
    // Only for programs and people, never inside a web page, so umlauts stay as they are.
    private static readonly MakerJson Json = new(new(MakerJson.Default.Options) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

    /// <returns>What to print and the exit code: 0 when it is known, 3 when it isn't. Null for a command that isn't one of these.</returns>
    internal static async Task<(int Code, string Text)?> RunAsync(string[] arguments, CancellationToken token)
    {
        bool json = arguments is [.., "--json"];
        switch (json ? arguments[..^1] : arguments)
        {
            case ["mac-vendor", var pack, var number]:
            {
                var found = MacVendorLookup.Find(await KnowledgeCatalog.ReadFileAsync(pack, token).ConfigureAwait(false), number);
                return Answer(json ? JsonSerializer.Serialize(found, Json.MacVendorResult) : null, found.PackId, found.Revision, found.Detail, ("Maker", found.Match));
            }
            case ["pci-vendor", var pack, var number]:
            {
                var found = PciHardwareLookup.Find(await KnowledgeCatalog.ReadFileAsync(pack, token).ConfigureAwait(false), ShortForm().Replace(number, @"PCI\VEN_$1&DEV_$2"));
                return Answer(json ? JsonSerializer.Serialize(found, Json.PciHardwareResult) : null, found.PackId, found.Revision, found.Detail, ("Maker", found.Vendor), ("Device", found.Device));
            }
            case ["usb-vendor", var pack, var number]:
            {
                var found = UsbHardwareLookup.Find(await KnowledgeCatalog.ReadFileAsync(pack, token).ConfigureAwait(false), ShortForm().Replace(number, @"USB\VID_$1&PID_$2"));
                return Answer(json ? JsonSerializer.Serialize(found, Json.UsbHardwareResult) : null, found.PackId, found.Revision, found.Detail, ("Maker", found.Vendor), ("Device", found.Product));
            }
            case ["uefi-vendor", var pack, var list, var number]:
            {
                UefiVendorRegistry registry = list.ToUpperInvariant() switch { "PNP" => UefiVendorRegistry.Pnp, "ACPI" => UefiVendorRegistry.Acpi, _ => throw new UsageException("Say PNP or ACPI, and then the number.") };
                var found = UefiVendorLookup.Find(await KnowledgeCatalog.ReadFileAsync(pack, token).ConfigureAwait(false), registry, number);
                return Answer(json ? JsonSerializer.Serialize(found, Json.UefiVendorResult) : null, found.PackId, found.Revision, found.Detail, ("Maker", found.Match));
            }
            case ["bluetooth-company", var pack, var number]:
            {
                var found = BluetoothCompanyLookup.Find(await KnowledgeCatalog.ReadFileAsync(pack, token).ConfigureAwait(false), number);
                return Answer(json ? JsonSerializer.Serialize(found, Json.BluetoothCompanyResult) : null, found.PackId, found.Revision, found.Detail, ("Maker", found.Match));
            }
            default: return null;
        }
    }

    /// <summary>Why nothing could be looked up, in one line. Null for a mistake in KillerBench, which must be seen.</summary>
    internal static string? Explain(Exception error) => error switch
    {
        // .NET puts the name of the parameter behind the sentence.
        ArgumentException { ParamName: { } name } => error.Message.Replace(" (Parameter '" + name + "')", "", StringComparison.Ordinal),
        InvalidDataException or JsonException or IOException or UnauthorizedAccessException or ArgumentException => error.Message,
        _ => null
    };

    private static (int, string) Answer(string? json, string pack, long revision, string detail, params (string What, KnowledgeEntry? Entry)[] found)
    {
        int code = found[0].Entry is null ? 3 : 0;
        if (json is not null) return (code, json);
        var known = found.Where(one => one.Entry is not null).ToArray();
        var lines = known.Select(one => one.What + ": " + one.Entry?.Title).Append(detail).Concat(known.Select(one => "From: " + one.Entry?.SourceUrl).Distinct(StringComparer.Ordinal)).Append("Data file: " + pack + ", revision " + revision);
        return (code, string.Join(Environment.NewLine, lines));
    }

    // As lspci -nn and lsusb show it: 8086:1533
    [GeneratedRegex("^([0-9a-fA-F]{4}):([0-9a-fA-F]{4})$")]
    private static partial Regex ShortForm();
}

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(MacVendorResult))]
[JsonSerializable(typeof(PciHardwareResult))]
[JsonSerializable(typeof(UsbHardwareResult))]
[JsonSerializable(typeof(UefiVendorResult))]
[JsonSerializable(typeof(BluetoothCompanyResult))]
internal sealed partial class MakerJson : JsonSerializerContext;
