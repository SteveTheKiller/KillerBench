using System.IO;
using System.Text.Json;
using KillerBench.Cli;

/// <summary>The Windows command line and the lists of device makers that come with KillerBench.</summary>
internal static class HardwareListCommandChecks
{
    internal static async Task RunAsync()
    {
        await Says(0, "Xerox Corporation", "mac-vendor", "00:00:01:22:33:44");
        await Says(0, "Intel Corporation", "pci-vendor", @"PCI\VEN_8086&DEV_1533");
        await Says(0, "Logitech, Inc.", "usb-vendor", @"USB\VID_046D&PID_C52B");
        await Says(3, "No matching PCI vendor", "pci-vendor", @"PCI\VEN_0009&DEV_0001");
        await Says(0, "Redistributions in binary form", "knowledge-info");
        await Says(0, "Microsoft", "bluetooth-company", "6");
        await Fails(2, "Usage: bluetooth-company [PACK_PATH] DECIMAL_OR_0xHEX_ID", "bluetooth-company");
        await Says(0, "Intel Corporation", "uefi-vendor", "acpi", "INTC");
        await Fails(2, "Usage: uefi-vendor [PACK_PATH] PNP|ACPI VENDOR_ID", "uefi-vendor", "acpi");
        await Fails(2, "Usage: mac-vendor [PACK_PATH] MAC_ADDRESS", "mac-vendor");

        // A pack that is named is the only one asked, also when it doesn't know the number.
        string pack = Path.Combine(Path.GetTempPath(), "kb-list-" + Guid.NewGuid().ToString("N") + ".json");
        await File.WriteAllTextAsync(pack, """{"SchemaVersion":1,"Id":"my-makers","Revision":7,"PublishedOn":"2026-12-02","License":"Test","Entries":[{"Context":"pci-vendor","Code":"VEN_8086","Title":"My own Chips","Explanation":"An assignment.","SourceUrl":"https://example.com/list","VerifiedOn":"2026-12-01","AppliesTo":"Tests"}]}""");
        try
        {
            await Says(0, "My own Chips", "pci-vendor", pack, @"PCI\VEN_8086&DEV_1533");
            await Says(3, "my-makers", "mac-vendor", pack, "00:00:01:22:33:44");
        }
        finally { File.Delete(pack); }
        Console.WriteLine("PASS: the Windows command line names device makers from the lists that come with it, and from a pack that is named instead.");
    }

    private static async Task Says(int wanted, string part, params string[] arguments)
    {
        var (code, text, error) = await RunAsync(arguments);
        using var json = JsonDocument.Parse(text.Length == 0 ? "{}" : text);
        if (code != wanted || error.Length != 0 || !text.Contains(part, StringComparison.Ordinal)) throw new Exception(string.Join(' ', arguments) + " should end with " + wanted + " and say " + part + ". It ended with " + code + ":\n" + text + error);
    }

    private static async Task Fails(int wanted, string part, params string[] arguments)
    {
        var (code, text, error) = await RunAsync(arguments);
        if (code != wanted || text.Length != 0 || !error.Contains(part, StringComparison.Ordinal)) throw new Exception(string.Join(' ', arguments) + " should fail with " + wanted + " and say " + part + ". It ended with " + code + ":\n" + text + error);
    }

    private static async Task<(int Code, string Text, string Error)> RunAsync(string[] arguments)
    {
        var (output, error) = (Console.Out, Console.Error);
        using StringWriter text = new(), wrong = new();
        try
        {
            Console.SetOut(text);
            Console.SetError(wrong);
            return (await CommandEngine.RunAsync(arguments), text.ToString(), wrong.ToString());
        }
        finally { Console.SetOut(output); Console.SetError(error); }
    }
}
