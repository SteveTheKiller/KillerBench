using System.Diagnostics;
using System.IO;
using System.Runtime.Versioning;
using KillerBench.Engine.Linux;

/// <summary>The part that talks to a real Linux: starting programs and asking the kernel. Reads only, and its programs are small scripts in the test's own folder.</summary>
internal static class LinuxSystemChecks
{
    internal static async Task RunAsync(string scratch)
    {
        if (!OperatingSystem.IsLinux()) { Console.WriteLine("SKIPPED: starting programs on Linux needs Linux."); return; }
        string tools = Path.Combine(scratch, "tools");
        Directory.CreateDirectory(tools);
        await StarterAsync(tools);
        Kernel(scratch);
        Console.WriteLine("PASS: Linux programs start in English with a clean environment, a slow reader is ended, a slow repair is waited for, and disk space, owners and links come from the kernel.");
    }

    [SupportedOSPlatform("linux")]
    private static async Task StarterAsync(string tools)
    {
        Script("words", "echo \"$LC_ALL|$LANGUAGE|$LD_PRELOAD|$HOME|$1|$(cat)\"; pwd; echo oops >&2; exit 3");
        // Other programs on this computer sleep too, so this one has a time that nobody else picks.
        string nap = "20." + Random.Shared.Next(100_000, 999_999);
        Script("slow", "sleep " + nap + "; echo late > \"$1\"");
        Script("steady", "sleep 1; echo working; sleep 1; echo done > \"$1\"");
        Script("chatty", "yes 0123456789012345678901234567890123456789 | head -c 9000000");
        var system = new LinuxSystem([tools]);

        Environment.SetEnvironmentVariable("LANGUAGE", "de");
        Environment.SetEnvironmentVariable("LD_PRELOAD", "");
        var answer = await system.RunAsync(new("words", "a b;$(id)") { Expected = [3] }, default);
        string[] lines = [.. answer.Lines];
        Same("C.UTF-8|||" + system.Home + "|a b;$(id)|", lines[0]);
        Same("/", lines[1]);
        Same("oops", answer.Error.Trim());

        Script("careless", "echo \"$XDG_STATE_HOME\"; mkdir -p \"$XDG_STATE_HOME/logs\" && echo log > \"$XDG_STATE_HOME/logs/a\"; echo \"$XDG_CACHE_HOME\"");
        string[] own = [.. (await system.RunAsync(new("careless") { LeavesNothing = true }, default)).Lines];
        Require(own.Length == 2 && own.All(folder => folder.StartsWith(Path.GetTempPath(), StringComparison.Ordinal) && !Directory.Exists(folder)), "What a careless tool wrote is gone afterwards: " + string.Join(", ", own));
        Require((await system.RunAsync(new("words", "x") { Expected = [] }, default)).ExitCode == 3, "A tool that counts what it found gives its number.");

        Script("settings", "echo \"$DEBIAN_FRONTEND|$PATH\"");
        Same("noninteractive|/usr/bin:/usr/sbin:/bin:/sbin", (await system.RunAsync(new("settings") { Settings = new Dictionary<string, string> { ["DEBIAN_FRONTEND"] = "noninteractive" } }, default)).Output.Trim());

        Require(!system.HasTool("missing"), "A missing tool isn't there.");
        Require((await WhyAsync(new("missing"))).Contains("isn't installed", StringComparison.Ordinal), "A missing tool is a reason, not an answer.");
        Require((await WhyAsync(new("words", "x"))).Contains("exit code 3", StringComparison.Ordinal), "An unexpected exit code is a reason, not an answer.");
        Require((await WhyAsync(new("chatty"))).Contains("more than", StringComparison.Ordinal), "An answer that was cut off is a reason, not an answer.");

        string late = Path.Combine(tools, "late.txt"), done = Path.Combine(tools, "done.txt");
        var watch = Stopwatch.StartNew();
        var given = WhyAsync(new("slow", late) { Limit = TimeSpan.FromSeconds(1) });
        while (!Naps() && !given.IsCompleted) await Task.Delay(20);
        Require(!given.IsCompleted, "The slow reader has started something.");
        Require((await given).Contains("didn't answer", StringComparison.Ordinal) && watch.Elapsed < TimeSpan.FromSeconds(5), "A slow reader is given up in time.");
        while (Naps() && watch.Elapsed < TimeSpan.FromSeconds(10)) await Task.Delay(20);
        Require(!Naps(), "The slow reader and what it started are ended.");
        // A tool that changes something is waited for. Its time limit only says that it takes long, and canceling comes too late.
        int reports = 0;
        using (var cancel = new CancellationTokenSource(500))
        {
            var steady = await system.RunAsync(new("steady", done) { Limit = TimeSpan.FromMilliseconds(300), Changes = true, TakesLong = () => reports++ }, cancel.Token);
            Require(steady.ExitCode == 0 && steady.Output.Trim() == "working" && File.Exists(done) && reports == 1, "A slow repair is waited for to its end.");
        }
        Require((await system.RunAsync(new("chatty") { Changes = true }, default)).ExitCode == 0, "A repair that says a lot hasn't failed.");
        // What a repair starts can go on for good and keep the pipe open.
        Script("starter", "sleep 25 & echo started");
        watch.Restart();
        Require((await system.RunAsync(new("starter") { Changes = true }, default)).Output.Trim() == "started" && watch.Elapsed < TimeSpan.FromSeconds(15), "A repair has ended when its tool has ended.");
        using (var canceled = new CancellationTokenSource())
        {
            await canceled.CancelAsync();
            bool stopped = false;
            try { await system.RunAsync(new("slow", late) { Changes = true }, canceled.Token); }
            catch (OperationCanceledException) { stopped = true; }
            Require(stopped, "Before its start, a repair can be canceled.");
        }
        // The computer stays awake as long as the lock is held. When the program that holds it is gone, so is the lock.
        string held = Path.Combine(tools, "held.txt");
        Script("inhibit", "echo \"$*\" > \"" + held + "\"; cat > /dev/null; echo released >> \"" + held + "\"");
        watch.Restart();
        using (SleepLock.Take(Path.Combine(tools, "inhibit")))
        {
            while (!(File.Exists(held) && File.ReadAllText(held).Contains("sleep", StringComparison.Ordinal)) && watch.Elapsed < TimeSpan.FromSeconds(10)) await Task.Delay(20);
            await Task.Delay(200);
            Require(File.ReadAllText(held) is { } asked && asked.Contains("shutdown", StringComparison.Ordinal) && asked.Contains("--mode=block", StringComparison.Ordinal) && !asked.Contains("released", StringComparison.Ordinal), "Sleep and shutdown wait for the repair.");
        }
        Require(File.ReadAllText(held).Contains("released", StringComparison.Ordinal), "Afterwards the computer may sleep again.");
        using (SleepLock.Take(Path.Combine(tools, "missing"))) { }
        // Ctrl+C in a terminal goes to every program that was started from it. A repair runs in a session of its own.
        File.CreateSymbolicLink(Path.Combine(tools, "setsid"), "/usr/bin/setsid");
        Script("session", "exec ps -o sid= -p $$");
        string reader = (await system.RunAsync(new("session"), default)).Output.Trim(), repair = (await system.RunAsync(new("session") { Changes = true }, default)).Output.Trim();
        Require(reader.Length > 0 && repair.Length > 0 && reader != repair, "A repair doesn't share the terminal's session: " + reader + " and " + repair);
        Require((await WhyAsync(new("words", "x") { Changes = true })).Contains("exit code 3", StringComparison.Ordinal), "Its exit code comes through.");
        using (var cancel = new CancellationTokenSource(300))
        {
            bool canceled = false;
            try { await system.RunAsync(new("slow", late), cancel.Token); }
            catch (OperationCanceledException) { canceled = true; }
            Require(canceled, "Canceling is not an answer either.");
        }
        Require(!File.Exists(late), "The slow reader never finished.");

        async Task<string> WhyAsync(ToolCall call)
        {
            try { await system.RunAsync(call, default); }
            catch (IncompleteException error) { return error.Message; }
            throw new Exception(call.Tool + " should not have given an answer.");
        }

        bool Naps() => Directory.EnumerateDirectories("/proc").Any(process =>
        {
            try { return char.IsAsciiDigit(process[^1]) && File.ReadAllText(process + "/cmdline") == "sleep\0" + nap + "\0"; }
            // It ended while it was read.
            catch (IOException) { return false; }
        });

        void Script(string name, string text)
        {
            string path = Path.Combine(tools, name);
            File.WriteAllText(path, "#!/bin/sh\n" + text + "\n");
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    [SupportedOSPlatform("linux")]
    private static void Kernel(string scratch)
    {
        var system = new LinuxSystem();
        string file = Path.Combine(scratch, "facts.txt"), dead = Path.Combine(scratch, "dead"), locked = Path.Combine(scratch, "locked");
        File.WriteAllText(file, "12345");
        File.CreateSymbolicLink(dead, "/nowhere/at/all");
        var facts = system.Facts(file) ?? throw new Exception("The file is there.");
        Require(facts.Size == 5 && facts.Owner == system.UserId && facts.Inode > 0 && (DateTimeOffset.UtcNow - facts.Modified).Duration() < TimeSpan.FromMinutes(1), "Size, owner and time come from the kernel: " + facts);
        Require(!system.Exists(dead) && system.LinkTarget(dead) == "/nowhere/at/all" && system.LinkTarget(file) is null && system.Facts(dead) is null, "A link to nothing doesn't exist, and says where it points.");
        Require(system.List(scratch).Contains("dead") && system.List("/nowhere").Count == 0, "Folders are listed, and a missing one is empty.");
        Require(system.ReadText("/proc/meminfo").StartsWith("MemTotal:", StringComparison.Ordinal), "Files of the kernel can be read.");
        var space = system.Space("/");
        Require(space.Total > 0 && space.Available <= space.Total && space.FreeFileEntries <= space.FileEntries, "Disk space comes from the kernel: " + space);
        if (system.IsRoot) return;
        File.WriteAllText(locked, "secret");
        File.SetUnixFileMode(locked, UnixFileMode.None);
        Require(!system.CanRead(locked) && system.CanRead(file) && system.Exists(locked), "A file that may not be read is known, and can't be read.");
        bool refused = false;
        try { system.ReadText(locked); }
        catch (UnauthorizedAccessException) { refused = true; }
        Require(refused, "Reading it says so.");
    }

    private static void Require(bool condition, string message) => LinuxSample.Require(condition, message);
    private static void Same(string expected, string actual) => Require(string.Equals(expected, actual, StringComparison.Ordinal), "Expected: " + expected + "\nActual:   " + actual);
}
