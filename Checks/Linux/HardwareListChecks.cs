using System.IO;
using System.Text;
using KillerBench.Engine;
using KillerBench.Engine.Devices;
using KillerBench.Engine.Knowledge;

/// <summary>The lists of device makers that come with KillerBench. The rules are tested with made-up entries, and the lists that ship with a few numbers
/// that everybody knows.</summary>
internal static class HardwareListChecks
{
    internal static void Run()
    {
        const string pci = "#\tDate:    2026-02-12 03:15:02\n1234  Example Chips\n\t5678  Example Gigabit\n\t\t0001 0002  A board that uses it\nabcd  Example Boards\nC 00  Not a maker\n";
        var cards = Read(HardwareList.Pci, pci);
        var card = PciHardwareLookup.Find(cards, @"PCI\VEN_1234&DEV_5678&SUBSYS_00000001");
        LinuxSample.Require(cards.Count == 3 && card.Vendor?.Title == "Example Chips" && card.Device?.Title == "Example Gigabit" && card.Device.SourceUrl == "https://pci-ids.ucw.cz/", "A card has its maker and its name.");
        LinuxSample.Require(cards.PublishedOn == new DateOnly(2026, 2, 12) && cards.Revision == 20260212 && cards.License.Contains("BSD", StringComparison.Ordinal), "A list says how old it is and under which license it comes.");

        var devices = Read(HardwareList.Usb, "# Date:    2025-12-13 20:34:01\n1234  Example Mice\n\t5678  Example Mouse\n\t\t01  One part of it\n");
        LinuxSample.Require(UsbHardwareLookup.Find(devices, @"USB\VID_1234&PID_5678").Product?.Title == "Example Mouse", "A USB device has its name.");

        // The real list has a maker called ???, whom nobody knows. That one is left out, and the rest is read.
        var unnamed = Read(HardwareList.Usb, "# Date: 2026-02-12\n1111  ???\n\t2222  An adapter\n1234  Example Mice\n");
        LinuxSample.Require(unnamed.Count == 1 && UsbHardwareLookup.Find(unnamed, @"USB\VID_1111&PID_2222") is { Vendor: null, Product: null }, "A maker without a name is no answer.");

        // The smallest block that an address lies in names the maker.
        var adapters = Read(HardwareList.Mac, "# Date: 2026-12-22\r\n001122\tExample Networks\r\n001122334\tExample Small Networks\r\n");
        LinuxSample.Require(MacVendorLookup.Find(adapters, "00:11:22:33:44:55").Match?.Title == "Example Small Networks" && MacVendorLookup.Find(adapters, "00:11:22:99:44:55").Match?.Title == "Example Networks", "An address has its maker.");

        var radios = Read(HardwareList.Bluetooth, "# Date: 2026-11-13\n0x0006\tExample Radio\n0xFFFF\tExample Test ID\n");
        LinuxSample.Require(radios.Count == 2 && BluetoothCompanyLookup.Find(radios, "6").Match?.Title == "Example Radio", "A Bluetooth company has its name.");

        // Screens have three letters and boards four. A pattern is no exact ID, and when an ID comes twice, the later name counts, as in systemd.
        var boards = Read(HardwareList.Uefi, "# Date: 2026-09-16\n\nacpi:EXM*:\n ID_VENDOR_FROM_DATABASE=Old name\n\nacpi:EXM*:\n ID_VENDOR_FROM_DATABASE=Example Screens\n\nacpi:EXMP*\n ID_VENDOR_FROM_DATABASE=Example Boards\n\nacpi:AB@*:\n ID_VENDOR_FROM_DATABASE=A pattern\n");
        LinuxSample.Require(boards.Count == 2 && UefiVendorLookup.Find(boards, UefiVendorRegistry.Pnp, "exm").Match?.Title == "Example Screens" &&
            UefiVendorLookup.Find(boards, UefiVendorRegistry.Acpi, "EXMP").Match?.Title == "Example Boards", "Screens and boards have their makers.");

        foreach (var (list, wrong, why) in new[]
        {
            (HardwareList.Pci, "1234  Example Chips\n", "without a date"), (HardwareList.Pci, "# Date: 2026-02-12\n", "without an entry"),
            (HardwareList.Pci, "# Date: 2026-02-12\n1234  One\n1234  Another\n", "with one number twice"), (HardwareList.Usb, "# Date: 2026-02-12\n\t5678  No maker above it\n", "with a device before its maker"),
            (HardwareList.Mac, "# Date: 2026-02-12\n0011\tToo short\n", "with half a number"), (HardwareList.Mac, "# Date: 2026-02-12\n001122\n", "with a number and no maker")
        })
        {
            bool refused = false;
            try { Read(list, wrong); } catch (InvalidDataException) { refused = true; }
            LinuxSample.Require(refused, "A list " + why + " is refused.");
        }

        // A person pastes what Device Manager shows, and doesn't say which list to ask.
        LinuxSample.Require(HardwareLists.Find(@" PCI\VEN_8086&DEV_1533&SUBSYS_00000001 ") is { Maker: "Intel Corporation", Device: not null } &&
            HardwareLists.Find(@"usb\vid_046d&pid_c52b") is { Maker: "Logitech, Inc." } && HardwareLists.Find("00-00-01-22-33-44") is { Maker: "Xerox Corporation", Device: null } &&
            HardwareLists.Find(@"PCI\VEN_0009&DEV_0001") is { Maker: null } && HardwareLists.Find("43") is null && HardwareLists.Find("no sound") is null, "Each number goes to its own list, and a code is none.");

        // What ships.
        LinuxSample.Require(PciHardwareLookup.Find(HardwareLists.Load(HardwareList.Pci), @"PCI\VEN_8086&DEV_1533") is { Vendor.Title: "Intel Corporation", Device: not null }, "The PCI list knows Intel.");
        LinuxSample.Require(UsbHardwareLookup.Find(HardwareLists.Load(HardwareList.Usb), @"USB\VID_046D&PID_C52B") is { Vendor.Title: "Logitech, Inc.", Product: not null }, "The USB list knows Logitech.");
        LinuxSample.Require(MacVendorLookup.Find(HardwareLists.Load(HardwareList.Mac), "00:00:01:22:33:44").Match?.Title == "Xerox Corporation", "The list for network adapters knows Xerox.");
        LinuxSample.Require(UefiVendorLookup.Find(HardwareLists.Load(HardwareList.Uefi), UefiVendorRegistry.Pnp, "DEL").Match?.Title == "Dell Inc." &&
            UefiVendorLookup.Find(HardwareLists.Load(HardwareList.Uefi), UefiVendorRegistry.Acpi, "INTC").Match?.Title == "Intel Corporation" && HardwareLists.Notices.Contains("systemd", StringComparison.Ordinal), "The UEFI list knows Dell and Intel.");
        LinuxSample.Require(BluetoothCompanyLookup.Find(HardwareLists.Load(HardwareList.Bluetooth), "0x0006").Match?.Title == "Microsoft" && HardwareLists.Notices.Contains("Nordic Semiconductor", StringComparison.Ordinal), "The Bluetooth list knows Microsoft.");
        foreach (var (list, atLeast) in new[] { (HardwareList.Bluetooth, 4_000),(HardwareList.Uefi, 2_500), (HardwareList.Pci, 20_000), (HardwareList.Usb, 20_000), (HardwareList.Mac, 50_000) })
            LinuxSample.Require(HardwareLists.Load(list).Count >= atLeast, "The whole " + list + " list ships.");
        LinuxSample.Require(HardwareLists.Notices.Contains("Redistributions in binary form must reproduce", StringComparison.Ordinal) && HardwareLists.Notices.Contains("Martin Mare", StringComparison.Ordinal) &&
            HardwareLists.Notices.Contains("Stephen J. Gowdy", StringComparison.Ordinal) && HardwareLists.Notices.Contains("Wireshark", StringComparison.Ordinal), "The notices of the lists come with them.");
        Console.WriteLine("PASS: the lists of device makers that come with KillerBench are read, dated and complete, and a damaged one is refused.");
    }

    private static KnowledgeCatalog Read(HardwareList list, string text) => HardwareLists.Read(list, new MemoryStream(Encoding.UTF8.GetBytes(text)));
}
