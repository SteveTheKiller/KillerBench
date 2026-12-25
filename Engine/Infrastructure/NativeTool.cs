using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace KillerBench.Engine.Infrastructure;

public sealed record ToolResult(int ExitCode, string Output, string Error, bool Truncated)
{
    public bool TimedOut { get; init; }
}
internal static class NativeTool
{
    private static readonly AsyncLocal<bool> AssumedElevated = new();

    /// <summary>Checks only: treat this flow as elevated so the elevated child environment can be observed unelevated.</summary>
    internal static IDisposable AssumeElevatedForChecks()
    {
        bool previous = AssumedElevated.Value;
        AssumedElevated.Value = true;
        return new Restore(() => AssumedElevated.Value = previous);
    }

    private sealed class Restore(Action undo) : IDisposable
    {
        public void Dispose() => undo();
    }

    private static bool Elevated() => AssumedElevated.Value || OperatingSystem.IsWindows() && WindowsState.IsAdministrator();

    private static bool IsPowerShell(string path) =>
        Path.GetFileName(path) is { } name && (name.Equals("powershell.exe", StringComparison.OrdinalIgnoreCase) || name.Equals("pwsh.exe", StringComparison.OrdinalIgnoreCase));

    internal static async Task<ToolResult> RunAsync(string name, string[] arguments, bool unicode = false,
        IProgress<string>? progress = null, CancellationToken token = default) =>
        await RunCoreAsync(name, arguments, unicode, progress, null, token: token).ConfigureAwait(false);

    internal static async Task<ToolResult> RunWithInputAsync(string name, string[] arguments, string standardInput,
        bool unicode = false, IProgress<string>? progress = null, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(standardInput);
        return await RunCoreAsync(name, arguments, unicode, progress, standardInput, token: token).ConfigureAwait(false);
    }

    private static async Task<ToolResult> RunCoreAsync(string name, string[] arguments, bool unicode,
        IProgress<string>? progress, string? standardInput, CancellationToken token)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("This action requires Windows.");
        string path = name.Equals("winget.exe", StringComparison.OrdinalIgnoreCase)
            ? await WinGetExecutableResolver.ResolveAsync(token).ConfigureAwait(false) : ResolvePath(name);
        return await RunExecutableAsync(path, arguments, unicode, progress, standardInput, token).ConfigureAwait(false);
    }

    /// <summary>
    /// What to start a program with and how to read its answer, on a computer whose consoles have this code page. A hidden console gets the code page
    /// of its country, such as 850 in Germany, and .NET would read it with the one that windows have, so "Müller" came back broken. PowerShell can say
    /// every name when it is told to write UTF-8. WinGet does that by itself. Windows' own tools write in the console's code page.
    /// </summary>
    internal static (string[] Arguments, Encoding Text) Speech(string path, string[] arguments, uint console)
    {
        int script = IsPowerShell(path) ? Array.FindIndex(arguments, argument => argument.Equals("-Command", StringComparison.OrdinalIgnoreCase)) + 1 : 0;
        if (script > 0 && script < arguments.Length)
            return ([.. arguments[..script], "try{[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)}catch{};" + arguments[script], .. arguments[(script + 1)..]], Utf8);
        bool winget = Path.GetFileName(path).Equals("winget.exe", StringComparison.OrdinalIgnoreCase);
        return (arguments, winget ? Utf8 : CodePagesEncodingProvider.Instance.GetEncoding((int)console) ?? Utf8);
    }

    private static readonly UTF8Encoding Utf8 = new(false);

    [DllImport("kernel32.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint GetOEMCP();

    internal static async Task<ToolResult> RunExecutableAsync(string path, string[] arguments, bool unicode = false,
        IProgress<string>? progress = null, string? standardInput = null, CancellationToken token = default, Action? beforeStart = null)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("This action requires Windows.");
        var (said, text) = Speech(path, arguments, GetOEMCP());
        if (unicode) text = Encoding.Unicode;
        var start = new ProcessStartInfo(path)
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            RedirectStandardInput = standardInput is not null, StandardOutputEncoding = text, StandardErrorEncoding = text };
        foreach (string argument in said) start.ArgumentList.Add(argument);
        if (IsPowerShell(path) && Elevated())
        {
            // An elevated PowerShell child must not read the user's module folders or variables; a module
            // planted in Documents would otherwise win autoload and run as administrator.
            KillerBench.Services.ElevatedStart.CleanEnvironment(start);
            start.WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.System);
        }
        if (token.IsCancellationRequested) throw new ToolStartCanceledException(token);
        beforeStart?.Invoke();
        Process started;
        try { started = Process.Start(start) ?? throw new ToolNotStartedException("The native executable did not start."); }
        catch (Exception startupError) when (startupError is System.ComponentModel.Win32Exception or IOException or UnauthorizedAccessException or InvalidOperationException)
        { throw new ToolNotStartedException("The native executable did not start.", startupError); }
        using var process = started;
        using var stop = token.Register(() => { try { if (!process.HasExited) process.Kill(true); } catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { } });
        // The readers start before stdin is written, so a child that fills its output pipe while
        // still reading a large input cannot deadlock against this writer.
        var output = ReadAsync(process.StandardOutput);
        var error = ReadAsync(process.StandardError);
        if (standardInput is not null)
        {
            // A child that exits without reading all of its input breaks the pipe; its exit code and
            // output still say what happened, so the write failure is not the result.
            try
            {
                await process.StandardInput.WriteAsync(standardInput.AsMemory(), token).ConfigureAwait(false);
                process.StandardInput.Close();
            }
            catch (IOException) { }
        }
        await Task.WhenAll(output, error).ConfigureAwait(false);
        await process.WaitForExitAsync(token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        return new(process.ExitCode, output.Result.Text, error.Result.Text, output.Result.Truncated || error.Result.Truncated);

        async Task<(string Text, bool Truncated)> ReadAsync(StreamReader reader)
        {
            var text = new StringBuilder();
            char[] buffer = new char[4096];
            bool truncated = false;
            int count;
            while ((count = await reader.ReadAsync(buffer.AsMemory(), token).ConfigureAwait(false)) != 0)
            {
                int keep = Math.Min(count, 250_000 - text.Length);
                text.Append(buffer, 0, keep);
                truncated |= keep != count;
                progress?.Report(new string(buffer, 0, Math.Min(count, 500)).Trim('\0', '\r', '\n', '\uFEFF'));
            }
            return (text.ToString().TrimStart('\uFEFF'), truncated);
        }
    }

    private static string ResolvePath(string name) => name.Equals("pwsh.exe", StringComparison.OrdinalIgnoreCase)
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "PowerShell", "7", "pwsh.exe")
        : name.Equals("powershell.exe", StringComparison.OrdinalIgnoreCase)
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), name);
}
