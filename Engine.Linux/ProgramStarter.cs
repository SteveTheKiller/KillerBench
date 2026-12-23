using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace KillerBench.Engine.Linux;

/// <summary>
/// Starts other programs on Linux: from the system's own folders only, never through a shell, in English, with nothing of the
/// caller's environment that could change what they do. A program that only reads is ended when it takes too long. A program
/// that changes something, such as a package manager, is never ended.
/// </summary>
internal sealed class ProgramStarter(IReadOnlyList<string> folders)
{
    internal static readonly string[] SystemFolders = ["/usr/bin", "/usr/sbin", "/bin", "/sbin"];
    private const int MostCharacters = 8_000_000;
    // What a tool needs to find the person's own settings and session. Everything else stays out.
    private static readonly string[] Kept = ["HOME", "USER", "LOGNAME", "XDG_RUNTIME_DIR", "DBUS_SESSION_BUS_ADDRESS"];

    public string? Find(string tool)
    {
        if (tool.Contains('/')) throw new ArgumentException("A tool is named without a folder.", nameof(tool));
        return folders.Select(folder => folder + "/" + tool).FirstOrDefault(File.Exists);
    }

    public async Task<ToolText> RunAsync(ToolCall call, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(call);
        token.ThrowIfCancellationRequested();
        string path = Find(call.Tool) ?? throw IncompleteException.Missing(call.Tool);
        string? own = call.LeavesNothing ? Directory.CreateTempSubdirectory("killerbench-").FullName : null;
        Process process;
        try { process = Start(path, call, own); }
        catch { Forget(own); throw; }
        process.StandardInput.Close();
        var output = ReadAsync(process.StandardOutput);
        var error = ReadAsync(process.StandardError);
        // Reading goes on after a time limit. A program that is left running must not get stuck on a full pipe.
        var end = EndAsync();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(call.Limit);
        try { await end.WaitAsync(limit.Token).ConfigureAwait(false); }
        catch (OperationCanceledException)
        {
            if (!call.Changes) Stop(process);
            token.ThrowIfCancellationRequested();
            throw new IncompleteException(call.Changes ? call.Tool + " is still working. It was left running, because ending it could do damage."
                : FormattableString.Invariant($"{call.Tool} didn't answer within {call.Limit.TotalSeconds:0.#} seconds."));
        }
        var (text, whole) = await output.ConfigureAwait(false);
        var (said, saidWhole) = await error.ConfigureAwait(false);
        if (!whole || !saidWhole) throw new IncompleteException(call.Tool + " answered more than KillerBench reads.");
        return call.Accept(new(await end.ConfigureAwait(false), text, said));

        async Task<int> EndAsync()
        {
            using (process)
            {
                await Task.WhenAll(output, error).ConfigureAwait(false);
                await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
                Forget(own);
                return process.ExitCode;
            }
        }
    }

    private static void Forget(string? folder)
    {
        if (folder is null) return;
        try { Directory.Delete(folder, recursive: true); }
        // It lies in the system's folder for temporary files, which is cleaned anyway.
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
    }

    private static Process Start(string path, ToolCall call, string? own)
    {
        var start = new ProcessStartInfo(path) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = "/" };
        foreach (string argument in call.Arguments) start.ArgumentList.Add(argument);
        start.Environment.Clear();
        foreach (string name in Kept)
            if (Environment.GetEnvironmentVariable(name) is { Length: > 0 } value) start.Environment[name] = value;
        start.Environment["PATH"] = string.Join(':', SystemFolders);
        start.Environment["LC_ALL"] = "C.UTF-8";
        start.Environment["TERM"] = "dumb";
        if (own is not null)
            foreach (string kind in new[] { "CACHE", "STATE", "DATA" }) start.Environment["XDG_" + kind + "_HOME"] = own + "/" + kind.ToLowerInvariant();
        try { return Process.Start(start) ?? throw new IncompleteException(call.Tool + " didn't start."); }
        catch (Win32Exception error) { throw new IncompleteException(call.Tool + " didn't start: " + error.Message); }
    }

    private static void Stop(Process process)
    {
        try { process.Kill(entireProcessTree: true); }
        // It ended by itself in the same moment, or it belongs to root and can't be ended from here.
        catch (Exception error) when (error is InvalidOperationException or Win32Exception or AggregateException) { }
    }

    private static async Task<(string Text, bool Whole)> ReadAsync(StreamReader reader)
    {
        var text = new StringBuilder();
        char[] buffer = new char[8192];
        bool whole = true;
        int count;
        while ((count = await reader.ReadAsync(buffer.AsMemory()).ConfigureAwait(false)) > 0)
        {
            int keep = Math.Min(count, MostCharacters - text.Length);
            text.Append(buffer, 0, keep);
            whole &= keep == count;
        }
        return (text.ToString(), whole);
    }
}
