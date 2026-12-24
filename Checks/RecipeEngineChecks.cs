using System.Globalization;
using System.IO;
using KillerBench.Engine.Core.Primitives;
using KillerBench.Engine.Core.Recipes;

/// <summary>What the small engine does for every system: how it words a restart, what an open repair blocks, how a person picks and how they close one. Uses only Engine.Core, so it runs on Linux too.</summary>
internal static class RecipeEngineChecks
{
    internal static async Task RunAsync(string scratch)
    {
        string root = Path.Combine(scratch, "recipe-engine-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            await RestartWordingAsync("Windows", "Windows", "Windows");
            await RestartWordingAsync(null, "the computer", "The computer");
            await TargetBlocksOnlyItselfAsync(new MemoryRecipeOperationStore());
            await TargetBlocksOnlyItselfAsync(new FileRecipeOperationStore(Path.Combine(root, "targets")));
            await TargetIsReadableInItsRecordAsync(Path.Combine(root, "target"));
            TargetMustBeAnActionParameter();
            await ListToPickFromAsync();
            await ReviewAndCloseAsync(Path.Combine(root, "review"));
            await FreshAccountAsync(Path.Combine(root, "home"));
        }
        finally { Directory.Delete(root, true); }
        Console.WriteLine("PASS: the engine names the system that restarts, blocks one target instead of the whole recipe, offers a list to pick from, and lets a person review and close a repair that was cut off; fixtures only.");
    }

    private static async Task RestartWordingAsync(string? system, string named, string opening)
    {
        var bench = new Bench { State = "repairable", Act = () => new(true, true, "") { RestartRequired = true }, System = system };
        var recipe = Bench.Recipe("fixture.restart");
        Same("The repair requires a restart before it can be verified. Restart " + named + ", then run this again; KillerBench verifies it without repeating it.",
            (await bench.RunAsync(recipe)).Detail);
        Same("The earlier repair is waiting for a restart. Restart " + named + ", then run this again; KillerBench verifies it without repeating it.",
            (await bench.RunAsync(recipe)).Detail);
        bench.Boot = "boot-two";
        Same(opening + " restarted, but it isn't certain that the earlier repair worked: KillerBench found: repairable. KillerBench didn't repeat the repair, and it stays open. Review it before you try again.",
            (await bench.RunAsync(recipe)).Detail);

        var unsaved = new Bench { State = "repairable", Act = bench.Act, System = system, Store = new RestartRefusingStore() };
        Same("The repair requires a restart, but its recovery record could not be updated. Restart " + named + ", then review this repair before running it again.",
            (await unsaved.RunAsync(recipe)).Detail);
    }

    /// <summary>One recipe covers every service, so an open repair of one service must not lock out the others.</summary>
    private static async Task TargetBlocksOnlyItselfAsync(IRecipeOperationStore store)
    {
        static RecipeDefinition Service(string unit, string wait = "10") => Bench.Recipe("fixture.service", new() { ["unit"] = unit, ["wait"] = wait }) with { TargetParameter = "unit" };
        var bench = new Bench { Store = store, Act = () => new(true, false, "", "failed after the change") };
        Require((await bench.RunAsync(Service("cups.service"))).ExecutionUncertain, "A failed repair of one service stays open.");
        var again = await bench.RunAsync(Service("cups.service", wait: "60"));
        Require(again.ExecutionUncertain && again.Action is null && bench.Dispatched.Count == 1, "The same service stays blocked, also with another setting.");

        bench.Act = () => new(true, true, "") { RestartRequired = true };
        Require((await bench.RunAsync(Service("ssh.service"))).Outcome == RecipeRunOutcome.RestartRequired && bench.Dispatched.Count == 2, "Another service can still be repaired.");
        bench.Boot = "boot-two";
        bench.State = "clear";
        var finished = await bench.RunAsync(Service("ssh.service"));
        Require(finished.Outcome == RecipeRunOutcome.Repaired && bench.Dispatched.Count == 2 && !await store.IsPendingAsync(RecipeOperationIdentity.FromResolvedRecipe(Service("ssh.service"))),
            "After the restart its record is found and closed: " + finished.Detail);
        Require(await store.IsPendingAsync(RecipeOperationIdentity.FromResolvedRecipe(Service("cups.service"))), "The other record stays open.");
    }

    private static async Task TargetIsReadableInItsRecordAsync(string folder)
    {
        const string Key = "27323514A7DA9DEF809CB63375362F98153BCE5B1B31C9D8555B989D56095004";
        var identity = new RecipeOperationIdentity("fixture.service", 1, "KB-PIN", new string('A', 64)) { Target = "cups.service" };
        using var lease = await new FileRecipeOperationStore(folder).TryBeginAsync(identity) ?? throw new Exception("The store did not accept a first attempt.");
        string text = await File.ReadAllTextAsync(Path.Combine(folder, Key + ".pending.json"));
        Require(text.StartsWith("{\"Schema\":1,\"Identity\":{\"RecipeId\":\"fixture.service\",\"RecipeVersion\":1,\"Machine\":\"KB-PIN\",\"TargetHash\":\"", StringComparison.Ordinal) &&
            text.Contains("\"Target\":\"cups.service\"", StringComparison.Ordinal), "The record names what was being repaired: " + text);
    }

    private static void TargetMustBeAnActionParameter()
    {
        static bool Rejected(RecipeDefinition recipe) => RecipePackValidation.Validate(new RecipePack(1, "fixture", 1, "Fixture", "Fixture", [recipe])).Issues.Any(issue => issue.Message.Contains("Target parameter", StringComparison.Ordinal));
        var service = Bench.Recipe("fixture.service", new() { ["unit"] = "cups.service" });
        Require(!Rejected(service with { TargetParameter = "unit" }) && !Rejected(service), "A target that the action has is accepted, and so is none.");
        Require(Rejected(service with { TargetParameter = "name" }), "A target that the action doesn't have is rejected.");
        Require(Rejected(service with { TargetParameter = "unit", Action = null, Risk = RecipeRisk.ReadOnly }), "A target without an action is rejected.");
    }

    /// <summary>Three services failed. The person picks one, and only that one is repaired.</summary>
    private static async Task ListToPickFromAsync()
    {
        var service = Bench.Recipe("fixture.service", new() { ["unit"] = "${unit}" }) with
        {
            TargetParameter = "unit",
            RequiresExplicitOptions = true,
            Options = [new RecipeOption("unit", "The service to restart.") { Pattern = "[a-z]+\\.service", ChooseFrom = Bench.List() }]
        };
        var bench = new Bench { Listed = Bench.Services("cups", "ssh", "cron") };
        foreach (bool authorize in new[] { false, true })
        {
            var offer = await bench.RunAsync(service, authorize: authorize);
            Require(offer is { Outcome: RecipeRunOutcome.RepairAvailable, Action: null, Choices: { Option: "unit", Items.Count: 3 } } && offer.Choices.Items[0] == new ProbeChoice("cups.service", "cups") { Detail = "failed" } && bench.Dispatched.Count == 0,
                "Without a choice the list comes back and nothing runs: " + offer.Outcome + " " + offer.Detail);
        }

        var unlisted = await bench.RunAsync(service, new() { ["unit"] = "nginx.service" });
        Require(unlisted is { Outcome: RecipeRunOutcome.Blocked, Action: null } && bench.Dispatched.Count == 0 && unlisted.Detail.Contains("nginx.service", StringComparison.Ordinal), "A service that isn't on the list isn't touched: " + unlisted.Detail);
        bench.Listed = new(false, null, "", "The list was cut off.");
        Require(await bench.RunAsync(service) is { Outcome: RecipeRunOutcome.Unknown, Choices: null }, "A list that couldn't be read is unknown, never empty.");
        Require(await bench.RunAsync(service, new() { ["unit"] = "ssh.service" }) is { Outcome: RecipeRunOutcome.Blocked } && bench.Dispatched.Count == 0, "Nothing runs on a list that couldn't be read.");
        bench.Listed = new(true, "3", "");
        Require(await bench.RunAsync(service) is { Outcome: RecipeRunOutcome.Unknown, Choices: null }, "A problem without anything to pick is unknown.");
        bench.Listed = Bench.Services();
        Require(await bench.RunAsync(service) is { Outcome: RecipeRunOutcome.Clear, Choices: null }, "An empty list is clear.");

        bench.Listed = Bench.Services("cups", "ssh", "cron");
        bench.Act = () => new(true, true, "") { RestartRequired = true };
        Require(await bench.RunAsync(service, new() { ["unit"] = "ssh.service" }) is { Outcome: RecipeRunOutcome.RestartRequired } && bench.Dispatched is ["unit=ssh.service"], "The picked service is repaired, once.");
        bench.Boot = "boot-two";
        bench.State = "clear";
        bench.Listed = Bench.Services("cups", "cron");
        Require(await bench.RunAsync(service, new() { ["unit"] = "ssh.service" }) is { Outcome: RecipeRunOutcome.Repaired } && bench.Dispatched.Count == 1, "A finished repair is confirmed although it left the list.");

        static bool Rejected(RecipeDefinition recipe) => !RecipePackValidation.Validate(new RecipePack(1, "fixture", 1, "Fixture", "Fixture", [recipe]), new Bench().Library()).IsValid;
        Require(!Rejected(service), "A list probe is accepted.");
        Require(Rejected(service with { Options = [service.Options[0] with { ChooseFrom = Bench.List() with { Primitive = "fixture.missing" } }] }), "A list probe has to exist.");
        Require(Rejected(service with { Options = [service.Options[0] with { ChooseFrom = Bench.List() with { Expect = ExpectSpec.ClearWhenEquals("${unit}") } }] }), "The list is read before anything is chosen, so it can't depend on a choice.");
    }

    /// <summary>A repair that was cut off stays open. A person can see it, check it again and close it, and nothing is repaired on the way.</summary>
    private static async Task ReviewAndCloseAsync(string folder)
    {
        var store = new FileRecipeOperationStore(folder);
        Require(store.ListOpen().Count == 0, "Without a folder nothing is open.");
        var service = Bench.Recipe("fixture.service", new() { ["unit"] = "${unit}" }) with
        { TargetParameter = "unit", RequiresExplicitOptions = true, Options = [new RecipeOption("unit", "The service to restart.") { ChooseFrom = Bench.List() }] };
        var size = Bench.Recipe("fixture.size", new() { ["wait"] = "${wait}" }) with { RequiresExplicitOptions = true, Options = [new RecipeOption("wait", "The size.")] };
        var bench = new Bench { Store = store, Listed = Bench.Services("cups", "ssh"), Act = () => new(true, false, "", "cut off") };
        var journal = new MemoryRecipeJournal();
        var review = new RepairReview([new RecipePack(1, "fixture", 1, "Fixture", "Fixture", [service, size])], bench.Library(), journal, store);
        Dictionary<string, string> cups = new() { ["unit"] = "cups.service" };

        await bench.RunAsync(service, cups);
        var open = store.ListOpen().Single();
        Require(open is { State: OpenRepairState.NotConfirmed, InUse: false, Identity: { RecipeId: "fixture.service", Target: "cups.service" } } && open.StartedUtc > DateTimeOffset.UtcNow.AddMinutes(-1), "The open repair says what it was and when it started: " + open);
        bench.State = "clear";
        var seen = await review.CheckAsync(open);
        Require(seen.Now is { Action: null } now && now.Probes[0].Evaluation.Verdict == ProbeVerdict.Clear && bench.Dispatched.Count == 1 && store.ListOpen().Count == 1, "Checking again shows the current state, repairs nothing and closes nothing: " + seen.Detail);

        string file = Directory.GetFiles(folder, "*.pending.json").Single(), text = await File.ReadAllTextAsync(file);
        await File.WriteAllTextAsync(file, text + " ");
        Require(store.CloseReviewed(open) == CloseRepairOutcome.Changed && File.Exists(file), "A record that changed since it was looked at stays open.");
        await File.WriteAllTextAsync(file, text);
        using (new FileStream(Path.Combine(folder, open.Id + ".lock"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Require(store.ListOpen().Single().InUse && store.CloseReviewed(open) == CloseRepairOutcome.InUse && File.Exists(file), "A repair that another KillerBench is working on can't be closed.");
        Require(await review.CloseAsync(open) == CloseRepairOutcome.Closed && store.ListOpen().Count == 0 && await File.ReadAllTextAsync(Directory.GetFiles(folder, "*.reviewed").Single()) == text, "Closing keeps the record under another name.");
        Require(await review.CloseAsync(open) == CloseRepairOutcome.Changed && journal.Entries.Count(entry => entry.Stage == RecipeJournalStage.Closed && entry.RecipeId == "fixture.service" && entry.Detail.Contains(open.Id, StringComparison.Ordinal)) == 1, "A record is closed once, and the journal says so.");
        bench.State = "repairable";
        await bench.RunAsync(service, cups);
        Require(bench.Dispatched.Count == 2, "After closing, the repair can run again.");
        store.CloseReviewed(store.ListOpen().Single());

        // Older recipes keep only a fingerprint of their values, so the person has to say what they were.
        await bench.RunAsync(size, new() { ["wait"] = "10" });
        var sized = store.ListOpen().Single();
        Require(await review.CheckAsync(sized) is { Now: null } unknown && unknown.Detail.Contains("wait", StringComparison.Ordinal), "Values that aren't in the record are asked for.");
        Require(await review.CheckAsync(sized, new Dictionary<string, string> { ["wait"] = "20" }) is { Now: null }, "Other values than the repair used are refused.");
        Require(await review.CheckAsync(sized, new Dictionary<string, string> { ["wait"] = "10" }) is { Now.Probes.Count: 1 } && bench.Dispatched.Count == 3, "The right values are recognized.");
        store.CloseReviewed(sized);

        bench.Act = () => new(true, true, "") { RestartRequired = true };
        await bench.RunAsync(service, cups);
        var waiting = store.ListOpen().Single();
        bench.Boot = "boot-two";
        bench.State = "clear";
        Require(waiting.State == OpenRepairState.WaitsForRestart && await review.CheckAsync(waiting) is { Now.Outcome: RecipeRunOutcome.Repaired } && store.ListOpen().Count == 0, "Checking after the restart finishes the repair.");

        string empty = new('B', 64), damaged = new('C', 64), gone = new('D', 64);
        await File.WriteAllTextAsync(Path.Combine(folder, empty + ".pending.json"), "");
        await File.WriteAllTextAsync(Path.Combine(folder, damaged + ".pending.json"), "{\"Schema\":1,\"Identity\":\"?\"}");
        await File.WriteAllTextAsync(Path.Combine(folder, "notes.pending.json"), "not ours");
        var broken = store.ListOpen();
        Require(broken.Select(item => item.Id).SequenceEqual([empty, damaged]) && broken.All(item => item is { State: OpenRepairState.Unreadable, Identity: null }), "Damaged records are listed and other files aren't.");
        Require(await review.CheckAsync(broken[0]) is { Now: null } && broken.All(item => store.CloseReviewed(item) == CloseRepairOutcome.Closed) && store.ListOpen().Count == 0, "A damaged record can be closed too.");
        Require(await review.CheckAsync(new OpenRepair(gone, OpenRepairState.NotConfirmed) { Identity = new("fixture.gone", 1, Environment.MachineName, gone) }) is { Now: null }, "A repair this version doesn't have can't be checked.");
    }

    /// <summary>A fresh account has no folder for app data yet. The record must not end up in whatever folder the program was started in.</summary>
    private static async Task FreshAccountAsync(string home)
    {
        if (OperatingSystem.IsWindows()) return;
        Directory.CreateDirectory(home);
        string? before = Environment.GetEnvironmentVariable("HOME"), data = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        try
        {
            Environment.SetEnvironmentVariable("HOME", home);
            Environment.SetEnvironmentVariable("XDG_DATA_HOME", null);
            using var lease = await FileRecipeOperationStore.ForCurrentUser().TryBeginAsync(new("fixture.home", 1, "KB-PIN", new string('A', 64)));
            string[] records = Directory.GetFiles(home, "*.pending.json", SearchOption.AllDirectories);
            Require(records.Length == 1, "The record is in the person's own folder.");
            Require(File.GetUnixFileMode(Path.GetDirectoryName(records[0]) ?? home) == (UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute), "Only that person can look inside.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("HOME", before);
            Environment.SetEnvironmentVariable("XDG_DATA_HOME", data);
        }
    }

    /// <summary>One pretend computer: a state to observe, an action to carry out and the records it leaves.</summary>
    private sealed class Bench
    {
        public string State { get; set; } = "repairable";
        public Func<ActionResult> Act { get; set; } = () => new(true, true, "");
        public string Boot { get; set; } = "boot-one";
        public string? System { get; init; }
        public IRecipeOperationStore Store { get; init; } = new MemoryRecipeOperationStore();
        public List<string> Dispatched { get; } = [];
        /// <summary>What the list probe answers.</summary>
        public PrimitiveResult Listed { get; set; } = Services();

        public static PrimitiveResult Services(params string[] names) => new(true, names.Length.ToString(CultureInfo.InvariantCulture), "")
        { Choices = [.. names.Select(name => new ProbeChoice(name + ".service", name) { Detail = "failed" })] };

        public static ProbeSpec List() => new("fixture.list", new Dictionary<string, string>(), ExpectSpec.ClearWhenEquals("0"));

        public static RecipeDefinition Recipe(string id, Dictionary<string, string>? parameters = null) => new(id, 1, "Fixture", "Test", "fixture state",
            new ProbeSpec("fixture.state", new Dictionary<string, string>(), ExpectSpec.ClearWhenEquals("clear")))
        { Action = new ActionSpec("fixture.repair", parameters ?? []), Risk = RecipeRisk.Persistent };

        public Task<RecipeRunResult> RunAsync(RecipeDefinition recipe, Dictionary<string, string>? options = null, bool authorize = true) =>
            new RecipeRunner(Library(), new MemoryRecipeJournal(), Store).RunAsync(recipe,
                new RecipeRunOptions { AuthorizeRepair = authorize, ExplicitOptionsConfirmed = authorize, Options = options });

        public PrimitiveLibrary Library()
        {
            var library = System is null ? new PrimitiveLibrary("Fixture") { BootIdentity = () => Boot } : new PrimitiveLibrary("Fixture") { SystemName = System, BootIdentity = () => Boot };
            return library.AddProbe(new Probe("fixture.state", () => new(true, State, ""))).AddProbe(new Probe("fixture.list", () => Listed)).AddAction(new RepairAction(this));
        }

        private sealed class Probe(string name, Func<PrimitiveResult> observe) : IProbePrimitive
        {
            public string Name => name;
            public IReadOnlyList<PrimitiveParameter> Parameters => [];
            public Task<PrimitiveResult> ObserveAsync(IReadOnlyDictionary<string, string> parameters, TimeSpan timeout, CancellationToken token) => Task.FromResult(observe());
        }

        private sealed class RepairAction(Bench bench) : IActionPrimitive
        {
            public string Name => "fixture.repair";
            public IReadOnlyList<PrimitiveParameter> Parameters => [new("unit", false, "The service."), new("wait", false, "The setting.")];
            public RecipeRisk Risk => RecipeRisk.Persistent;
            public bool RequiresElevation => false;
            public Task<ActionResult> ExecuteAsync(IReadOnlyDictionary<string, string> parameters, TimeSpan timeout, IProgress<string>? progress, CancellationToken token)
            {
                bench.Dispatched.Add(string.Join(",", parameters.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Key + "=" + pair.Value)));
                return Task.FromResult(bench.Act());
            }
        }
    }

    /// <summary>A store on a disk that fails exactly when the restart is to be written down.</summary>
    private sealed class RestartRefusingStore : IRecipeOperationStore
    {
        public Task<IRecipeOperationLease?> TryBeginAsync(RecipeOperationIdentity identity, CancellationToken token = default) => Task.FromResult<IRecipeOperationLease?>(new Lease());
        public Task<bool> IsPendingAsync(RecipeOperationIdentity identity, CancellationToken token = default) => Task.FromResult(false);
        public Task<IRecipeRestartRecovery?> TryOpenRestartRecoveryAsync(RecipeOperationIdentity identity, CancellationToken token = default) => Task.FromResult<IRecipeRestartRecovery?>(null);

        private sealed class Lease : IRecipeOperationLease
        {
            public Task CompleteAsync(CancellationToken token = default) => Task.CompletedTask;
            public Task RecordRestartRequiredAsync(string? bootIdentity, IReadOnlyDictionary<string, string> recoveryParameters, CancellationToken token = default) => throw new IOException("Simulated full disk.");
            public void Dispose() { }
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void Same(string expected, string actual)
    {
        if (!string.Equals(expected, actual, StringComparison.Ordinal)) throw new Exception("Expected: " + expected + "\nActual:   " + actual);
    }
}
