using System.Security.Cryptography;
using System.Text.Json;

namespace KillerBench.Engine.Linux;

/// <summary>Carries out one request that was read and found to be right. It believes nothing the window found and looks again by itself.</summary>
public sealed class HelperTasks(ILinuxSystem system, string folder)
{
    private readonly FileRecipeOperationStore store = new(Path.Combine(folder, "records"));
    private readonly FileRecipeJournal journal = new(Path.Combine(folder, "journal.jsonl"));

    public async Task<HelperReply> RunAsync(HelperRequest request, IProgress<HelperReply> progress, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(progress);
        try
        {
            return request.Task switch
            {
                HelperTask.Deeper => new(HelperReplyKind.Scan) { Scan = await LinuxScan.RunAsync([.. (request.Checks ?? []).Select(name => LinuxChecks.Find(name) ?? throw new HelperRefusedException(Exact("There is no check with this name.")))], system, token: token).ConfigureAwait(false) },
                HelperTask.Records => new(HelperReplyKind.Records) { Records = Open() },
                HelperTask.Review => await ReviewAsync(request, token).ConfigureAwait(false),
                HelperTask.Close => await CloseAsync(request, token).ConfigureAwait(false),
                HelperTask.Preview => new(HelperReplyKind.Preview) { Preview = await PreviewAsync(request, token).ConfigureAwait(false) },
                HelperTask.Repair => await RepairAsync(request, progress, token).ConfigureAwait(false),
                _ => HelperReply.Refused(Exact("The helper doesn't know this task."))
            };
        }
        catch (HelperRefusedException refused) { return HelperReply.Refused(Phrase.From(refused.Message)); }
    }

    private RepairReview Review() => new([LinuxRepairs.Pack(system)], LinuxRepairs.Library(system), journal, store);

    internal IReadOnlyList<RecordAnswer> Open() => [.. store.ListOpen().Select(repair => new RecordAnswer(repair.Id, repair.State, repair.Fingerprint, repair.InUse) { Repair = repair.Identity?.RecipeId, Target = repair.Identity?.Target, StartedUtc = repair.StartedUtc })];

    private OpenRepair Record(HelperRequest request) => store.ListOpen().FirstOrDefault(repair => repair.Id == request.Record) ?? throw new HelperRefusedException($"This record isn't open anymore.");

    // Looks at an open repair again. Its record is open because the proof was missing, so the proof is what counts now, and not the first look.
    private async Task<HelperReply> ReviewAsync(HelperRequest request, CancellationToken token)
    {
        var record = Record(request);
        RepairReviewResult seen;
        try { seen = await Review().CheckAsync(record, token: token).ConfigureAwait(false); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { throw NoRecord(error); }
        var (status, text) = (CheckStatus.Incomplete, seen.Detail);
        if (seen.Now is { Outcome: RecipeRunOutcome.Repaired }) status = CheckStatus.Healthy;
        // While it waits for a restart, what is seen now can still change.
        else if (seen.Now is not null && record.State != OpenRepairState.WaitsForRestart && record.Identity is { } identity && LinuxRepairs.Find(identity.RecipeId) is { } repair)
        {
            var proof = new RepairProbe(repair.Id, [], (target, stop) => repair.Steps.Proof(system, target ?? "", stop));
            var found = await proof.ObserveAsync(identity.Target is { } target ? new Dictionary<string, string> { ["target"] = target } : [], repair.Patience, token).ConfigureAwait(false);
            var evaluation = Expectation.Evaluate(LinuxCheck.Expect(), found);
            status = LinuxScan.StatusOf(found, evaluation);
            text = status == CheckStatus.Incomplete ? found.Error ?? evaluation.Detail : evaluation.Detail;
        }
        // A repair that waited for a restart and is proven now is closed by the look itself, so what is still open comes after it.
        return new(HelperReplyKind.Review) { Text = text, Status = status, Records = [.. Open().Where(open => open.Id == request.Record)] };
    }

    private async Task<HelperReply> CloseAsync(HelperRequest request, CancellationToken token)
    {
        var record = Record(request) with { Fingerprint = request.Fingerprint ?? throw new HelperRefusedException(Exact("That isn't the name of a repair record.")) };
        try { return new(HelperReplyKind.Closed) { Closed = await Review().CloseAsync(record, token).ConfigureAwait(false) }; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { throw NoRecord(error); }
    }

    // Without anything picked yet, it lists what can be.
    private async Task<RepairPreview> PreviewAsync(HelperRequest request, CancellationToken token)
    {
        var options = request.Options ?? [];
        Offered(request, picked: options.Count > 0);
        var repair = Named(request);
        if (!LinuxRepairs.OnlyRootLooks(repair, system)) throw new HelperRefusedException(Exact("This repair can be looked at without root."));
        return await RepairPreview.LookAsync(repair.Id, options, system, token).ConfigureAwait(false);
    }

    private static LinuxRepair Named(HelperRequest request) => request.Repair is { } id && LinuxRepairs.Find(id) is { } repair ? repair : throw new HelperRefusedException(Exact("There is no repair with this name."));

    private RecipeDefinition Offered(HelperRequest request, bool picked)
    {
        var repair = Named(request);
        if (repair.Personal && system.IsRoot) throw new HelperRefusedException(RepairHands.NotForRoot);
        if (!LinuxRepairs.IsOffered(repair, system)) throw new HelperRefusedException($"This repair wasn't tried on this system, so KillerBench doesn't offer it here.");
        var recipe = LinuxRepairs.Pack(system).Recipes.Single(recipe => recipe.Id == repair.Id);
        var problems = picked ? RecipeOptions.Resolve(recipe, request.Options ?? [], out _) : [];
        return problems.Count > 0 ? throw new HelperRefusedException(Sentences(problems)) : recipe;
    }

    private async Task<HelperReply> RepairAsync(HelperRequest request, IProgress<HelperReply> progress, CancellationToken token)
    {
        var recipe = Offered(request, picked: true);
        var options = request.Options ?? [];

        // Closed by the folder and not by a umask, because every tool that the helper starts would take the umask over.
        try
        {
            if (OperatingSystem.IsWindows()) Directory.CreateDirectory(folder);
            else Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { throw NoRecord(error); }
        string gate = Path.Combine(folder, "busy.lock");
        FileStream busy;
        try { busy = new FileStream(gate, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { throw IsHeld(gate) ? new HelperRefusedException(HelperJob.Busy) : NoRecord(error); }
        using (busy)
        {
            progress.Report(new(HelperReplyKind.Started));
            RecipeRunResult result;
            try
            {
                result = await new RecipeRunner(LinuxRepairs.Library(system), journal, store).RunAsync(recipe, new()
                {
                    AuthorizeRepair = true,
                    Elevated = system.IsRoot,
                    Options = options,
                    ExplicitOptionsConfirmed = true,
                    StillConfirmed = found => RepairPreview.Fingerprint(recipe, options, found) == request.Confirmed,
                    Progress = new Said(progress)
                }, token).ConfigureAwait(false);
            }
            // Only what is written before the repair starts fails like this. Afterwards the runner answers with a result.
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { throw NoRecord(error); }
            return new(HelperReplyKind.Repair) { Repair = new(recipe.Id, result.Outcome, result.Detail, result.ExecutionUncertain) { OpenBefore = result is { ExecutionUncertain: true, Outcome: not RecipeRunOutcome.Canceled, Action: not { Dispatched: true } } } };
        }

        // Reading works on a disk that is read-only now, and fails only while somebody else has the lock.
        static bool IsHeld(string gate)
        {
            try
            {
                using var read = new FileStream(gate, FileMode.Open, FileAccess.Read, FileShare.Read);
                return false;
            }
            catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException or UnauthorizedAccessException) { return false; }
            catch (IOException) { return true; }
        }
    }

    private static HelperRefusedException NoRecord(Exception error) => new(Sentences($"The record of the repair can't be written, so nothing was changed.", Exact(error.Message)));

    private sealed class Said(IProgress<HelperReply> progress) : IProgress<string>
    {
        public void Report(string value) => progress.Report(new(HelperReplyKind.Progress) { Text = value });
    }
}

/// <summary>What a repair would do here, looked up without changing anything. The confirmation stands for exactly this finding.</summary>
public sealed record RepairPreview(RecipeRunOutcome Outcome, string Detail)
{
    public string? Confirmation { get; init; }
    /// <summary>What a person can do about it by hand.</summary>
    public string? Next { get; init; }
    /// <summary>What there is to pick, as long as nothing was picked. Null when this repair needs no choice or already has it.</summary>
    public IReadOnlyList<ProbeChoice>? Choices { get; init; }
    /// <summary>Everything that will change, where the repair knows it beforehand. The confirmation covers all of it.</summary>
    public IReadOnlyList<ProbeChoice>? Changes { get; init; }

    public static async Task<RepairPreview> LookAsync(string id, IReadOnlyDictionary<string, string> options, ILinuxSystem system, CancellationToken token = default)
    {
        var repair = LinuxRepairs.Find(id) ?? throw new ArgumentException("There is no repair named " + id + ".", nameof(id));
        var recipe = LinuxRepairs.Pack(system).Recipes.Single(recipe => recipe.Id == id);
        // Without the permission to repair, the runner only looks. The records belong to root, so an open one shows when the helper is asked.
        var look = await new RecipeRunner(LinuxRepairs.Library(system), new MemoryRecipeJournal(), new MemoryRecipeOperationStore()).RunAsync(recipe, new() { Options = options }, token).ConfigureAwait(false);
        bool offered = look is { Outcome: RecipeRunOutcome.RepairAvailable, Choices: null, Probes.Count: > 0 };
        string? next = look.Probes.Count > 0 ? look.Probes[^1].Result.Next : null;
        return new(look.Outcome, look.Probes.Count > 0 ? look.Probes[^1].Evaluation.Detail : look.Detail) { Next = next ?? (offered ? LinuxRepairs.Yourself(repair, system, options) : null), Choices = look.Choices?.Items,
            Changes = offered && (repair.Choice is null || repair.Steps.LookAt is not null) && look.Probes[^1].Result.Choices is { Count: > 0 } changes ? changes : null,
            Confirmation = offered ? Fingerprint(recipe, options, look.Probes[^1].Result) : null };
    }

    /// <summary>Covers the repair, what it was given and every single thing that was found, but not the wording.</summary>
    internal static string Fingerprint(RecipeDefinition recipe, IReadOnlyDictionary<string, string> options, PrimitiveResult found)
    {
        string[] parts = [recipe.Id, recipe.Version.ToString(System.Globalization.CultureInfo.InvariantCulture), "options", .. options.OrderBy(option => option.Key, StringComparer.Ordinal).SelectMany(option => new[] { option.Key, option.Value }),
            "found", found.Value ?? "", .. (found.Choices ?? []).Select(item => item.Value)];
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(parts, HelperJson.Default.StringArray)));
    }
}

/// <summary>The checks that say more when root asks, and how the two answers come together.</summary>
public static class DeeperLook
{
    public static bool Needs(string check) => check is not null && LinuxChecks.Find(check) is { Access: not CheckAccess.Anyone };

    /// <summary>The checks of a scan that root is asked about, all of them with one password.</summary>
    public static string[] In(ScanResult own)
    {
        ArgumentNullException.ThrowIfNull(own);
        return [.. own.Checks.Select(check => check.Id).Where(Needs)];
    }

    /// <summary>True when this account couldn't get the answer and root may.</summary>
    public static bool IsClosed(CheckResult check) => check is { Status: CheckStatus.Incomplete } && Needs(check.Id);

    /// <summary>The checks where this account's own answer counts beside root's. In a scan from earlier it has to be read again first, or something that was put right since comes back as a problem.</summary>
    public static string[] Again(ScanResult own, ScanResult root)
    {
        ArgumentNullException.ThrowIfNull(own);
        ArgumentNullException.ThrowIfNull(root);
        return [.. own.Checks.Where(check => root.Checks.FirstOrDefault(deeper => deeper.Id == check.Id) is { } deeper && (check.Status == CheckStatus.Problem || deeper.Status == CheckStatus.Incomplete)).Select(check => check.Id)];
    }

    /// <summary>A scan with the answers of root in it.</summary>
    public static ScanResult Merge(ScanResult own, ScanResult root)
    {
        ArgumentNullException.ThrowIfNull(own);
        ArgumentNullException.ThrowIfNull(root);
        return own with { Elapsed = own.Elapsed + root.Elapsed, Checks = [.. own.Checks.Select(check => root.Checks.FirstOrDefault(deeper => deeper.Id == check.Id) is { } deeper ? Merge(check, deeper) : check)] };
    }

    /// <summary>Root sees the whole computer and nothing of the person's own. So a problem that the person has stays, and an answer that root doesn't have changes nothing.</summary>
    public static CheckResult Merge(CheckResult own, CheckResult root)
    {
        ArgumentNullException.ThrowIfNull(own);
        ArgumentNullException.ThrowIfNull(root);
        if (root.Status == CheckStatus.Incomplete || own.Status == CheckStatus.Problem && root.Status != CheckStatus.Problem) return own;
        return own.Status == CheckStatus.Problem ? root with { Items = [.. root.Items.UnionBy(own.Items, item => (item.Value, item.Detail))], Repairs = [.. root.Repairs.Union(own.Repairs, StringComparer.Ordinal)] } : root;
    }
}
