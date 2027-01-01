using System.Globalization;
using System.Text.RegularExpressions;
using KillerBench.Engine.Core;
using KillerBench.Engine.Printing;

namespace KillerBench.Engine.Windows.Primitives;

/// <summary>Known folders that maintenance primitives may count or clear. Packs name a token, never a path.</summary>
public static class WindowsMaintenanceFolders
{
    public const string TokenPattern = "recent-automatic-destinations|spool-printers";
    public static readonly PrimitiveParameter FolderParameter = new("folder", true, "Known folder token") { Pattern = TokenPattern };

    public static (string Path, string Filter)? Resolve(string? token) => token switch
    {
        "recent-automatic-destinations" => (Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "Windows", "Recent", "AutomaticDestinations"), "*.automaticDestinations-ms"),
        "spool-printers" => (Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "spool", "PRINTERS"), "*"),
        _ => null
    };

    public static string RetainRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KillerBench", "Retained");

    internal static string Anchor(string? token) => Environment.GetFolderPath(token == "spool-printers"
        ? Environment.SpecialFolder.Windows : Environment.SpecialFolder.ApplicationData);

    internal static string RootOf(string path) => Path.GetPathRoot(Path.GetFullPath(path)) ?? throw new IOException("The folder has no root: " + path);
}

/// <summary>Counts files in a known folder. Value is the count.</summary>
public sealed class WindowsFileCountProbe : IProbePrimitive
{
    private readonly Func<string?, (string Path, string Filter)?> resolveFolder;
    private readonly Func<string?, string, string> sourceAnchor;

    public WindowsFileCountProbe() : this(null) { }

    // Where Windows keeps waiting documents. An administrator can move that folder.
    private readonly Func<PrintSpoolDirectorySnapshot>? readSpool;

    public WindowsFileCountProbe(Func<string?, (string Path, string Filter)?>? resolveFolder, Func<string?, string>? sourceAnchor = null,
        Func<PrintSpoolDirectorySnapshot>? readSpool = null)
    {
        this.readSpool = readSpool ?? (resolveFolder is null ? PrintSpoolDirectoryDiagnostics.Read : null);
        this.resolveFolder = resolveFolder ?? WindowsMaintenanceFolders.Resolve;
        this.sourceAnchor = sourceAnchor is not null ? (token, _) => sourceAnchor(token)
            : resolveFolder is null ? (token, _) => WindowsMaintenanceFolders.Anchor(token)
            : (_, path) => WindowsMaintenanceFolders.RootOf(path);
    }

    public string Name => "file.count";
    public IReadOnlyList<PrimitiveParameter> Parameters { get; } = [WindowsMaintenanceFolders.FolderParameter];

    public Task<PrimitiveResult> ObserveAsync(IReadOnlyDictionary<string, string> parameters, TimeSpan timeout, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        token.ThrowIfCancellationRequested();
        string? folder = parameters.GetValueOrDefault("folder");
        if (resolveFolder(folder) is not { } target) return Task.FromResult(PrimitiveResult.Unavailable("Unknown folder token."));
        if (folder == "spool-printers" && readSpool?.Invoke() is { } spool &&
            (!spool.Complete || spool.ResolvedPath is not { } used || !string.Equals(Path.TrimEndingDirectorySeparator(used), Path.TrimEndingDirectorySeparator(target.Path), StringComparison.OrdinalIgnoreCase)))
            return Task.FromResult(PrimitiveResult.Unavailable(spool.Complete ? "Windows keeps waiting documents in another folder here, so they weren't counted." : "The folder for waiting documents could not be read."));
        try
        {
            using var source = MaintenanceDirectoryScope.Open(sourceAnchor(folder, target.Path), target.Path);
            if (!source.Exists) return Task.FromResult(new PrimitiveResult(true, "0", "absent: " + target.Path) { Detail = (Phrase)$"The folder doesn't exist." });
            int count = source.EnumerateFiles(target.Filter).Take(10001).Count();
            if (count > 10000) return Task.FromResult(new PrimitiveResult(false, null, target.Path, "More than 10,000 files; not counted.") { Truncated = true });
            return Task.FromResult(new PrimitiveResult(true, count.ToString(CultureInfo.InvariantCulture), target.Path) { Detail = Plural(count, $"There is one file in {Exact(target.Path)}.", $"There are {count} files in {Exact(target.Path)}.") });
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return Task.FromResult(PrimitiveResult.Unavailable("Folder could not be read: " + error.Message));
        }
    }
}

/// <summary>Moves every matching file in a known folder to a retained folder under the local KillerBench data directory. Nothing is deleted.</summary>
public sealed class WindowsRetainFolderFilesAction : IActionPrimitive
{
    private readonly Func<string?, (string Path, string Filter)?> resolveFolder;
    private readonly Func<string> retainRoot;
    private readonly Action<string, string>? moveFile;
    private readonly Action<string, string, Action>? dispatchMove;
    private readonly Action<string, Action>? createDirectory;
    private readonly Func<string?, string, string> sourceAnchor;
    private readonly Func<string, string> destinationAnchor;

    public WindowsRetainFolderFilesAction(
        Func<string?, (string Path, string Filter)?>? resolveFolder = null,
        Func<string>? retainRoot = null,
        Action<string, string>? moveFile = null) : this(resolveFolder, retainRoot, moveFile, null, null) { }

    public WindowsRetainFolderFilesAction(
        Func<string?, (string Path, string Filter)?>? resolveFolder,
        Func<string>? retainRoot,
        Action<string, string>? moveFile,
        Func<string?, string>? sourceAnchor,
        Func<string>? destinationAnchor,
        Action<string, string, Action>? dispatchMove = null,
        Action<string, Action>? createDirectory = null)
    {
        this.resolveFolder = resolveFolder ?? WindowsMaintenanceFolders.Resolve;
        this.retainRoot = retainRoot ?? (() => WindowsMaintenanceFolders.RetainRoot);
        this.moveFile = moveFile;
        this.dispatchMove = dispatchMove;
        this.createDirectory = createDirectory;
        this.sourceAnchor = sourceAnchor is not null ? (token, _) => sourceAnchor(token)
            : resolveFolder is null ? (token, _) => WindowsMaintenanceFolders.Anchor(token)
            : (_, path) => WindowsMaintenanceFolders.RootOf(path);
        this.destinationAnchor = destinationAnchor is not null ? _ => destinationAnchor()
            : retainRoot is null ? _ => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
            : WindowsMaintenanceFolders.RootOf;
    }

    public string Name => "file.retain-folder";
    public IReadOnlyList<PrimitiveParameter> Parameters { get; } = [WindowsMaintenanceFolders.FolderParameter];
    public RecipeRisk Risk => RecipeRisk.Persistent;
    public bool RequiresElevation => false;

    public Task<ActionResult> ExecuteAsync(IReadOnlyDictionary<string, string> parameters, TimeSpan timeout, IProgress<string>? progress, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        token.ThrowIfCancellationRequested();
        string tokenName = parameters.GetValueOrDefault("folder") ?? "";
        if (resolveFolder(tokenName) is not { } target) return Task.FromResult(new ActionResult(false, false, "", "Unknown folder token."));
        if (tokenName is not ("recent-automatic-destinations" or "spool-printers")) return Task.FromResult(new ActionResult(false, false, "", "Unknown folder token."));
        string retained = "";
        int moved = 0, failed = 0;
        var failures = new List<string>();
        try
        {
            using var source = MaintenanceDirectoryScope.Open(sourceAnchor(tokenName, target.Path), target.Path);
            if (!source.Exists) return Task.FromResult(new ActionResult(false, true, "absent", "The folder does not exist; nothing to retain."));
            string[] files = source.EnumerateFiles(target.Filter).Take(10001).ToArray();
            if (files.Length > 10000)
                return Task.FromResult(new ActionResult(false, false, "more than 10000 matching files; moved 0", "The retention limit was exceeded; the source was left unchanged."));
            string retainBase = retainRoot();
            using var destination = MaintenanceDirectoryScope.Open(destinationAnchor(retainBase), retainBase, create: true, createDirectory);
            string leaf = tokenName + "-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N");
            retained = Path.Combine(retainBase, leaf);
            destination.Descend(leaf, create: true);
            foreach (string file in files)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    if (moveFile is not null && (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0) throw new IOException("A retained file is redirected.");
                    string destinationFile = Path.Combine(destination.Path, Path.GetFileName(file));
                    void Move() { if (moveFile is not null) moveFile(file, destinationFile); else source.MoveFileTo(file, destination); }
                    if (dispatchMove is not null) dispatchMove(file, destinationFile, Move); else Move();
                    moved++;
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    failed++;
                    if (failures.Count < 10) failures.Add(moveFile is null && dispatchMove is null ? error.Message : "A file was unavailable or could not be retained.");
                }
            }
            token.ThrowIfCancellationRequested();
            if (source.EnumerateFiles(target.Filter).Any())
                return Task.FromResult(new ActionResult(moved > 0, false, "moved " + moved + ", failed " + failed + ", retained under " + retained,
                    "Matching files remain in the source; retention is incomplete. Inspect source and retained files before retrying." +
                    (failures.Count == 0 ? "" : " " + string.Join(" ", failures.Distinct()))));
        }
        catch (OperationCanceledException)
        {
            return Task.FromResult(new ActionResult(moved > 0, false,
                "moved " + moved + ", failed " + failed + ", retained under " + retained,
                "Retention was canceled; no further files were moved."));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return Task.FromResult(new ActionResult(moved > 0, false, "moved " + moved + " to " + retained, "Retention failed: " + error.Message));
        }
        if (moved == 0 && failed == 0) return Task.FromResult(new ActionResult(false, true, "nothing to move", "The folder held no matching files; nothing changed."));
        return Task.FromResult(new ActionResult(true, failed == 0, "moved " + moved + ", failed " + failed + ", retained under " + retained,
            failed == 0 ? null : failed + " file(s) could not be retained; inspect the source and retained folders before retrying. " + string.Join(" ", failures.Distinct())));
    }
}

/// <summary>Stops the Print Spooler, retains every spool file under the local KillerBench data directory, and starts the spooler again. Queued jobs are lost from the queue but their files are kept.</summary>
public sealed class WindowsSpoolerClearAction : IActionPrimitive
{
    private readonly Func<string, IProgress<string>?, CancellationToken, Task<ToolResult>> runCommand;
    private readonly Func<TimeSpan, IProgress<string>?, CancellationToken, Task<ActionResult>> retainFiles;

    public WindowsSpoolerClearAction(
        Func<string, IProgress<string>?, CancellationToken, Task<ToolResult>>? runCommand = null,
        Func<TimeSpan, IProgress<string>?, CancellationToken, Task<ActionResult>>? retainFiles = null)
    {
        this.runCommand = runCommand ?? ((operation, progress, token) => NativeTool.RunAsync("sc.exe", [operation, "Spooler"], progress: progress, token: token));
        this.retainFiles = retainFiles ?? ((timeout, progress, token) => new WindowsRetainFolderFilesAction().ExecuteAsync(
            new Dictionary<string, string> { ["folder"] = "spool-printers" }, timeout, progress, token));
    }

    public string Name => "spooler.clear-spool";
    public IReadOnlyList<PrimitiveParameter> Parameters { get; } = [];
    public RecipeRisk Risk => RecipeRisk.Persistent;
    public bool RequiresElevation => true;

    public async Task<ActionResult> ExecuteAsync(IReadOnlyDictionary<string, string> parameters, TimeSpan timeout, IProgress<string>? progress, CancellationToken token)
    {
        if (!OperatingSystem.IsWindows()) return new ActionResult(false, false, "", "Spooler changes require Windows.");
        if (timeout <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(timeout));
        token.ThrowIfCancellationRequested();
        TimeSpan limit = timeout < TimeSpan.FromSeconds(20) ? timeout : TimeSpan.FromSeconds(20);
        var evidence = new Dictionary<string, string>();
        string? failure = null;
        bool restore = false, started = false, timedOut = false;
        ActionResult? retained = null;
        string stage = "Stopping the Spooler";
        try
        {
            using var stopDeadline = new CancellationTokenSource(limit);
            // Once dispatched, a canceled or incomplete stop may still have reached the service.
            restore = true;
            var stop = await CommandAsync("stop", progress, stopDeadline.Token).ConfigureAwait(false);
            evidence["stop"] = Describe(stop);
            timedOut |= stop.TimedOut;
            if (stop.ExitCode is not (0 or 1062) && !stop.TimedOut && !stop.Truncated)
            {
                restore = false;
                return new ActionResult(false, false, Raw(), "The Spooler stop was rejected; no spool file was touched.");
            }
            if (!Complete(stop)) throw new IOException("The Spooler stop returned incomplete evidence.");
            stage = "Confirming the stopped Spooler";
            using (var observation = new CancellationTokenSource(limit))
                await ObserveAsync(1, "stopped-state", observation.Token).ConfigureAwait(false);

            stage = "Retaining spool files";
            token.ThrowIfCancellationRequested();
            using var retentionDeadline = CancellationTokenSource.CreateLinkedTokenSource(token);
            retentionDeadline.CancelAfter(limit);
            retained = await retainFiles(timeout, progress, retentionDeadline.Token).WaitAsync(retentionDeadline.Token).ConfigureAwait(false);
            if (retentionDeadline.IsCancellationRequested && !token.IsCancellationRequested)
                retained = retained with { TimedOut = true, Error = (retained.Error ?? "") + " The retention time limit expired." };
            evidence["retain"] = retained.Raw + (string.IsNullOrWhiteSpace(retained.Error) ? "" : "\n" + retained.Error);
            timedOut |= retained.TimedOut;
            if (!retained.Succeeded || retained.TimedOut) failure = "Spool file retention did not complete: " + (retained.Error ?? "no complete result was returned.");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or OperationCanceledException or System.ComponentModel.Win32Exception)
        {
            timedOut |= error is OperationCanceledException && !token.IsCancellationRequested;
            failure = stage + " failed: " + (error is OperationCanceledException
                ? token.IsCancellationRequested ? "the operation was canceled; no further spool files were retained." : "the operation exceeded its time limit."
                : error.Message);
        }
        finally
        {
            if (restore)
            {
                try
                {
                    // Restoration has its own deadline and outlives the caller's cancellation.
                    using var restoration = new CancellationTokenSource(limit);
                    await RestoreAsync(restoration.Token).ConfigureAwait(false);
                    started = true;
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or OperationCanceledException or System.ComponentModel.Win32Exception)
                {
                    timedOut |= error is OperationCanceledException;
                    failure = (failure is null ? "" : failure + " ") + "Spooler restoration was not verified: "
                        + (error is OperationCanceledException ? "the restoration exceeded its time limit." : error.Message);
                }
            }
        }
        return new ActionResult(true, retained is { Succeeded: true } && started && failure is null, Raw(), failure) { TimedOut = timedOut };

        async Task<ToolResult> CommandAsync(string operation, IProgress<string>? output, CancellationToken commandToken)
            => await runCommand(operation, output, commandToken).WaitAsync(commandToken).ConfigureAwait(false);

        async Task ObserveAsync(int desired, string key, CancellationToken observationToken)
        {
            int attempt = 0;
            while (true)
            {
                var query = await CommandAsync("query", null, observationToken).ConfigureAwait(false);
                evidence[key + "-" + ++attempt] = Describe(query);
                timedOut |= query.TimedOut;
                if (!Complete(query) || !ServiceRecovery.MatchesService(query, "Spooler")) throw new IOException("The exact Spooler state could not be confirmed.");
                if (ServiceRecovery.State(query) == desired) return;
                await Task.Delay(TimeSpan.FromMilliseconds(500), observationToken).ConfigureAwait(false);
            }
        }

        async Task RestoreAsync(CancellationToken restorationToken)
        {
            var start = await StartAsync("start").ConfigureAwait(false);
            bool correctiveAllowed = start.ExitCode is 1056 or 1061, corrected = false;
            int attempt = 0;
            while (true)
            {
                var query = await CommandAsync("query", null, restorationToken).ConfigureAwait(false);
                evidence["running-state-" + ++attempt] = Describe(query);
                timedOut |= query.TimedOut;
                if (!Complete(query) || !ServiceRecovery.MatchesService(query, "Spooler")) throw new IOException("The exact Spooler state could not be confirmed.");
                int? state = ServiceRecovery.State(query);
                if (state == 4) return;
                if (state == 3 && !corrected) correctiveAllowed = true;
                if (state == 1 && correctiveAllowed && !corrected)
                {
                    // The accepted stop has now finished. Permit one start after STOPPED under
                    // this same deadline, preserving the earlier response and every state query.
                    corrected = true;
                    await StartAsync("start-after-stopped").ConfigureAwait(false);
                    continue;
                }
                await Task.Delay(TimeSpan.FromMilliseconds(500), restorationToken).ConfigureAwait(false);
            }

            async Task<ToolResult> StartAsync(string key)
            {
                var result = await CommandAsync("start", progress, restorationToken).ConfigureAwait(false);
                evidence[key] = Describe(result);
                timedOut |= result.TimedOut;
                if (!Complete(result) || result.ExitCode is not (0 or 1056 or 1061)) throw new IOException("The start command failed or returned incomplete evidence: " + Describe(result));
                return result;
            }
        }

        string Raw() => string.Join("\n", evidence.Select(pair => pair.Key + ": " + pair.Value));
    }

    private static bool Complete(ToolResult result) => !result.TimedOut && !result.Truncated && string.IsNullOrWhiteSpace(result.Error);
    private static string Describe(ToolResult result) => "exit=" + result.ExitCode + "; timedOut=" + result.TimedOut + "; truncated=" + result.Truncated
        + "\n" + result.Output + (string.IsNullOrWhiteSpace(result.Error) ? "" : "\n" + result.Error);
}

/// <summary>Reports the IPv6 or IPv4 MTU of one interface through Get-NetIPInterface. Value is the MTU in bytes.</summary>
public sealed class WindowsInterfaceMtuProbe : IProbePrimitive
{
    public string Name => "netip.mtu";
    public IReadOnlyList<PrimitiveParameter> Parameters { get; } = [WindowsNetAdapterPrimitives.NameParameter, new("family", false, "IPv6 (default) or IPv4") { Pattern = "IPv6|IPv4" }];
    private const string Script = "$ErrorActionPreference='Stop';$ProgressPreference='SilentlyContinue';" +
        "& { param([string]$name,[string]$family) $i=@(Get-NetIPInterface -InterfaceAlias $name -AddressFamily $family -ErrorAction Stop); if($i.Count -ne 1){throw 'Exact interface not found.'}; [string]$i[0].NlMtu }";

    public async Task<PrimitiveResult> ObserveAsync(IReadOnlyDictionary<string, string> parameters, TimeSpan timeout, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (!OperatingSystem.IsWindows()) return PrimitiveResult.Unavailable("Interface inspection requires Windows.");
        var result = await WindowsNetAdapterPrimitives.RunAsync(Script, token, parameters["name"], parameters.GetValueOrDefault("family") ?? "IPv6").ConfigureAwait(false);
        return Interpret(result);
    }

    public static PrimitiveResult Interpret(ToolResult result) => WindowsNetAdapterPrimitives.Lines(result, "Get-NetIPInterface", lines =>
        lines.Length == 1 && int.TryParse(lines[0], NumberStyles.None, CultureInfo.InvariantCulture, out int mtu) && mtu is >= 68 and <= 65535
            ? new PrimitiveResult(true, mtu.ToString(CultureInfo.InvariantCulture), lines[0]) { Detail = (Phrase)$"The MTU is {Exact(mtu.ToString(CultureInfo.InvariantCulture))} bytes." }
            : PrimitiveResult.Unavailable("MTU output was not recognized."));
}

/// <summary>
/// Sets the MTU of one interface, first the stored value and then the active one. Windows has no stored entry for an interface that nobody
/// ever changed. Set-NetIPInterface only changes an entry that exists, so the stored value goes through netsh, which also makes one.
/// </summary>
public sealed class WindowsInterfaceMtuSetAction : IActionPrimitive
{
    private readonly Func<string, CancellationToken, string[], Task<ToolResult>> runCommand;
    private readonly Func<string[], CancellationToken, Task<ToolResult>> runNetsh;

    public WindowsInterfaceMtuSetAction() : this(WindowsNetAdapterPrimitives.RunAsync, (arguments, token) => NativeTool.RunAsync("netsh.exe", arguments, token: token)) { }

    public WindowsInterfaceMtuSetAction(Func<string, CancellationToken, string[], Task<ToolResult>> runCommand, Func<string[], CancellationToken, Task<ToolResult>> runNetsh)
    {
        this.runCommand = runCommand ?? throw new ArgumentNullException(nameof(runCommand));
        this.runNetsh = runNetsh ?? throw new ArgumentNullException(nameof(runNetsh));
    }

    public string Name => "netip.mtu-set";
    public IReadOnlyList<PrimitiveParameter> Parameters { get; } =
        [WindowsNetAdapterPrimitives.NameParameter, new("family", false, "IPv6 (default) or IPv4") { Pattern = "IPv6|IPv4" }, new("mtu", true, "MTU in bytes, 1280 through 9000") { Pattern = "12[8-9][0-9]|1[3-9][0-9]{2}|[2-8][0-9]{3}|9000" }];
    public RecipeRisk Risk => RecipeRisk.Persistent;
    public bool RequiresElevation => true;
    private const string Script = "$ErrorActionPreference='Stop';$ProgressPreference='SilentlyContinue';" +
        "& { param([string]$name,[string]$family,[int]$mtu) Set-NetIPInterface -InterfaceAlias $name -AddressFamily $family -NlMtuBytes $mtu -PolicyStore ActiveStore -ErrorAction Stop; 'Set' }";
    // netsh takes a name or a number, and an interface can be named "7".
    private const string NumberScript = "$ErrorActionPreference='Stop';$ProgressPreference='SilentlyContinue';" +
        "& { param([string]$name,[string]$family) $i=@(Get-NetIPInterface -InterfaceAlias $name -AddressFamily $family -ErrorAction Stop); if($i.Count -ne 1){throw 'Exact interface not found.'}; [string]$i[0].InterfaceIndex }";

    public async Task<ActionResult> ExecuteAsync(IReadOnlyDictionary<string, string> parameters, TimeSpan timeout, IProgress<string>? progress, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (!OperatingSystem.IsWindows()) return new ActionResult(false, false, "", "Interface changes require Windows.");
        string name = parameters["name"], family = parameters.GetValueOrDefault("family") ?? "IPv6", mtu = parameters["mtu"];
        ToolResult found;
        try { found = await runCommand(NumberScript, token, [name, family]).ConfigureAwait(false); }
        catch (OperationCanceledException) { return new ActionResult(false, false, "", "Stopped before the MTU was changed."); }
        catch (Exception error) when (error is IOException or System.ComponentModel.Win32Exception or InvalidOperationException) { return new ActionResult(false, false, "", "The interface could not be read: " + error.Message); }
        if (found.ExitCode != 0 || found.TimedOut || found.Truncated || !uint.TryParse(found.Output.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out uint number))
            return new ActionResult(false, false, (found.Output + "\n" + found.Error).Trim(), "The interface could not be read, so its MTU was not changed.");
        var evidence = new List<string>();
        bool dispatched = false;
        foreach (string store in new[] { "PersistentStore", "ActiveStore" })
        {
            if (token.IsCancellationRequested)
                return new ActionResult(dispatched, false, string.Join("\n", evidence), "MTU changes were stopped before the next write; any dispatched phase requires reconciliation.");
            evidence.Add(store + ": dispatch requested; completion unknown.");
            dispatched = true;
            ToolResult result;
            try
            {
                result = store == "ActiveStore" ? await runCommand(Script, token, [name, family, mtu]).ConfigureAwait(false)
                    : await runNetsh(["interface", family.ToLowerInvariant(), "set", "subinterface", number.ToString(CultureInfo.InvariantCulture), "mtu=" + mtu, "store=persistent"], token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return new ActionResult(true, false, string.Join("\n", evidence), store + " was interrupted after dispatch; its completion is unknown.");
            }
            catch (Exception error) when (error is IOException or System.ComponentModel.Win32Exception or InvalidOperationException)
            {
                return new ActionResult(true, false, string.Join("\n", evidence), store + " completion is unknown: " + error.Message);
            }
            evidence.Add(result.Output + (string.IsNullOrWhiteSpace(result.Error) ? "" : "\n" + result.Error));
            if (result.TimedOut)
                return new ActionResult(true, false, string.Join("\n", evidence), store + " timed out; its completion is unknown.") { TimedOut = true };
            if (result.ExitCode != 0 || result.Truncated || store == "ActiveStore" && result.Output.Trim() != "Set")
                return new ActionResult(true, false, string.Join("\n", evidence), store + " was not confirmed complete; reconcile native state before another write.");
            evidence.Add(store + ": completed.");
        }
        return new ActionResult(true, true, string.Join("\n", evidence));
    }
}

/// <summary>Counts active wake timers reported by powercfg. Value is the count; Raw lists the owners.</summary>
public sealed partial class WindowsWakeTimersProbe : IProbePrimitive
{
    [GeneratedRegex(@"(?i)no active wake timers|There are no active wake timers")]
    private static partial Regex NoWakeTimersPattern();

    [GeneratedRegex(@"(?m)^Timer set by \[(.+?)\]", RegexOptions.CultureInvariant)]
    private static partial Regex WakeTimerOwnerPattern();

    public string Name => "powercfg.wake-timers";
    public IReadOnlyList<PrimitiveParameter> Parameters { get; } = [];

    public async Task<PrimitiveResult> ObserveAsync(IReadOnlyDictionary<string, string> parameters, TimeSpan timeout, CancellationToken token)
    {
        if (!OperatingSystem.IsWindows()) return PrimitiveResult.Unavailable("powercfg requires Windows.");
        var result = await NativeTool.RunAsync("powercfg.exe", ["/waketimers"], token: token).ConfigureAwait(false);
        return Interpret(result);
    }

    public static PrimitiveResult Interpret(ToolResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        string raw = result.Output + (string.IsNullOrWhiteSpace(result.Error) ? "" : "\n" + result.Error);
        if (result.Truncated) return new PrimitiveResult(false, null, raw, "powercfg output was truncated.") { Truncated = true, TimedOut = result.TimedOut };
        if (result.TimedOut) return new PrimitiveResult(false, null, raw, "powercfg timed out.") { TimedOut = true };
        if (result.ExitCode != 0) return PrimitiveResult.Unavailable("powercfg exited with " + result.ExitCode + "; administrator access is required.");
        if (NoWakeTimersPattern().IsMatch(result.Output))
            return new PrimitiveResult(true, "0", raw) { Detail = (Phrase)$"Nothing is set to wake the computer from sleep." };
        var owners = WakeTimerOwnerPattern().Matches(result.Output);
        if (owners.Count == 0) return PrimitiveResult.Unavailable("powercfg output was not recognized.");
        return new PrimitiveResult(true, owners.Count.ToString(CultureInfo.InvariantCulture), string.Join("\n", owners.Select(match => match.Groups[1].Value)))
        { Detail = (Phrase)$"Things that can wake the computer from sleep: {owners.Count}." };
    }
}
