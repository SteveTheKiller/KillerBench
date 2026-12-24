using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace KillerBench.Engine.Linux;

/// <summary>
/// Starts other programs on Linux: from the system's own folders only, never through a shell, in English, with nothing of the
/// caller's environment that could change what they do. A program that only reads is ended when it takes too long. A program
/// that changes something, such as a package manager, is never ended, and Ctrl+C in the terminal doesn't reach it.
/// </summary>
internal sealed class ProgramStarter(IReadOnlyList<string> folders)
{
    internal static readonly string[] SystemFolders = ["/usr/bin", "/usr/sbin", "/bin", "/sbin"];
    private const int MostCharacters = 8_000_000;
    private static readonly TimeSpan Afterwards = TimeSpan.FromSeconds(5);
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
        Heard output = new(process.StandardOutput), error = new(process.StandardError);
        // Reading goes on after a time limit, so that no program gets stuck on a full pipe.
        var end = EndAsync();
        if (call.Changes)
        {
            if (await Task.WhenAny(end, Task.Delay(call.Limit, CancellationToken.None)).ConfigureAwait(false) != end) call.TakesLong?.Invoke();
            return call.Accept(new(await end.ConfigureAwait(false), output.Text, error.Text));
        }
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(call.Limit);
        try { await end.WaitAsync(limit.Token).ConfigureAwait(false); }
        catch (OperationCanceledException)
        {
            Stop(process);
            token.ThrowIfCancellationRequested();
            throw new IncompleteException($"{Exact(call.Tool)} didn't answer within {Say.Seconds(call.Limit.TotalSeconds)}.");
        }
        if (!output.Whole || !error.Whole) throw new IncompleteException($"{Exact(call.Tool)} answered more than KillerBench reads.");
        return call.Accept(new(await end.ConfigureAwait(false), output.Text, error.Text));

        async Task<int> EndAsync()
        {
            using (process)
            {
                var heard = Task.WhenAll(output.End, error.End);
                // Something that a repair has started, such as a service, can hold the pipe for good.
                if (!call.Changes) await heard.ConfigureAwait(false);
                await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
                if (call.Changes) await Task.WhenAny(heard, Task.Delay(Afterwards, CancellationToken.None)).ConfigureAwait(false);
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

    private Process Start(string path, ToolCall call, string? own)
    {
        var start = new ProcessStartInfo(path) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = "/" };
        foreach (string argument in call.Arguments) start.ArgumentList.Add(argument);
        // A session of its own keeps the keys and the end of the terminal away from it.
        if (call.Changes && Find("setsid") is { } session)
        {
            start.FileName = session;
            start.ArgumentList.Insert(0, "--wait");
            start.ArgumentList.Insert(1, path);
        }
        start.Environment.Clear();
        foreach (string name in Kept)
            if (Environment.GetEnvironmentVariable(name) is { Length: > 0 } value) start.Environment[name] = value;
        start.Environment["PATH"] = string.Join(':', SystemFolders);
        start.Environment["LC_ALL"] = "C.UTF-8";
        start.Environment["TERM"] = "dumb";
        foreach (var (name, value) in call.Settings ?? new Dictionary<string, string>()) start.Environment[name] = value;
        if (own is not null)
            foreach (string kind in new[] { "CACHE", "STATE", "DATA" }) start.Environment["XDG_" + kind + "_HOME"] = own + "/" + kind.ToLowerInvariant();
        try { return Process.Start(start) ?? throw IncompleteException.NotStarted($"{Exact(call.Tool)} didn't start."); }
        catch (Win32Exception error) { throw IncompleteException.NotStarted($"{Exact(call.Tool)} didn't start: {Exact(error.Message)}"); }
    }

    private static void Stop(Process process)
    {
        try { process.Kill(entireProcessTree: true); }
        // It ended by itself in the same moment, or it belongs to root and can't be ended from here.
        catch (Exception error) when (error is InvalidOperationException or Win32Exception or AggregateException) { }
    }

    /// <summary>What a program has said so far.</summary>
    private sealed class Heard
    {
        private readonly StringBuilder text = new();

        public Heard(StreamReader reader) => End = ReadAsync(reader);

        public Task End { get; }
        public bool Whole { get; private set; } = true;
        public string Text { get { lock (text) return text.ToString(); } }

        private async Task ReadAsync(StreamReader reader)
        {
            char[] buffer = new char[8192];
            int count;
            while ((count = await reader.ReadAsync(buffer.AsMemory()).ConfigureAwait(false)) > 0)
            {
                lock (text)
                {
                    int keep = Math.Min(count, MostCharacters - text.Length);
                    text.Append(buffer, 0, keep);
                    Whole &= keep == count;
                }
            }
        }
    }
}
