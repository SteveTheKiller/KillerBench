using System.IO;
using System.Text.Json;

/// <summary>Who made a device, by its number, on the Linux command line: the same commands, data files and JSON as on Windows.</summary>
internal static class LinuxMakerChecks
{
    internal static async Task RunAsync(string scratch)
    {
        string pack = Path.Combine(scratch, "kb-makers-" + Guid.NewGuid().ToString("N") + ".json");
        static string Entry(string context, string code, string title) =>
            $$"""{"Context":"{{context}}","Code":"{{code}}","Title":"{{title}}","Explanation":"An assignment.","SourceUrl":"https://example.com/list","VerifiedOn":"2026-12-01","AppliesTo":"Tests"}""";
        await File.WriteAllTextAsync(pack, """{"SchemaVersion":1,"Id":"test-makers","Revision":7,"PublishedOn":"2026-12-02","License":"Test","Entries":[""" + string.Join(",",
            Entry("mac-vendor", "001122", "Example Networks"), Entry("pci-vendor", "VEN_8086", "Example Chips"), Entry("pci-device", "VEN_8086&DEV_1533", "Example Gigabit"),
            Entry("usb-vendor", "VID_046D", "Example Mice"), Entry("acpi-vendor", "EXMP", "Example Boards"), Entry("bluetooth-company", "0x0006", "Example Radio")) + "]}");
        try
        {
            await Says(0, ["mac-vendor", pack, "00:11:22:33:44:55"], "Example Networks", "https://example.com/list", "test-makers");
            // The numbers as Windows writes them, and as lspci and lsusb show them.
            await Says(0, ["pci-vendor", pack, @"PCI\VEN_8086&DEV_1533"], "Example Chips", "Example Gigabit");
            await Says(0, ["pci-vendor", pack, "8086:1533"], "Example Chips", "Example Gigabit");
            await Says(0, ["usb-vendor", pack, "046d:c52b"], "Example Mice");
            await Says(0, ["uefi-vendor", pack, "acpi", "exmp"], "Example Boards");
            await Says(0, ["bluetooth-company", pack, "6"], "Example Radio");

            // A number that isn't in the file is no answer, and a made-up address has no maker.
            await Says(3, ["mac-vendor", pack, "AA-BB-CC-00-11-22"], "randomized");
            await Says(3, ["pci-vendor", pack, "ffff:0001"], "No matching");

            // As JSON it is what the Windows command line writes.
            var (code, text, _) = await LinuxCommandChecks.RunAsync(new RecordedLinux(), "pci-vendor", pack, "8086:1533", "--json");
            using var json = JsonDocument.Parse(text);
            LinuxSample.Require(code == 0 && json.RootElement.GetProperty("packId").GetString() == "test-makers" && json.RootElement.GetProperty("revision").GetInt64() == 7 && json.RootElement.GetProperty("vendorCode").GetString() == "VEN_8086" &&
                json.RootElement.GetProperty("vendor").GetProperty("title").GetString() == "Example Chips" && json.RootElement.GetProperty("vendor").GetProperty("driver").ValueKind == JsonValueKind.Null, "The JSON of the Windows command line: " + text);
            (_, text, _) = await LinuxCommandChecks.RunAsync(new RecordedLinux(), "uefi-vendor", pack, "acpi", "EXMP", "--json");
            using var uefi = JsonDocument.Parse(text);
            LinuxSample.Require(uefi.RootElement.GetProperty("registry").GetString() == "Acpi", "The registry has its name: " + text);

            // Without a file, the lists that come with KillerBench answer. A file that is named is the only one asked.
            await Says(0, ["mac-vendor", "00:00:01:22:33:44"], "Xerox Corporation", "wireshark.org");
            await Says(0, ["pci-vendor", "8086:1533"], "Intel Corporation", "pci-ids.ucw.cz");
            await Says(0, ["usb-vendor", "046d:c52b"], "Logitech", "usb-ids.gowdy.us");
            await Says(3, ["mac-vendor", pack, "00:00:01:22:33:44"], "No matching");
            await Says(0, ["knowledge-info"], "PCI", "USB", "MAC", "Martin Mare", "Redistributions in binary form");
            await Says(0, ["bluetooth-company", "6"], "Microsoft", "bluetooth-numbers-database");
            await Says(0, ["uefi-vendor", "pnp", "DEL"], "Dell Inc.", "systemd");

            await Fails(2, "mac-vendor");
            await Fails(1, "mac-vendor", pack);
            await Fails(2, "uefi-vendor", pack, "usb", "EXMP");
            await Fails(1, "mac-vendor", pack, "00:11");
            await Fails(1, "mac-vendor", pack + ".gone", "00:11:22:33:44:55");
            await File.WriteAllTextAsync(pack, "{}");
            await Fails(1, "mac-vendor", pack, "00:11:22:33:44:55");
        }
        finally { File.Delete(pack); }
        Console.WriteLine("PASS: the Linux command line looks up who made a device by its number, with the data files and the JSON of the Windows one.");
    }

    private static async Task Says(int wanted, string[] arguments, params string[] parts)
    {
        var (code, text, error) = await LinuxCommandChecks.RunAsync(new RecordedLinux(), arguments);
        LinuxSample.Require(code == wanted && error.Length == 0 && parts.All(part => text.Contains(part, StringComparison.Ordinal)), string.Join(' ', arguments) + " should end with " + wanted + " and say " + string.Join(", ", parts) + ". It ended with " + code + ":\n" + text + error);
    }

    private static async Task Fails(int wanted, params string[] arguments)
    {
        var (code, text, error) = await LinuxCommandChecks.RunAsync(new RecordedLinux(), arguments);
        LinuxSample.Require(code == wanted && text.Length == 0 && error.Length > 0 && !error.Contains("(Parameter", StringComparison.Ordinal), string.Join(' ', arguments) + " should fail with " + wanted + ". It ended with " + code + ":\n" + text + error);
    }
}
