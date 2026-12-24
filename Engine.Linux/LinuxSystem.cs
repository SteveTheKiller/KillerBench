using System.Runtime.Versioning;
using System.Text;

namespace KillerBench.Engine.Linux;

/// <summary>The computer this runs on.</summary>
[SupportedOSPlatform("linux")]
public sealed class LinuxSystem : ILinuxSystem
{
    private const int MostBytes = 8_000_000;
    private readonly ProgramStarter starter;

    public LinuxSystem() : this(ProgramStarter.SystemFolders) { }

    /// <summary>For tests: the folders in which tools are looked for.</summary>
    public LinuxSystem(IReadOnlyList<string> toolFolders) => starter = new(toolFolders);

    public bool IsRoot => UserId == 0;
    public uint UserId { get; } = LinuxNative.UserId();
    public string Home { get; } = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile, Environment.SpecialFolderOption.DoNotVerify);
    public DateTimeOffset Now => DateTimeOffset.UtcNow;

    public bool HasTool(string name) => starter.Find(name) is not null;
    public Task<ToolText> RunAsync(ToolCall call, CancellationToken token) => starter.RunAsync(call, token);
    public Task WaitAsync(TimeSpan time, CancellationToken token) => Task.Delay(time, token);

    public string ReadText(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        // The kernel's own files say that they are empty, so the end is found by reading.
        using var content = new MemoryStream();
        byte[] buffer = new byte[16_384];
        int count;
        while ((count = file.Read(buffer)) > 0)
        {
            content.Write(buffer, 0, count);
            if (content.Length > MostBytes) throw new IncompleteException($"{Exact(path)} is larger than KillerBench reads.");
        }
        return Encoding.UTF8.GetString(content.GetBuffer(), 0, (int)content.Length);
    }

    public bool CanRead(string path)
    {
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return false; }
    }

    public bool Exists(string path) => LinuxNative.FactsOf(path) is not null;

    public IReadOnlyList<string> List(string folder)
    {
        try { return [.. Directory.EnumerateFileSystemEntries(folder).Select(path => Path.GetFileName(path)).Order(StringComparer.Ordinal)]; }
        catch (DirectoryNotFoundException) { return []; }
    }

    public FileFacts? Facts(string path) => LinuxNative.FactsOf(path);
    public string? LinkTarget(string path) => new FileInfo(path).LinkTarget;
    public DiskSpace Space(string mountPoint) => LinuxNative.SpaceOf(mountPoint);

    /// <summary>How wide the terminal is that shows the output, and 0 when it goes to a file or another program.</summary>
    public static int OutputColumns() => LinuxNative.ColumnsOf(1);
    /// <summary>The same for the errors.</summary>
    public static int ErrorColumns() => LinuxNative.ColumnsOf(2);
}
