using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace KillerBench.Engine.Windows.Validation;

/// <summary>Reads exact shared implementation images from a host's embedded publication copies or from disk.</summary>
public static class SharedImplementationImages
{
    public const string ResourcePrefix = "KillerBench.SharedImplementation.";

    /// <summary>A bundled host has no program files on disk, so it carries copies of them. Either source has to be the
    /// image that is loaded, or it isn't used.</summary>
    public static Stream Open(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        string file = assembly.GetName().Name + ".dll", path = Path.Combine(AppContext.BaseDirectory, file);
        return Exact(Assembly.GetEntryAssembly()?.GetManifestResourceStream(ResourcePrefix + file), assembly)
            ?? Exact(File.Exists(path) ? File.OpenRead(path) : null, assembly)
            ?? throw new InvalidDataException("The host has no exact image of a loaded shared implementation: " + assembly.GetName().Name);
    }

    private static Stream? Exact(Stream? stream, Assembly assembly)
    {
        if (stream is null) return null;
        bool exact = false;
        try
        {
            using var image = new PEReader(stream, PEStreamOptions.LeaveOpen);
            MetadataReader metadata = image.GetMetadataReader();
            var definition = metadata.GetAssemblyDefinition();
            exact = metadata.GetString(definition.Name) == assembly.GetName().Name && definition.Version == assembly.GetName().Version &&
                metadata.GetGuid(metadata.GetModuleDefinition().Mvid) == assembly.ManifestModule.ModuleVersionId;
            stream.Position = 0;
            return exact ? stream : null;
        }
        finally { if (!exact) stream.Dispose(); }
    }
}
