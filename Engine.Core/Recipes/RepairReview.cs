namespace KillerBench.Engine.Core.Recipes;

/// <summary>Why a repair record is still open.</summary>
public enum OpenRepairState { NotConfirmed, WaitsForRestart, Unreadable }

public enum CloseRepairOutcome { Closed, Changed, InUse }

/// <summary>A repair that was started and never confirmed. While it is open, the same repair doesn't run again.</summary>
public sealed record OpenRepair(string Id, OpenRepairState State)
{
    /// <summary>What was being repaired. Null when the record is damaged.</summary>
    public RecipeOperationIdentity? Identity { get; init; }
    public DateTimeOffset? StartedUtc { get; init; }
    /// <summary>True while another KillerBench holds the record. False doesn't prove that a tool it started has ended.</summary>
    public bool InUse { get; init; }
    /// <summary>Fingerprint of the record as it was read, so that only the record someone looked at can be closed.</summary>
    public string Fingerprint { get; init; } = "";
}

/// <summary>What an open repair looks like now. Now is null when it couldn't be checked, and Detail says why.</summary>
public sealed record RepairReviewResult(OpenRepair Repair, string Detail)
{
    public RecipeRunResult? Now { get; init; }
}

/// <summary>Checks an open repair again without repairing anything. Closing is a separate step and always a person's decision.</summary>
public sealed class RepairReview(IReadOnlyList<RecipePack> packs, PrimitiveLibrary library, IRecipeJournal journal, FileRecipeOperationStore store)
{
    /// <summary>Runs the repair's own check. A repair that waited for a restart is confirmed and closed by it, exactly as if it had been started again.</summary>
    public async Task<RepairReviewResult> CheckAsync(OpenRepair repair, IReadOnlyDictionary<string, string>? options = null, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(repair);
        if (repair.Identity is not { } identity)
            return new(repair, (Phrase)$"The record is damaged, so what it was repairing is unknown.");
        if (!string.Equals(identity.Machine, Environment.MachineName, StringComparison.Ordinal))
            return new(repair, (Phrase)$"The record belongs to another computer, so it can't be checked here.");
        if (packs.SelectMany(pack => pack.Recipes).FirstOrDefault(recipe => recipe.Id == identity.RecipeId) is not { Action: { } action } recipe)
            return new(repair, (Phrase)$"This version of KillerBench doesn't have that repair, so it can't be checked.");

        var values = new Dictionary<string, string>(options ?? new Dictionary<string, string>(), StringComparer.Ordinal);
        if (identity.Target is { } target && recipe.TargetParameter is { } parameter && RecipeOptions.OnlyReference(action.Parameters.GetValueOrDefault(parameter)) is { } option)
            values.TryAdd(option, target);
        var problems = RecipeOptions.Resolve(recipe, values, out var resolved);
        if (problems.Count > 0)
            return new(repair, Sentences($"The record doesn't show what the repair was given, so that has to be entered again.", Sentences(problems)));
        var entered = RecipeOperationIdentity.FromResolvedRecipe(RecipeOptions.Apply(recipe, resolved));
        // A named target already says what was repaired. Without one, only the right values can lead to the right check.
        if (identity.Target is null && entered.TargetHash != identity.TargetHash)
            return new(repair, entered.RecipeVersion == identity.RecipeVersion ? (Phrase)$"The repair was started with other values than these."
                : (Phrase)$"The repair was started with other values than these, or by a version of KillerBench that did it differently.");

        var now = await new RecipeRunner(library, journal, store).RunAsync(recipe, new RecipeRunOptions { Options = values }, token).ConfigureAwait(false);
        return new(repair, now.Outcome == RecipeRunOutcome.Repaired || now.Probes.Count == 0 ? now.Detail : now.Probes[^1].Evaluation.Detail) { Now = now };
    }

    /// <summary>Closes a record because a person decided to, and writes that decision into the journal. Afterwards the same repair can run again.</summary>
    public async Task<CloseRepairOutcome> CloseAsync(OpenRepair repair, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(repair);
        token.ThrowIfCancellationRequested();
        var outcome = store.CloseReviewed(repair);
        if (outcome != CloseRepairOutcome.Closed) return outcome;
        try
        {
            await journal.RecordAsync(new(DateTimeOffset.UtcNow, repair.Identity?.RecipeId ?? "damaged-record", repair.Identity?.RecipeVersion ?? 0, RecipeJournalStage.Closed,
                "Closed after a review without repairing anything. Record: " + repair.Id), CancellationToken.None).ConfigureAwait(false);
        }
        // Such as on a full disk. The record is closed already, and its file is kept with a name that says so.
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        return outcome;
    }
}
