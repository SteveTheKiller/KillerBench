using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using KillerBench.Engine.Core.Primitives;
using KillerBench.Engine.Core.Recipes;

/// <summary>
/// Pins what version 1.2.1 writes to disk, captured from that version. A repair that waits for a restart is found by a
/// fingerprint of its saved text, so one changed character would lose the record. Uses only Engine.Core, so it runs on every system.
/// </summary>
internal static class RecipeRecordFormatChecks
{
    private const string Key = "FC1847E459FEBAD7AB009E4A8ADF500004AF2A47BB99F736291302106CC727D8";
    private const string PlainTarget = "9DCC17307F8EE9702B0835D550A694B120FAF3A90DD6A25A1C76CED29E6D13E4";
    private const string Identity = "\"Identity\":{\"RecipeId\":\"fixture.restart\",\"RecipeVersion\":3,\"Machine\":\"KB-PIN\",\"TargetHash\":\"AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA\",\"Key\":\"" + Key + "\"}";

    internal static async Task RunAsync(string scratch)
    {
        string root = Path.Combine(scratch, "recipe-records-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            Fingerprints();
            await RecordsAsync(Path.Combine(root, "records"));
            await JournalAsync(Path.Combine(root, "journal.jsonl"));
            await FinishesEarlierRepairAsync(Path.Combine(root, "earlier"));
            PackDefaults();
        }
        finally { Directory.Delete(root, true); }
        Console.WriteLine("PASS: saved repair records, their fingerprints and the journal are byte for byte what 1.2.1 writes, and a repair 1.2.1 left waiting for a restart is finished without repeating it.");
    }

    private static void Fingerprints()
    {
        Same(Key, Pinned().Key, "The fingerprint that names a saved record");
        Same(PlainTarget, RecipeOperationIdentity.FromResolvedRecipe(Recipe([])).TargetHash, "The target of an action without parameters");
        Same("CF57F9D11AF6EB3527496AAEBAFC3583B7A164F4D7C69F58DE4DB32320E0BAF3", RecipeOperationIdentity.FromResolvedRecipe(Recipe(new()
        {
            ["zeta"] = "Z\u00FCrich & <b> 'q' \"d\" \\ + `",
            ["alpha"] = ""
        }) with { Version = 2 }).TargetHash, "The target of an action with unusual parameters");
    }

    private static async Task RecordsAsync(string root)
    {
        var identity = Pinned();
        string file = Path.Combine(root, Key + ".pending.json");
        using (var lease = await new FileRecipeOperationStore(root).TryBeginAsync(identity) ?? throw new Exception("The store did not accept a first attempt."))
        {
            Same("{\"Schema\":1," + Identity + ",\"PreparedUtc\":\"TIME\"}", Record(file), "The record of a started repair");
            await lease.RecordRestartRequiredAsync("boot-one", new Dictionary<string, string> { ["since"] = "2026-12-23T08:00:00Z", ["odd"] = "\u00E9+<" });
            Same("{\"Schema\":2," + Identity + ",\"PreparedUtc\":\"TIME\",\"RestartRequiredBootIdentity\":\"boot-one\",\"RecoveryParameters\":{\"since\":\"2026-12-23T08:00:00Z\",\"odd\":\"\\u00E9\\u002B\\u003C\"}}",
                Record(file), "The record of a repair that waits for a restart");
            await lease.RecordRestartRequiredAsync(null, new Dictionary<string, string>());
            Same("{\"Schema\":2," + Identity + ",\"PreparedUtc\":\"TIME\",\"RestartRequiredBootIdentity\":null,\"RecoveryParameters\":{}}",
                Record(file), "The record without a boot identity");
        }
    }

    private static async Task JournalAsync(string file)
    {
        var journal = new FileRecipeJournal(file);
        var time = new DateTimeOffset(2026, 12, 23, 8, 0, 0, TimeSpan.Zero);
        await journal.RecordAsync(new(time, "fixture.restart", 3, RecipeJournalStage.Dispatched, "Z\u00FCrich & <b> 'q' \"d\" \\ +"), CancellationToken.None);
        await journal.RecordAsync(new(time.AddSeconds(1), "fixture.restart", 3, RecipeJournalStage.Completed, "done") { Raw = "raw\ttext" }, CancellationToken.None);
        Same("{\"TimestampUtc\":\"2026-12-23T08:00:00+00:00\",\"RecipeId\":\"fixture.restart\",\"RecipeVersion\":3,\"Stage\":\"Dispatched\",\"Detail\":\"Z\\u00FCrich \\u0026 \\u003Cb\\u003E \\u0027q\\u0027 \\u0022d\\u0022 \\\\ \\u002B\",\"Raw\":null}\n" +
            "{\"TimestampUtc\":\"2026-12-23T08:00:01+00:00\",\"RecipeId\":\"fixture.restart\",\"RecipeVersion\":3,\"Stage\":\"Completed\",\"Detail\":\"done\",\"Raw\":\"raw\\ttext\"}\n",
            await File.ReadAllTextAsync(file), "The journal");
    }

    /// <summary>The text is a 1.2.1 record with this computer's name in it. Nothing in it comes from the code under test.</summary>
    private static async Task FinishesEarlierRepairAsync(string root)
    {
        Directory.CreateDirectory(root);
        string machine = Environment.MachineName;
        string key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("{\"RecipeId\":\"fixture.restart\",\"Machine\":\"" + machine + "\"}")));
        string file = Path.Combine(root, key + ".pending.json");
        await File.WriteAllTextAsync(file, "{\"Schema\":2,\"Identity\":{\"RecipeId\":\"fixture.restart\",\"RecipeVersion\":3,\"Machine\":\"" + machine + "\",\"TargetHash\":\"" + PlainTarget +
            "\",\"Key\":\"" + key + "\"},\"PreparedUtc\":\"2026-12-20T16:49:57.9222443+00:00\",\"RestartRequiredBootIdentity\":\"boot-one\",\"RecoveryParameters\":{}}");
        int dispatches = 0;
        var library = new PrimitiveLibrary("Fixture").AddProbe(new ClearProbe()).AddAction(new CountedAction(() => dispatches++));
        Task<RecipeRunResult> Run(string boot) => new RecipeRunner(library, new MemoryRecipeJournal(), new FileRecipeOperationStore(root))
            .RunAsync(Recipe([]), new RecipeRunOptions { AuthorizeRepair = true, BootIdentity = () => boot });
        var before = await Run("boot-one");
        Require(before.Outcome == RecipeRunOutcome.Unknown && before.ExecutionUncertain && File.Exists(file), "Before the restart the earlier repair stays open: " + before.Outcome);
        var after = await Run("boot-two");
        Require(after.Outcome == RecipeRunOutcome.Repaired && dispatches == 0 && !File.Exists(file), "After the restart the earlier repair is verified and closed: " + after.Outcome + " " + after.Detail);
    }

    private static void PackDefaults()
    {
        const string Minimal = "{\"SchemaVersion\":1,\"Id\":\"fixture\",\"Revision\":1,\"Platform\":\"Fixture\",\"Title\":\"T\",\"Recipes\":[{\"Id\":\"fixture.restart\",\"Version\":1,\"Title\":\"T\",\"Area\":\"A\",\"VerificationScope\":\"V\"," +
            "\"Detect\":{\"Primitive\":\"fixture.state\",\"Parameters\":{},\"Expect\":{\"Clauses\":[{\"Operator\":\"any\",\"Value\":\"\",\"Verdict\":\"Clear\"}]}}}]}";
        var recipe = RecipePackJson.Deserialize(Minimal).Recipes.Single();
        Require(recipe.InspectionTimeout == TimeSpan.FromMinutes(5) && recipe.ExecutionTimeout == TimeSpan.FromMinutes(30) && recipe.Risk == RecipeRisk.ReadOnly && recipe.Limitations == "" &&
            recipe is { Symptoms.Count: 0, Dependencies.Count: 0, Preconditions.Count: 0, Options.Count: 0 }, "A pack that leaves values out keeps their defaults.");
        foreach (string rejected in new[] { Minimal.Replace("\"Title\":\"T\",\"Recipes\"", "\"Title\":\"T\",\"Extra\":1,\"Recipes\""), Minimal.Replace("\"Revision\":1", "\"Revision\":1,\"Revision\":2"), Minimal.Replace("\"Clear\"", "\"Fine\"") })
        {
            Require(rejected != Minimal, "The fixture must differ.");
            try { RecipePackJson.Deserialize(rejected); }
            catch (InvalidDataException) { continue; }
            throw new Exception("A pack with an unknown, repeated or invalid value was accepted.");
        }
    }

    private static RecipeOperationIdentity Pinned() => new("fixture.restart", 3, "KB-PIN", new string('A', 64));

    private static RecipeDefinition Recipe(Dictionary<string, string> parameters) => new("fixture.restart", 3, "Restart fixture", "Test", "fixture state",
        new ProbeSpec("fixture.state", new Dictionary<string, string>(), ExpectSpec.ClearWhenEquals("clear")))
    { Action = new ActionSpec("fixture.repair", parameters), Risk = RecipeRisk.Persistent };

    /// <summary>The saved text with its one changing value, the time, replaced after checking that it is a time.</summary>
    private static string Record(string file)
    {
        string text = Encoding.UTF8.GetString(File.ReadAllBytes(file));
        var time = Regex.Match(text, "\"PreparedUtc\":\"([^\"]+)\"");
        Require(time.Success && DateTimeOffset.TryParseExact(time.Groups[1].Value, "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz", CultureInfo.InvariantCulture, DateTimeStyles.None, out _), "The record holds the time it was prepared: " + text);
        return text.Replace(time.Groups[1].Value, "TIME", StringComparison.Ordinal);
    }

    private sealed class ClearProbe : IProbePrimitive
    {
        public string Name => "fixture.state";
        public IReadOnlyList<PrimitiveParameter> Parameters => [];
        public Task<PrimitiveResult> ObserveAsync(IReadOnlyDictionary<string, string> parameters, TimeSpan timeout, CancellationToken token) =>
            Task.FromResult(new PrimitiveResult(true, "clear", ""));
    }

    private sealed class CountedAction(Action dispatched) : IActionPrimitive
    {
        public string Name => "fixture.repair";
        public IReadOnlyList<PrimitiveParameter> Parameters => [];
        public RecipeRisk Risk => RecipeRisk.Persistent;
        public bool RequiresElevation => false;
        public Task<ActionResult> ExecuteAsync(IReadOnlyDictionary<string, string> parameters, TimeSpan timeout, IProgress<string>? progress, CancellationToken token)
        {
            dispatched();
            return Task.FromResult(new ActionResult(true, true, ""));
        }
    }

    private static void Same(string expected, string actual, string what)
    {
        if (!string.Equals(expected, actual, StringComparison.Ordinal)) throw new Exception(what + " changed.\nExpected: " + expected + "\nActual:   " + actual);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
