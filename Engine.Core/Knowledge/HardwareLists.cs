using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace KillerBench.Engine.Knowledge;

/// <summary>A list of device makers that comes with KillerBench.</summary>
public enum HardwareList { Pci, Usb, Mac, Uefi, Bluetooth }

/// <summary>What the lists know about a number: who made the device and what it is called, or null for what they don't know.</summary>
public sealed record HardwareAnswer(string Number, string? Maker, string? Device, string Detail, string SourceUrl, DateOnly? ListDate);

/// <summary>
/// The lists of device makers that come with KillerBench. They lie as text in Knowledge/Hardware, go into this library as one zip, and are read only when
/// somebody asks. build/refresh-hardware-lists.ps1 replaces them. The knowledge builder makes its packs from the same text with <see cref="Parse"/>.
/// </summary>
public static class HardwareLists
{
    private sealed record Form(string File, string PackId, string Name, string SourceUrl, string License, string VendorPrefix, string DevicePrefix, string Device);

    private static Form Of(HardwareList list) => list switch
    {
        HardwareList.Pci => new("pci.ids", "pci-hardware-vendors", "PCI", "https://pci-ids.ucw.cz/", "BSD-3-Clause, copyright Martin Mares and Albert Pool", "VEN_", "&DEV_", "device"),
        HardwareList.Usb => new("usb.ids", "usb-hardware-vendors", "USB", "https://usb-ids.gowdy.us/", "BSD-3-Clause, copyright Stephen J. Gowdy", "VID_", "&PID_", "product"),
        HardwareList.Mac => new("mac-vendors.txt", "ieee-mac-vendors", "MAC", "https://www.wireshark.org/download/automated/data/manuf", "GPL-2.0-or-later, from the Wireshark manufacturer database", "", "", ""),
        HardwareList.Uefi => new("uefi-vendors.hwdb", "uefi-pnp-acpi-vendors", "UEFI", "https://github.com/systemd/systemd/blob/main/hwdb.d/20-acpi-vendor.hwdb", "LGPL-2.1-or-later, from the systemd hardware database", "", "", ""),
        HardwareList.Bluetooth => new("bluetooth-companies.txt", "bluetooth-company-identifiers", "Bluetooth", "https://github.com/nordicsemi/bluetooth-numbers-database", "BSD-3-Clause, copyright Nordic Semiconductor ASA", "", "", ""),
        _ => throw new ArgumentOutOfRangeException(nameof(list))
    };

    /// <summary>The list a lookup command reads when no pack is named.</summary>
    public static KnowledgeCatalog ForCommand(string command, CancellationToken token = default) => command switch
    {
        "pci-vendor" => Load(HardwareList.Pci, token),
        "usb-vendor" => Load(HardwareList.Usb, token),
        "mac-vendor" => Load(HardwareList.Mac, token),
        "bluetooth-company" => Load(HardwareList.Bluetooth, token),
        "uefi-vendor" => Load(HardwareList.Uefi, token),
        _ => throw new ArgumentOutOfRangeException(nameof(command))
    };

    /// <summary>Who made a device, from what a person can copy out of Device Manager: a PCI or USB hardware ID, or a MAC address. Null for anything else.</summary>
    /// <exception cref="ArgumentException">It begins like a hardware ID, but isn't a whole one.</exception>
    public static HardwareAnswer? Find(string text, CancellationToken token = default)
    {
        if (!IsNumber(text)) return null;
        text = text.Trim();
        if (text.StartsWith(@"PCI\", StringComparison.OrdinalIgnoreCase))
        {
            string id = PciHardwareLookup.Normalize(text);
            var found = PciHardwareLookup.Find(Load(HardwareList.Pci, token), id);
            return Answer(HardwareList.Pci, id, found.Detail, found.Vendor, found.Device);
        }
        if (text.StartsWith(@"USB\", StringComparison.OrdinalIgnoreCase))
        {
            string id = UsbHardwareLookup.Normalize(text);
            var found = UsbHardwareLookup.Find(Load(HardwareList.Usb, token), id);
            return Answer(HardwareList.Usb, id, found.Detail, found.Vendor, found.Product);
        }
        var block = MacVendorLookup.Find(Load(HardwareList.Mac, token), text);
        return Answer(HardwareList.Mac, block.Address, block.Detail, block.Match, null);
    }

    /// <summary>True for a MAC address and for what begins like a PCI or USB hardware ID. It reads no list.</summary>
    public static bool IsNumber(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        text = text.Trim();
        if (text.StartsWith(@"PCI\", StringComparison.OrdinalIgnoreCase) || text.StartsWith(@"USB\", StringComparison.OrdinalIgnoreCase)) return true;
        try { return MacVendorLookup.Normalize(text).Length > 0; }
        catch (ArgumentException) { return false; }
    }

    private static HardwareAnswer Answer(HardwareList list, string number, string detail, KnowledgeEntry? maker, KnowledgeEntry? device) =>
        new(number, maker?.Title, device?.Title, detail, Of(list).SourceUrl, (maker ?? device)?.VerifiedOn);

    /// <summary>A list as it ships.</summary>
    public static KnowledgeCatalog Load(HardwareList list, CancellationToken token = default)
    {
        using var zip = Open();
        using var text = zip.GetEntry(Of(list).File)!.Open();
        return Read(list, text, token);
    }

    /// <summary>Which lists there are, how old they are and where they come from, with their notices, for a person to read.</summary>
    public static string Describe(CancellationToken token = default)
    {
        var lines = Enum.GetValues<HardwareList>().Select(list =>
        {
            var catalog = Load(list, token);
            return Of(list).Name + ": " + catalog.Count.ToString(CultureInfo.InvariantCulture) + " entries, " + catalog.PublishedOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ", " + Of(list).SourceUrl;
        });
        return string.Join(Environment.NewLine, lines) + Environment.NewLine + Environment.NewLine + Notices.ReplaceLineEndings().TrimEnd();
    }

    /// <summary>The copyright and license notices of the lists.</summary>
    public static string Notices
    {
        get
        {
            using var zip = Open();
            using var text = new StreamReader(zip.GetEntry("NOTICE.txt")!.Open(), Encoding.UTF8);
            return text.ReadToEnd();
        }
    }

    /// <summary>Reads a list whose head says in a line like "# Date: 2026-02-12" how old it is.</summary>
    public static KnowledgeCatalog Read(HardwareList list, Stream utf8, CancellationToken token = default)
    {
        using var reader = new StreamReader(utf8, new UTF8Encoding(false, true));
        string text;
        try { text = reader.ReadToEnd(); }
        catch (DecoderFallbackException error) { throw new InvalidDataException("The " + list + " list is not valid UTF-8.", error); }
        var date = DateOf(text) ?? throw new InvalidDataException("The " + list + " list doesn't say how old it is.");
        return KnowledgeCatalog.From(Parse(list, text, date.Year * 10_000L + date.Month * 100 + date.Day, date, Of(list).License, token), token);
    }

    /// <summary>Makes a pack from the text of a list.</summary>
    public static KnowledgePack Parse(HardwareList list, string text, long revision, DateOnly publishedOn, string license, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        var form = Of(list);
        var entries = new List<KnowledgeEntry>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        string? vendorCode = null, vendorName = null;
        foreach (string raw in text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
        {
            token.ThrowIfCancellationRequested();
            if (raw.Length == 0 || raw[0] == '#') continue;
            if (list == HardwareList.Mac) { Block(raw); continue; }
            if (list == HardwareList.Uefi) { Record(raw); continue; }
            if (list == HardwareList.Bluetooth) { Company(raw); continue; }
            // Behind the makers come the classes of devices, and two tabs stand before a part of a device.
            if (raw.StartsWith("C ", StringComparison.Ordinal)) break;
            if (raw.StartsWith("\t\t", StringComparison.Ordinal)) continue;
            bool device = raw[0] == '\t';
            string line = device ? raw[1..] : raw;
            if (line.Length < 6 || line[4] is not (' ' or '\t')) throw Wrong("contains an unsupported record");
            string code = line[..4].ToUpperInvariant();
            string title = line[5..].Trim();
            if (code.All(Uri.IsHexDigit) && title.All(letter => letter == '?'))
            {
                // Nobody knows this one. Without its maker, a device says nothing either.
                if (!device) (vendorCode, vendorName) = (code, null);
                continue;
            }
            if (!code.All(Uri.IsHexDigit) || !ValidTitle(title)) throw Wrong("contains an invalid code or title");
            string kind = form.Name.ToLowerInvariant();
            if (!device)
            {
                (vendorCode, vendorName) = (code, title);
                Add(kind + "-vendor", form.VendorPrefix + code, title, form.Name + " vendor assignment from the reviewed " + form.File + " snapshot.", form.Name + " vendor IDs");
            }
            else
            {
                if (vendorCode is null) throw Wrong("has a device before its vendor");
                if (vendorName is null) continue;
                Add(kind + "-device", form.VendorPrefix + vendorCode + form.DevicePrefix + code, title,
                    form.Name + " " + form.Device + " assignment under " + vendorName + " in the reviewed " + form.File + " snapshot.", form.Name + " " + form.Device + " IDs");
            }
        }
        if (entries.Count is 0 or > 100_000) throw Wrong("has an unsupported number of entries");
        return new(1, form.PackId, revision, publishedOn, license,
            [.. entries.OrderBy(entry => entry.Context, StringComparer.Ordinal).ThenBy(entry => entry.Code, StringComparer.Ordinal)]);

        // A block of addresses: its first 6, 7 or 9 digits, a tab and the maker.
        void Block(string raw)
        {
            int tab = raw.IndexOf('\t', StringComparison.Ordinal);
            if (tab is not (6 or 7 or 9) || !raw.AsSpan(0, tab).ToString().All(Uri.IsHexDigit)) throw Wrong("contains an unsupported record");
            string title = raw[(tab + 1)..].Trim();
            if (!ValidTitle(title)) throw Wrong("contains an invalid code or title");
            Add("mac-vendor", raw[..tab].ToUpperInvariant(), title, "MAC address block from the Wireshark manufacturer database.", "MAC address blocks");
        }

        // "0x0006", a tab and the company.
        void Company(string raw)
        {
            if (raw.Length < 8 || !raw.StartsWith("0x", StringComparison.Ordinal) || raw[6] != '\t' || !raw[2..6].All(Uri.IsHexDigit)) throw Wrong("contains an unsupported record");
            string title = raw[7..].Trim();
            if (!ValidTitle(title)) throw Wrong("contains an invalid code or title");
            Add("bluetooth-company", "0x" + raw[2..6].ToUpperInvariant(), title, "Bluetooth company identifier from the bluetooth-numbers-database.", "Bluetooth company identifiers");
        }

        // Two lines: "acpi:DEL*:", and under it " ID_VENDOR_FROM_DATABASE=Dell Inc."
        void Record(string raw)
        {
            const string Head = "acpi:", Name = " ID_VENDOR_FROM_DATABASE=";
            // A few records leave out the last colon.
            string id = raw.TrimEnd(':');
            if (id.StartsWith(Head, StringComparison.Ordinal) && id.EndsWith('*')) { vendorCode = id[Head.Length..^1]; return; }
            if (vendorCode is null || !raw.StartsWith(Name, StringComparison.Ordinal)) throw Wrong("contains an unsupported record");
            string title = raw[Name.Length..].Trim();
            if (!ValidTitle(title)) throw Wrong("contains an invalid code or title");
            string code = vendorCode;
            // Three letters are a PNP ID, and four letters or digits an ACPI ID. Everything else is a pattern of systemd's own.
            string context = code.Length == 3 && code.All(char.IsAsciiLetterUpper) ? "pnp-vendor" : code.Length == 4 && code.All(letter => char.IsAsciiLetterUpper(letter) || char.IsAsciiDigit(letter)) ? "acpi-vendor" : "";
            if (context.Length == 0) return;
            // The later name of the same ID counts, as in systemd.
            if (keys.Remove(context + "\0" + code)) entries.RemoveAll(entry => entry.Context == context && entry.Code == code);
            Add(context, code, title, "UEFI vendor ID from the systemd hardware database.", context == "pnp-vendor" ? "PNP vendor IDs" : "ACPI vendor IDs");
        }

        void Add(string context, string code, string title, string explanation, string appliesTo)
        {
            if (!keys.Add(context + "\0" + code)) throw Wrong("contains a duplicate contextual identity");
            entries.Add(new(context, code, title, explanation, form.SourceUrl, publishedOn, appliesTo));
        }

        InvalidDataException Wrong(string what) => new(form.Name + " ID source " + what + ".");
    }

    private static ZipArchive Open() => new(typeof(HardwareLists).Assembly.GetManifestResourceStream("HardwareLists")!);

    private static DateOnly? DateOf(string text)
    {
        foreach (var raw in text.AsSpan().EnumerateLines())
        {
            if (raw.IsEmpty || raw[0] != '#') return null;
            var line = raw.TrimStart("# \t");
            if (!line.StartsWith("Date:", StringComparison.Ordinal)) continue;
            line = line["Date:".Length..].Trim();
            return line.Length >= 10 && DateOnly.TryParseExact(line[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
        }
        return null;
    }

    private static bool ValidTitle(string value) => value.Length is > 0 and <= 512 && !value.Any(char.IsControl) && value.Any(char.IsLetterOrDigit);
}
