using System.IO;
using KillerBench.Engine.Core.Primitives;
using KillerBench.Engine.Core.Recipes;

/// <summary>What the small engine does for every system: how it words a restart. Uses only Engine.Core, so it runs on Linux too.</summary>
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
        }
        finally { Directory.Delete(root, true); }
        Console.WriteLine("PASS: the engine names the system that restarts; fixtures only.");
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
        Same(opening + " restarted, but verification did not confirm the earlier repair: Observed value 'repairable'. The action was not repeated and the record stays open; review before retrying.",
            (await bench.RunAsync(recipe)).Detail);

        var unsaved = new Bench { State = "repairable", Act = bench.Act, System = system, Store = new RestartRefusingStore() };
        Same("The repair requires a restart, but its recovery record could not be updated. Restart " + named + ", then review this repair before running it again.",
            (await unsaved.RunAsync(recipe)).Detail);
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

        public static RecipeDefinition Recipe(string id, Dictionary<string, string>? parameters = null) => new(id, 1, "Fixture", "Test", "fixture state",
            new ProbeSpec("fixture.state", new Dictionary<string, string>(), ExpectSpec.ClearWhenEquals("clear")))
        { Action = new ActionSpec("fixture.repair", parameters ?? []), Risk = RecipeRisk.Persistent };

        public Task<RecipeRunResult> RunAsync(RecipeDefinition recipe, Dictionary<string, string>? options = null, bool authorize = true) =>
            new RecipeRunner(Library(), new MemoryRecipeJournal(), Store).RunAsync(recipe,
                new RecipeRunOptions { AuthorizeRepair = authorize, ExplicitOptionsConfirmed = authorize, Options = options, BootIdentity = () => Boot });

        private PrimitiveLibrary Library()
        {
            var library = System is null ? new PrimitiveLibrary("Fixture") : new PrimitiveLibrary("Fixture") { SystemName = System };
            return library.AddProbe(new StateProbe(this)).AddAction(new RepairAction(this));
        }

        private sealed class StateProbe(Bench bench) : IProbePrimitive
        {
            public string Name => "fixture.state";
            public IReadOnlyList<PrimitiveParameter> Parameters => [];
            public Task<PrimitiveResult> ObserveAsync(IReadOnlyDictionary<string, string> parameters, TimeSpan timeout, CancellationToken token) =>
                Task.FromResult(new PrimitiveResult(true, bench.State, ""));
        }

        private sealed class RepairAction(Bench bench) : IActionPrimitive
        {
            public string Name => "fixture.repair";
            public IReadOnlyList<PrimitiveParameter> Parameters => [];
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

    private static void Same(string expected, string actual)
    {
        if (!string.Equals(expected, actual, StringComparison.Ordinal)) throw new Exception("Expected: " + expected + "\nActual:   " + actual);
    }
}
