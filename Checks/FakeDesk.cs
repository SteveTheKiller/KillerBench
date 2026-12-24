using System.IO;

/// <summary>
/// A desk on which nothing is real. The packs and the problems are the shipped ones, every probe answers from the test, and an
/// action only writes down that it was asked. What a test doesn't answer is unavailable, never healthy.
/// </summary>
internal sealed class FakeDesk : IDisposable
{
    private readonly List<string> seen = [], changed = [];

    internal FakeDesk(Func<string, string, PrimitiveResult?>? answer = null)
    {
        Answer = answer ?? ((_, _) => null);
        Desk = new(WindowsPacks.All(), WindowsSymptomCatalog.Build(), Fake(WindowsPrimitiveLibrary.Create()), Fake(WindowsRepairLists.Create()),
            new FileRecipeOperationStore(Folder), _ => new MemoryRecipeJournal(), () => Elevated, () => OtherAccount);
    }

    private PrimitiveLibrary Fake(PrimitiveLibrary real)
    {
        var library = new PrimitiveLibrary(real.Platform) { SystemName = real.SystemName, BootIdentity = () => Boot };
        foreach (var probe in real.Probes) library.AddProbe(new Probe(this, probe));
        foreach (var action in real.Actions) library.AddAction(new Action(this, action));
        return library;
    }

    public void Dispose() { if (Directory.Exists(Folder)) Directory.Delete(Folder, true); }

    /// <summary>Where this desk keeps its open repairs.</summary>
    internal string Folder { get; } = Path.Combine(Path.GetTempPath(), "KillerBench-desk-" + Guid.NewGuid().ToString("N"));

    /// <summary>Gets the name of the probe and its values, such as "service.check" and "Spooler".</summary>
    internal Func<string, string, PrimitiveResult?> Answer { get; set; }
    internal Func<string, string, ActionResult>? Change { get; set; }
    internal string Boot { get; set; } = "boot-1";
    internal bool Elevated { get; set; }
    internal bool OtherAccount { get; set; }
    internal RecipeDesk Desk { get; }
    internal IReadOnlyList<string> Seen { get { lock (seen) return [.. seen]; } }
    internal IReadOnlyList<string> Changed { get { lock (changed) return [.. changed]; } }

    internal static PrimitiveResult Says(string value, string detail) => new(true, value, detail) { Detail = detail };

    private static string Values(IReadOnlyDictionary<string, string> parameters) => string.Join(",", parameters.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Value));

    private sealed class Probe(FakeDesk desk, IProbePrimitive real) : IProbePrimitive
    {
        public string Name => real.Name;
        public IReadOnlyList<PrimitiveParameter> Parameters => real.Parameters;

        public Task<PrimitiveResult> ObserveAsync(IReadOnlyDictionary<string, string> parameters, TimeSpan timeout, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            string values = Values(parameters);
            lock (desk.seen) desk.seen.Add(Name + " " + values);
            return Task.FromResult(desk.Answer(Name, values) ?? PrimitiveResult.Unavailable("This test doesn't answer that."));
        }
    }

    private sealed class Action(FakeDesk desk, IActionPrimitive real) : IActionPrimitive
    {
        public string Name => real.Name;
        public IReadOnlyList<PrimitiveParameter> Parameters => real.Parameters;
        public RecipeRisk Risk => real.Risk;
        public bool RequiresElevation => real.RequiresElevation;

        public Task<ActionResult> ExecuteAsync(IReadOnlyDictionary<string, string> parameters, TimeSpan timeout, IProgress<string>? progress, CancellationToken token)
        {
            string values = Values(parameters);
            lock (desk.changed) desk.changed.Add(Name + " " + values);
            return Task.FromResult(desk.Change?.Invoke(Name, values) ?? new ActionResult(true, true, "Done by the test."));
        }
    }
}
