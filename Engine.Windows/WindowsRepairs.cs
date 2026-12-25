using System.Diagnostics;
using System.Globalization;
using System.Text;
using KillerBench.Engine.Core;
using KillerBench.Engine.Core.Checks;

namespace KillerBench.Engine.Windows;

/// <summary>One thing that a repair can be pointed at, what was found about it, and the values that name it to the repair.</summary>
public sealed record RepairTarget(string Label, CheckStatus Status, string Detail, IReadOnlyDictionary<string, string> Values)
{
    /// <summary>False for one that has nothing to repair. It is shown, but it can't be picked.</summary>
    public bool CanPick { get; init; } = true;

    /// <summary>What a list shows.</summary>
    public override string ToString() => Label;
}

/// <summary>Something else that has to be set, such as the new drive letter. Without choices any value goes that the repair accepts.</summary>
public sealed record RepairInput(string Option, string Label, IReadOnlyList<string> Choices, string Default);

/// <summary>What a repair's look or the repair itself came to.</summary>
public sealed record RepairLook(RecipeDefinition Recipe, ScanResult Scan, RecipeRunOutcome Outcome)
{
    /// <summary>What it can be pointed at. Empty for a repair that has no target, and when nothing can be repaired.</summary>
    public IReadOnlyList<RepairTarget> Targets { get; init; } = [];
    public IReadOnlyList<RepairInput> Inputs { get; init; } = [];
    /// <summary>True as soon as a change was started, also when nobody knows how it ended.</summary>
    public bool Changed { get; init; }
    /// <summary>True when the same repair was started before and nothing has confirmed it. Nothing runs until a person has looked at that.</summary>
    public bool OpenBefore { get; init; }
    /// <summary>What was read and what the commands answered, unshortened.</summary>
    public string Raw { get; init; } = "";
}

/// <summary>
/// The repairs that no check has, each with a page of its own. A look changes nothing and lists what the repair can be pointed at. The
/// repair then runs for exactly the target that a person confirmed. None of them is part of the full scan or of its Fix.
/// </summary>
public static class WindowsRepairs
{
    // The area on the page's left, and the order there.
    private static readonly (string Area, string[] Repairs)[] Places =
    [
        ("Diagnostics", ["hardware.memory-diagnostic"]),
        ("Repair", ["shell.explorer-start", "shell.explorer-restart", "shell.quick-access-reset", "power.fast-startup-disable", "boot.safeboot-clear"]),
        ("Devices", ["devices.restart-device", "printing.spool-clear"]),
        ("Network", ["network.adapter-enable", "network.wifi-power-saving", "network.winhttp-proxy-reset", "network.mtu-set"]),
        ("Apps", ["apps.package-reregister", "apps.foxit-auto-update-off"]),
        ("Security", ["security.tpm-initialize", "security.fips-policy-enable"]),
        ("Storage", ["storage.assign-letter"])
    ];

    // These work on the desktop, and one that is started by an administrator would run as administrator from then on.
    private static readonly string[] Desktop = ["shell.explorer-start", "shell.explorer-restart"];
    // These work on the account that KillerBench runs as, which has to be the one that is signed in.
    private static readonly string[] OwnAccount = ["shell.quick-access-reset", "apps.package-reregister", "apps.foxit-auto-update-off"];

    private const int ShortList = 12;

    public static IReadOnlyList<string> All { get; } = [.. Places.SelectMany(place => place.Repairs)];

    internal static IReadOnlyList<string> In(string area) => Places.FirstOrDefault(place => place.Area == area).Repairs ?? [];

    /// <summary>True when the repair would hit the wrong account, or would leave a desktop behind that runs as administrator.</summary>
    public static bool MustStartNormally(string id, RecipeDesk desk)
    {
        ArgumentNullException.ThrowIfNull(desk);
        return Desktop.Contains(id) && (desk.Elevated() || desk.OtherAccount()) || OwnAccount.Contains(id) && desk.OtherAccount();
    }

    /// <summary>Looks whether there is something to repair, and what. Nothing is changed.</summary>
    public static async Task<RepairLook> LookAsync(string id, RecipeDesk desk, IProgress<string>? progress = null, CancellationToken token = default)
    {
        var recipe = Find(id, desk);
        if (MustStartNormally(id, desk)) return Refused(recipe);
        if (Lister(id) is not { } list) return await RunAsync(recipe, desk, new() { Elevated = desk.Elevated(), Progress = progress }, null, token).ConfigureAwait(false);

        var started = DateTimeOffset.UtcNow;
        var watch = Stopwatch.StartNew();
        var reader = new Reader(desk, recipe, progress, token);
        progress?.Report((Phrase)$"{Phrase.From(recipe.Title)}: checking current state...");
        (IReadOnlyList<RepairTarget> found, string nothing) = ([], "");
        try { (found, nothing) = await list(reader).ConfigureAwait(false); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { return Result(RecipeRunOutcome.Canceled, [Line(CheckStatus.Incomplete, (Phrase)$"Stopped. Nothing was changed.")]); }
        if (reader.Unreadable is { } reason) return Result(RecipeRunOutcome.Unknown, [Line(CheckStatus.Incomplete, (Phrase)$"This list couldn't be read: {Phrase.From(reason)}")]);

        // What the repair wouldn't accept can be seen but not picked.
        RepairTarget[] usable = [.. found.Where(target => target.CanPick && RecipeOptions.Resolve(recipe, Filled(target.Values, reader.Inputs), out _).Count == 0)];
        RepairTarget[] shown = found.Count <= ShortList ? [.. found] : [.. found.Where(target => target.Status != CheckStatus.Healthy)];
        CheckResult[] rows = [.. shown.Select(target => new CheckResult(id + "/" + target.Label, recipe.Area, target.Label, target.Status, target.Detail) { Repairs = target.Status == CheckStatus.Problem && usable.Contains(target) ? [id] : [] })];
        if (rows.Length == 0) rows = [Line(reader.Inform ? CheckStatus.Information : CheckStatus.Healthy, found.Count == 0 ? nothing : (Phrase)$"None of the {found.Count} reports a fault. One that doesn't work can still be picked.")];
        return Result(usable.Length > 0 ? RecipeRunOutcome.RepairAvailable : found.Any(target => target.Status == CheckStatus.Problem) ? RecipeRunOutcome.NeedsAttention
            : found.Any(target => target.Status == CheckStatus.Incomplete) ? RecipeRunOutcome.Unknown : RecipeRunOutcome.Clear, rows) with
        { Targets = [.. usable.OrderBy(target => target.Status == CheckStatus.Problem ? 0 : 1)], Inputs = usable.Length > 0 ? reader.Inputs : [] };

        CheckResult Line(CheckStatus status, string detail) => new(id, recipe.Area, recipe.Title, status, detail);
        RepairLook Result(RecipeRunOutcome outcome, IReadOnlyList<CheckResult> checks) =>
            new(recipe, new(Environment.MachineName, started, watch.Elapsed, checks), outcome) { Raw = Text(recipe, outcome, [.. reader.Raw]) };
    }

    /// <summary>True when the repair can run with these values. An impossible number or a letter that doesn't exist is refused before anything starts.</summary>
    public static bool Accepts(RepairLook look, RepairTarget? target, IReadOnlyDictionary<string, string> inputs)
    {
        ArgumentNullException.ThrowIfNull(look);
        return RecipeOptions.Resolve(look.Recipe, With(target, inputs), out _).Count == 0;
    }

    private static Dictionary<string, string> With(RepairTarget? target, IReadOnlyDictionary<string, string>? inputs)
    {
        var values = new Dictionary<string, string>(target?.Values ?? None, StringComparer.Ordinal);
        foreach (var (option, value) in inputs ?? None) values[option] = value;
        return values;
    }

    /// <summary>Repairs the target that a person confirmed. The runner looks at it again right before, and checks it afterwards.</summary>
    public static async Task<RepairLook> FixAsync(string id, RecipeDesk desk, RepairTarget? target = null, IReadOnlyDictionary<string, string>? inputs = null, IProgress<string>? progress = null, CancellationToken token = default)
    {
        var recipe = Find(id, desk);
        if (MustStartNormally(id, desk)) return Refused(recipe);
        return await RunAsync(recipe, desk, new() { AuthorizeRepair = true, ExplicitOptionsConfirmed = true, Elevated = desk.Elevated(), Options = With(target, inputs), Progress = progress }, target, token).ConfigureAwait(false);
    }

    /// <summary>A made-up result for the demo. Nothing is read or changed.</summary>
    public static RepairLook Demo(string id, RecipeDesk desk, string machine, bool repaired)
    {
        var recipe = Find(id, desk);
        var row = new CheckResult(id, recipe.Area, recipe.Title, repaired ? CheckStatus.Healthy : CheckStatus.Problem, repaired ? (Phrase)$"Demo: the repair was only acted out." : (Phrase)$"Demo: this is what was found.") { Repairs = repaired ? [] : [id] };
        return new(recipe, new(machine, DateTimeOffset.UtcNow, TimeSpan.Zero, [row]), repaired ? RecipeRunOutcome.Repaired : RecipeRunOutcome.RepairAvailable) { Raw = recipe.Title + "\n" + machine + "\n\n" + row.Detail };
    }

    private static RecipeDefinition Find(string id, RecipeDesk desk)
    {
        ArgumentNullException.ThrowIfNull(desk);
        return All.Contains(id) && desk.Recipe(id) is { } recipe ? recipe : throw new ArgumentException("There is no repair page for " + id + ".", nameof(id));
    }

    private static RepairLook Refused(RecipeDefinition recipe) => new(recipe, new(Environment.MachineName, DateTimeOffset.UtcNow, TimeSpan.Zero,
        [new(recipe.Id, recipe.Area, recipe.Title, CheckStatus.Incomplete, (Phrase)$"This belongs to the person who is signed in, and KillerBench runs as administrator or as another account. Nothing was read or changed.")]), RecipeRunOutcome.Blocked)
    { Raw = recipe.Title };

    private static async Task<RepairLook> RunAsync(RecipeDefinition recipe, RecipeDesk desk, RecipeRunOptions options, RepairTarget? target, CancellationToken token)
    {
        var started = DateTimeOffset.UtcNow;
        var watch = Stopwatch.StartNew();
        var run = await new RecipeRunner(desk.Library, desk.OpenJournal("repair"), desk.Store).RunAsync(recipe, options, token).ConfigureAwait(false);
        var row = WindowsProblems.Row(recipe, run);
        if (target is not null) row = row with { Title = target.Label };
        // One that was stopped while it was changing something has no result either, but it was started just now.
        bool halfway = run.ExecutionUncertain && run.EffectiveOutcome == RecipeRunOutcome.Canceled;
        bool before = run.ExecutionUncertain && run.Action?.Dispatched != true && !halfway;
        // The runner says in its own words that an earlier try is open. What it says about a restart is clear enough.
        if (before && !desk.Store.ListOpen().Any(open => open.State == OpenRepairState.WaitsForRestart && open.Identity?.RecipeId == recipe.Id))
            row = row with { Detail = (Phrase)$"It was started before, and nothing has confirmed how it ended. Nothing was changed now." };
        return new(recipe, new(Environment.MachineName, started, watch.Elapsed, [row]), run.EffectiveOutcome)
        {
            Changed = run.Action?.Dispatched == true || halfway,
            OpenBefore = before,
            Raw = Text(recipe, run.EffectiveOutcome, [run.Detail, .. run.Probes.Select(probe => probe.Result.Raw).Distinct(StringComparer.Ordinal), run.Action?.Raw ?? "", run.Action?.Error ?? ""])
        };
    }

    private static string Text(RecipeDefinition recipe, RecipeRunOutcome outcome, IReadOnlyList<string> parts)
    {
        var text = new StringBuilder(recipe.Title).AppendLine().AppendLine(Environment.MachineName).AppendLine().Append(recipe.Id).Append(" / ").AppendLine(outcome.ToString());
        foreach (string part in parts.Select(part => part.Trim()).Where(part => part.Length > 0)) text.AppendLine(part);
        return text.ToString().TrimEnd();
    }

    private static Dictionary<string, string> Filled(IReadOnlyDictionary<string, string> target, IReadOnlyList<RepairInput> inputs)
    {
        var values = new Dictionary<string, string>(target, StringComparer.Ordinal);
        foreach (var input in inputs) values[input.Option] = input.Default;
        return values;
    }

    /// <summary>
    /// Everything that a repair could have been pointed at, also what has no fault now. A device that works again and a drive that got its
    /// letter are no longer on the list that a person picks from.
    /// </summary>
    internal static async Task<(IReadOnlyList<RepairTarget> Targets, string? Unreadable)> EverythingAsync(RecipeDefinition recipe, RecipeDesk desk, CancellationToken token)
    {
        var reader = new Reader(desk, recipe, null, token);
        IReadOnlyList<RepairTarget> targets = recipe.Id switch
        {
            "devices.restart-device" => [.. (await reader.LinesAsync("list.devices").ConfigureAwait(false)).Select(line => line.Split('|', 2)).Select(parts =>
                new RepairTarget(parts[1].Length > 0 ? parts[1] : parts[0], CheckStatus.Information, "", One("instance", parts[0])))],
            "storage.assign-letter" => [.. (await reader.LinesAsync("list.volumes").ConfigureAwait(false)).Select(line => line.Split('|')).Select(parts => Partition(parts[0], parts[1], parts[2], ""))],
            _ => Lister(recipe.Id) is { } list ? (await list(reader).ConfigureAwait(false)).Found : []
        };
        return (targets, reader.Unreadable);
    }

    /// <summary>The target's values, once with each value that the person could have chosen with them.</summary>
    internal static IEnumerable<IReadOnlyDictionary<string, string>> Fillings(RecipeDefinition recipe, RepairTarget target) =>
        recipe.Options.Select(option => option.Name).FirstOrDefault(name => !target.Values.ContainsKey(name)) switch
        {
            null => [target.Values],
            "letter" => Enumerable.Range('D', 'Z' - 'D' + 1).Select(letter => With(target, One("letter", ((char)letter).ToString()))),
            "mtu" => Enumerable.Range(1280, 9000 - 1280 + 1).Select(mtu => With(target, One("mtu", mtu.ToString(CultureInfo.InvariantCulture)))),
            _ => []
        };

    private static RepairTarget Partition(string disk, string partition, string fingerprint, string detail) => new((Phrase)$"Disk {Exact(disk)}, partition {Exact(partition)}", CheckStatus.Problem, detail,
        new Dictionary<string, string> { ["disk"] = disk, ["partition"] = partition, ["fingerprint"] = fingerprint });

    private static Func<Reader, Task<(IReadOnlyList<RepairTarget> Found, string Nothing)>>? Lister(string id) => id switch
    {
        "network.adapter-enable" => AdaptersAsync,
        "network.wifi-power-saving" => WirelessAsync,
        "network.mtu-set" => InterfacesAsync,
        "devices.restart-device" => DevicesAsync,
        "storage.assign-letter" => PartitionsAsync,
        "apps.foxit-auto-update-off" => FoxitAsync,
        "apps.package-reregister" => PackagesAsync,
        _ => null
    };

    private static async Task<(IReadOnlyList<RepairTarget>, string)> AdaptersAsync(Reader reader)
    {
        reader.Inform = true;
        return ([.. (await reader.LinesAsync("netadapter.disabled-physical").ConfigureAwait(false)).Select(line => line.Split('|')).Select(parts => parts[1] == "Disabled" || parts[2] == "Down"
            ? new RepairTarget(parts[0], CheckStatus.Problem, (Phrase)$"The adapter is turned off.", One("adapter", parts[0]))
            : new RepairTarget(parts[0], CheckStatus.Healthy, (Phrase)$"The adapter is on.", One("adapter", parts[0])) { CanPick = false })], (Phrase)$"This computer has no network adapter.");
    }

    private static async Task<(IReadOnlyList<RepairTarget>, string)> WirelessAsync(Reader reader)
    {
        reader.Inform = true;
        return ([.. (await reader.LinesAsync("list.wireless").ConfigureAwait(false)).Select(line => line.Split('|')).Select(parts => parts[1] switch
        {
            "Enabled" => new RepairTarget(parts[0], CheckStatus.Problem, (Phrase)$"Windows may turn this adapter off to save power, and then the connection drops after a pause or after sleep.", One("adapter", parts[0])),
            "Disabled" => new RepairTarget(parts[0], CheckStatus.Healthy, (Phrase)$"Windows doesn't turn this adapter off to save power.", One("adapter", parts[0])) { CanPick = false },
            "Unsupported" => new RepairTarget(parts[0], CheckStatus.Information, (Phrase)$"This adapter has no power saving that could be turned off.", One("adapter", parts[0])) { CanPick = false },
            _ => new RepairTarget(parts[0], CheckStatus.Incomplete, (Phrase)$"The power saving of this adapter couldn't be read.", One("adapter", parts[0])) { CanPick = false }
        })], (Phrase)$"This computer has no wireless adapter that is switched on.");
    }

    private static async Task<(IReadOnlyList<RepairTarget>, string)> InterfacesAsync(Reader reader)
    {
        reader.Inform = true;
        reader.Inputs = [new("mtu", (Phrase)$"MTU (1280 to 9000)", [], "1500")];
        return ([.. (await reader.LinesAsync("list.interfaces").ConfigureAwait(false)).Select(line => line.Split('|')).Select(parts =>
        {
            bool low = parts[2].Length < 4 || parts[2].Length == 4 && string.CompareOrdinal(parts[2], "1280") < 0;
            return new RepairTarget(parts[0] + ", " + parts[1], low ? CheckStatus.Problem : CheckStatus.Information,
                low ? (Phrase)$"The MTU is {Exact(parts[2])} bytes. IPv6 and many VPNs need at least 1280." : (Phrase)$"The MTU is {Exact(parts[2])} bytes.",
                new Dictionary<string, string> { ["interface"] = parts[0], ["family"] = parts[1] });
        })], (Phrase)$"No network connection is active.");
    }

    private static async Task<(IReadOnlyList<RepairTarget>, string)> DevicesAsync(Reader reader) =>
        ([.. (await reader.LinesAsync("pnp.problem-devices").ConfigureAwait(false)).Select(line => line.Split('|', 4)).Select(parts =>
            new RepairTarget(parts[3].Length > 0 ? parts[3] : parts[0], CheckStatus.Problem, (Phrase)$"Windows reports: {Exact(parts[2])}. {Exact(parts[0])}", One("instance", parts[0])))], (Phrase)$"No device reports a problem.");

    private static async Task<(IReadOnlyList<RepairTarget>, string)> PartitionsAsync(Reader reader)
    {
        var partitions = await reader.LinesAsync("volume.unlettered").ConfigureAwait(false);
        if (partitions.Count > 0 && await reader.LinesAsync("list.free-letters").ConfigureAwait(false) is { } letters)
            reader.Inputs = [new("letter", (Phrase)$"Drive letter", letters, letters.FirstOrDefault() ?? "")];
        return ([.. partitions.Select(line => line.Split('|')).Select(parts => Partition(parts[0], parts[1], parts[4], (Phrase)$"{Exact(parts[2])} GB, {Exact(parts[3])}, no drive letter."))], (Phrase)$"Every drive with files on it has a letter.");
    }

    // The product's name is part of the setting's place, so each installed product is looked at by the repair's own check.
    private static async Task<(IReadOnlyList<RepairTarget>, string)> FoxitAsync(Reader reader)
    {
        reader.Inform = true;
        var targets = new List<RepairTarget>();
        var product = reader.Recipe.Options.Single();
        foreach (string name in (await reader.LinesAsync("registry.subkeys", new Dictionary<string, string> { ["hive"] = "HKCU", ["key"] = @"Software\Foxit Software" }).ConfigureAwait(false)).SelectMany(line => line.Split(';')))
        {
            var values = One(product.Name, name);
            if (RecipeOptions.Resolve(reader.Recipe, values, out _).Count > 0) continue;
            var row = WindowsProblems.Row(reader.Recipe, await reader.RunAsync(values).ConfigureAwait(false));
            targets.Add(new(name, row.Status, row.Detail, values) { CanPick = row.CanFix });
        }
        return (targets, (Phrase)$"This account has no Foxit settings.");
    }

    private static async Task<(IReadOnlyList<RepairTarget>, string)> PackagesAsync(Reader reader) =>
        ([.. (await reader.LinesAsync("list.packages").ConfigureAwait(false)).Select(line => line.Split('|')).Select(parts => parts[2] == "Ok"
            ? new RepairTarget(parts[0], CheckStatus.Healthy, (Phrase)$"Windows reports no fault.", One("package", parts[1]))
            : new RepairTarget(parts[0], CheckStatus.Problem, (Phrase)$"Windows reports: {Exact(parts[2])}.", One("package", parts[1])))], (Phrase)$"This account has no app packages.");

    private static readonly Dictionary<string, string> None = [];
    private static Dictionary<string, string> One(string option, string value) => new() { [option] = value };

    /// <summary>Reads the lists for one look, keeps what they said, and remembers the first one that couldn't be read.</summary>
    private sealed class Reader(RecipeDesk desk, RecipeDefinition recipe, IProgress<string>? progress, CancellationToken token)
    {
        public RecipeDefinition Recipe => recipe;
        public string? Unreadable { get; private set; }
        public List<string> Raw { get; } = [];
        public IReadOnlyList<RepairInput> Inputs { get; set; } = [];
        /// <summary>True when an empty list isn't good news, only a fact.</summary>
        public bool Inform { get; set; }

        public async Task<IReadOnlyList<string>> LinesAsync(string name, IReadOnlyDictionary<string, string>? values = null)
        {
            token.ThrowIfCancellationRequested();
            var probe = desk.Lists.FindProbe(name) ?? desk.Library.FindProbe(name) ?? throw new InvalidOperationException("There is no list named " + name + ".");
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
            limit.CancelAfter(recipe.InspectionTimeout);
            PrimitiveResult result;
            try { result = await probe.ObserveAsync(values ?? None, recipe.InspectionTimeout, limit.Token).ConfigureAwait(false); }
            catch (OperationCanceledException) when (!token.IsCancellationRequested) { result = PrimitiveResult.Unavailable((Phrase)$"it took too long."); }
            Raw.Add(result.Raw);
            if (result.Complete) return result.Value is null ? [] : result.Raw.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            Unreadable ??= result.Error ?? (Phrase)$"no reason was given.";
            return [];
        }

        public async Task<RecipeRunResult> RunAsync(IReadOnlyDictionary<string, string> values)
        {
            var run = await new RecipeRunner(desk.Library, desk.OpenJournal("repair"), desk.Store).RunAsync(recipe, new() { Elevated = desk.Elevated(), Options = values, Progress = progress }, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            Raw.Add(run.Detail);
            return run;
        }
    }
}
