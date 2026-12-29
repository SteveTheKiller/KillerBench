using System.Text;
using KillerBench.Engine;

internal sealed record PciIdsImport(KnowledgePack Pack, byte[] Source);

internal static class PciIdsImporter
{
    internal static async Task<PciIdsImport> BuildAsync(string path, long revision, DateOnly publishedOn,
        string license, CancellationToken token)
    {
        if (revision < 1 || publishedOn == default || string.IsNullOrWhiteSpace(license) || license.Length > 2000 || license.Any(char.IsControl))
            throw new ArgumentException("PCI ID import metadata is incomplete or unsupported.");
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        if (stream.Length is 0 or > 32_000_000) throw new InvalidDataException("PCI ID source exceeds the supported size limit.");
        var bytes = new byte[(int)stream.Length];
        await stream.ReadExactlyAsync(bytes, token);
        string text;
        try { text = new UTF8Encoding(false, true).GetString(bytes); }
        catch (DecoderFallbackException error) { throw new InvalidDataException("PCI ID source is not valid UTF-8.", error); }

        var pack = HardwareLists.Parse(HardwareList.Pci, text, revision, publishedOn, license, token);
        KnowledgeCatalog.Read(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(pack), token);
        return new(pack, bytes);
    }
}
