using System.Text.Json.Serialization;
using KillerBench.Engine.Infrastructure;

namespace KillerBench.Engine.Core.Recipes;

public sealed record ProbeOutcome(string Role, ProbeSpec Probe, PrimitiveResult Result, Expectation.Evaluation Evaluation);

/// <summary>The option that needs a value, and the values it can take right now.</summary>
public sealed record RecipeChoices(string Option, IReadOnlyList<ProbeChoice> Items);

public sealed record RecipeRunResult(
    string RecipeId,
    int RecipeVersion,
    RecipeRunOutcome Outcome,
    string Detail,
    IReadOnlyList<ProbeOutcome> Probes)
{
    public ActionResult? Action { get; init; }
    /// <summary>True when a change was dispatched but verification did not confirm the expected state.</summary>
    public bool ExecutionUncertain { get; init; }
    /// <summary>True when a journal write failed after action dispatch; callers must stop further repairs.</summary>
    public bool JournalFailure { get; init; }
    /// <summary>What can be picked, when the repair needs a choice that wasn't made yet.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RecipeChoices? Choices { get; init; }
    public RecipeRunOutcome EffectiveOutcome => Outcome == RecipeRunOutcome.Canceled ? Outcome : ExecutionUncertain ? RecipeRunOutcome.Unknown : Outcome;
}

public sealed record RecipeRunOptions
{
    /// <summary>Authorizes the recipe's action. Without it the runner only detects and reports RepairAvailable.</summary>
    public bool AuthorizeRepair { get; init; }
    /// <summary>Whether the current session is elevated. The runner never elevates on its own.</summary>
    public bool Elevated { get; init; }
    public IProgress<string>? Progress { get; init; }
    /// <summary>Values for the recipe's declared options. Unknown names are rejected before any probe runs.</summary>
    public IReadOnlyDictionary<string, string>? Options { get; init; }
    /// <summary>Confirms a recipe that declares RequiresExplicitOptions. Without it such a recipe only reports RepairAvailable.</summary>
    public bool ExplicitOptionsConfirmed { get; init; }
    /// <summary>Asked right before the change, with what the last look found. False means that this isn't what the person confirmed,
    /// so nothing is done. Null when nobody confirmed a particular finding.</summary>
    public Func<PrimitiveResult, bool>? StillConfirmed { get; init; }
    /// <summary>When the system started, for fixtures. It decides only for a record of 1.2.1 or older, which can't name its boot.</summary>
    public Func<DateTimeOffset>? BootTimeUtc { get; init; }
    /// <summary>Stable platform boot identifier. Fixtures supply identities independently of wall-clock time.</summary>
    public Func<string?>? BootIdentity { get; init; }
}

/// <summary>
/// Runs one declarative recipe: detect, then when authorized check preconditions, re-detect immediately before the change,
/// journal, dispatch the action once, verify and report. It never retries and fails closed on incomplete evidence.
/// </summary>
public sealed class RecipeRunner(PrimitiveLibrary library, IRecipeJournal journal, IRecipeOperationStore? operationStore = null)
{
    private readonly PrimitiveLibrary library = library ?? throw new ArgumentNullException(nameof(library));
    private readonly IRecipeJournal journal = journal ?? throw new ArgumentNullException(nameof(journal));
    private readonly IRecipeOperationStore operationStore = operationStore ?? FileRecipeOperationStore.ForCurrentUser();

    public async Task<RecipeRunResult> RunAsync(RecipeDefinition recipe, RecipeRunOptions options, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(options);
        var probes = new List<ProbeOutcome>();
        RecipeRunResult Result(RecipeRunOutcome outcome, Phrase detail, ActionResult? action = null, bool uncertain = false, bool journalFailure = false) =>
            new(recipe.Id, recipe.Version, outcome, detail, probes.AsReadOnly()) { Action = action, ExecutionUncertain = uncertain, JournalFailure = journalFailure };
        async Task<bool> RecordAfterDispatchAsync(RecipeJournalStage stage, string detail, string? raw)
        {
            try { await RecordAsync(recipe, stage, detail, raw).ConfigureAwait(false); return true; }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return false; }
        }

        var limitations = Phrase.From(recipe.Limitations);
        var problems = RecipeOptions.Resolve(recipe, options.Options, out var optionValues);
        if (problems.Count > 0)
        {
            // Each missing value is one problem, so a single one means that this choice is all that's missing.
            if (problems.Count == 1 && RecipeOptions.Unchosen(recipe, options.Options) is { ChooseFrom: { } list } unchosen)
                return await OfferAsync(unchosen.Name, list).ConfigureAwait(false);
            if (!recipe.RequiresExplicitOptions || options.ExplicitOptionsConfirmed || options.Options is { Count: > 0 })
                return Result(RecipeRunOutcome.Blocked, $"Something is missing or not allowed: {Sentences(problems)} Nothing was looked at or changed.");
            return Result(RecipeRunOutcome.RepairAvailable, $"KillerBench has to know more before this can run: {Sentences(problems)}");
        }
        recipe = RecipeOptions.Apply(recipe, optionValues);
        ActionResult? dispatchedAction = null;
        bool dispatchAttempted = false;
        IRecipeOperationLease? operation = null;
        bool verifiedOperation = false, repeatable = false;
        RecipeRunResult? computed = null;
        try { computed = await RunCoreAsync().ConfigureAwait(false); }
        finally
        {
            if (operation is not null)
            {
                try
                {
                    if (!dispatchAttempted || dispatchedAction is { Dispatched: false } || verifiedOperation || repeatable)
                        await operation.CompleteAsync(CancellationToken.None).ConfigureAwait(false);
                }
                // The record staying pending is the safe direction; it must not replace the outcome already computed.
                catch (Exception error) when (computed is not null && error is IOException or UnauthorizedAccessException)
                {
                    computed = computed with { Detail = Sentences(Phrase.From(computed.Detail), $"The repair's record couldn't be closed ({Exact(error.Message)}), so this repair stays blocked until somebody has looked at the record.") };
                }
                finally { operation.Dispose(); }
            }
        }
        return computed;

        // Reads what can be picked. Nothing is changed here, also when the repair was authorized.
        async Task<RecipeRunResult> OfferAsync(string option, ProbeSpec list)
        {
            options.Progress?.Report(Checking());
            ProbeOutcome found;
            try { found = await ProbeAsync("detect", list, recipe.InspectionTimeout, token).ConfigureAwait(false); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { return Result(RecipeRunOutcome.Canceled, $"Canceled. Nothing was changed."); }
            probes.Add(found);
            var detail = Phrase.From(found.Evaluation.Detail);
            await RecordAsync(recipe, RecipeJournalStage.Detected, found.Evaluation.Verdict + ": " + found.Evaluation.Detail, found.Result.Raw).ConfigureAwait(false);
            return found.Evaluation.Verdict switch
            {
                ProbeVerdict.Clear or ProbeVerdict.Information => Result(RecipeRunOutcome.Clear, Sentences(detail, limitations)),
                ProbeVerdict.Attention => Result(RecipeRunOutcome.NeedsAttention, Sentences(detail, NoRepair)),
                ProbeVerdict.Repairable when found.Result.Choices is { Count: > 0 } items =>
                    Result(RecipeRunOutcome.RepairAvailable, Sentences(detail, $"Choose what to repair: {List(items.Select(item => Phrase.From(item.Label)))}.")) with { Choices = new(option, items) },
                ProbeVerdict.Repairable => Result(RecipeRunOutcome.Unknown, Sentences(detail, $"The check named nothing to choose from.", NoneSelected)),
                _ => Result(RecipeRunOutcome.Unknown, Sentences(detail, NoneSelected))
            };
        }

        async Task<RecipeRunResult> RunCoreAsync()
        {
            try
            {
                options.Progress?.Report(Checking());
                var detect = await ProbeAsync("detect", recipe.Detect, recipe.InspectionTimeout, token).ConfigureAwait(false);
                probes.Add(detect);
                var detected = Phrase.From(detect.Evaluation.Detail);
                await RecordAsync(recipe, RecipeJournalStage.Detected, detect.Evaluation.Verdict + ": " + detect.Evaluation.Detail, detect.Result.Raw).ConfigureAwait(false);
                if (recipe.Action is not null && await operationStore.IsPendingAsync(RecipeOperationIdentity.FromResolvedRecipe(recipe), token).ConfigureAwait(false))
                {
                    using var restart = await operationStore.TryOpenRestartRecoveryAsync(RecipeOperationIdentity.FromResolvedRecipe(recipe), token).ConfigureAwait(false);
                    if (restart is null)
                        return Result(RecipeRunOutcome.Unknown, $"An earlier repair of this is unresolved: it was cut off, or its result isn't certain. KillerBench only looked and changed nothing. Review the earlier repair before you start a new one.", uncertain: true);
                    if (!HasRestarted(restart, options))
                        return Result(RecipeRunOutcome.Unknown, Sentences($"The earlier repair is waiting for a restart.", RestartFirst()), uncertain: true);
                    var recoveryProbe = recipe.RestartVerify ?? recipe.Verify ?? recipe.Detect;
                    if (recipe.RestartVerify is not null)
                    {
                        var parameters = new Dictionary<string, string>(recoveryProbe.Parameters, StringComparer.Ordinal);
                        foreach (var pair in restart.RecoveryParameters) parameters[pair.Key] = pair.Value;
                        recoveryProbe = recoveryProbe with { Parameters = parameters };
                    }
                    var afterRestart = await ProbeAsync("verify", recoveryProbe, recipe.InspectionTimeout, token).ConfigureAwait(false);
                    probes.Add(afterRestart);
                    var seen = Phrase.From(afterRestart.Evaluation.Detail);
                    if (afterRestart.Evaluation.Verdict is not (ProbeVerdict.Clear or ProbeVerdict.Information))
                        return Result(RecipeRunOutcome.NeedsAttention, Sentences(library.SystemName is { } system ? (Phrase)$"{Exact(system)} restarted, but it isn't certain that the earlier repair worked: {seen}" : (Phrase)$"The computer restarted, but it isn't certain that the earlier repair worked: {seen}",
                            $"KillerBench didn't repeat the repair, and it stays open. Review it before you try again."), uncertain: true);
                    await RecordAsync(recipe, RecipeJournalStage.Verified, "Verified after the restart without repeating the action: " + afterRestart.Evaluation.Detail, afterRestart.Result.Raw).ConfigureAwait(false);
                    await restart.CompleteAsync(token).ConfigureAwait(false);
                    return Result(RecipeRunOutcome.Repaired, Sentences($"Verified after the restart: {Phrase.From(recipe.VerificationScope)}.", seen, Sentences($"KillerBench didn't repeat the repair.", limitations)));
                }
                switch (detect.Evaluation.Verdict)
                {
                    case ProbeVerdict.Clear:
                    case ProbeVerdict.Information:
                        return Result(RecipeRunOutcome.Clear, Sentences(detected, limitations));
                    case ProbeVerdict.Unknown:
                        return Result(RecipeRunOutcome.Unknown, Sentences(detected, NoneSelected));
                    case ProbeVerdict.Attention:
                        return Result(RecipeRunOutcome.NeedsAttention, Sentences(detected, NoRepair));
                }

                if (recipe.Action is null)
                    return Result(RecipeRunOutcome.NeedsAttention, Sentences(detected, $"This only checks. It can't repair anything."));
                if (!options.AuthorizeRepair)
                    return Result(RecipeRunOutcome.RepairAvailable, Sentences(detected, $"Repair available: {Exact(Describe(recipe.Action))}"));
                if (recipe.RequiresExplicitOptions && !options.ExplicitOptionsConfirmed)
                    return Result(RecipeRunOutcome.RepairAvailable, Sentences(detected, recipe.Options.Count == 0 ? (Phrase)$"This repair needs your confirmation."
                        : (Phrase)$"This repair needs your confirmation and these options: {List(recipe.Options.Select(option => option.Required ? Exact(option.Name) : (Phrase)$"{Exact(option.Name)} (optional)"))}."));
                if (recipe.RequiresElevation && !options.Elevated)
                    return Result(RecipeRunOutcome.Blocked, Sentences($"Administrator access is required for this repair.", NoChange));
                var action = library.FindAction(recipe.Action.Primitive)
                    ?? throw new InvalidOperationException("Action primitive " + recipe.Action.Primitive + " is not available on " + library.Platform + ".");

                operation = await operationStore.TryBeginAsync(RecipeOperationIdentity.FromResolvedRecipe(recipe), token).ConfigureAwait(false);
                if (operation is null)
                    return Result(RecipeRunOutcome.Unknown, $"An earlier repair of this is still running or unresolved, so KillerBench didn't start another one. Review the earlier repair first.", uncertain: true);

                foreach (var precondition in recipe.Preconditions)
                {
                    token.ThrowIfCancellationRequested();
                    var outcome = await ProbeAsync("precondition", precondition, recipe.InspectionTimeout, token).ConfigureAwait(false);
                    probes.Add(outcome);
                    if (outcome.Evaluation.Verdict is not (ProbeVerdict.Clear or ProbeVerdict.Information))
                    {
                        await RecordAsync(recipe, RecipeJournalStage.PreconditionsChecked, "Blocked by " + (precondition.Name ?? precondition.Primitive) + ": " + outcome.Evaluation.Detail, outcome.Result.Raw).ConfigureAwait(false);
                        return Result(RecipeRunOutcome.Blocked, Sentences($"Something stands in the way of this repair ({Phrase.From(precondition.Name ?? precondition.Primitive)}): {Phrase.From(outcome.Evaluation.Detail)}", NoChange));
                    }
                }
                foreach (var option in recipe.Options)
                {
                    if (option.ChooseFrom is not { } list || !optionValues.TryGetValue(option.Name, out string? chosen)) continue;
                    token.ThrowIfCancellationRequested();
                    var listed = await ProbeAsync("choice", list, recipe.InspectionTimeout, token).ConfigureAwait(false);
                    probes.Add(listed);
                    bool readable = listed.Evaluation.Verdict != ProbeVerdict.Unknown;
                    if (readable && listed.Result.Choices?.Any(item => string.Equals(item.Value, chosen, StringComparison.Ordinal)) == true) continue;
                    var why = Phrase.From(listed.Evaluation.Detail);
                    Phrase refusal = readable ? (Phrase)$"'{Exact(chosen)}' is not on the current list: {why}" : (Phrase)$"The list to choose from could not be read: {why}";
                    await RecordAsync(recipe, RecipeJournalStage.PreconditionsChecked, "Blocked by option " + option.Name + ": " + refusal.English, listed.Result.Raw).ConfigureAwait(false);
                    return Result(RecipeRunOutcome.Blocked, Sentences(refusal, NoChange));
                }
                await RecordAsync(recipe, RecipeJournalStage.PreconditionsChecked, recipe.Preconditions.Count + " prerequisite(s) satisfied.", null).ConfigureAwait(false);

                token.ThrowIfCancellationRequested();
                var recheck = await ProbeAsync("recheck", recipe.Detect, recipe.InspectionTimeout, token).ConfigureAwait(false);
                probes.Add(recheck);
                if (recheck.Evaluation.Verdict != ProbeVerdict.Repairable)
                {
                    await RecordAsync(recipe, RecipeJournalStage.Completed, "Skipped before dispatch: " + recheck.Evaluation.Detail, recheck.Result.Raw).ConfigureAwait(false);
                    return recheck.Evaluation.Verdict is ProbeVerdict.Clear or ProbeVerdict.Information
                        ? Result(RecipeRunOutcome.Clear, Sentences($"The problem was gone before the repair ran.", NoChange))
                        : Result(RecipeRunOutcome.Unknown, Sentences($"This has changed since KillerBench first looked, so it didn't repair anything: {Phrase.From(recheck.Evaluation.Detail)}", NoChange));
                }

                if (options.StillConfirmed is { } confirmed && !confirmed(recheck.Result))
                {
                    await RecordAsync(recipe, RecipeJournalStage.Completed, "Skipped before dispatch: the finding is not the confirmed one.", recheck.Result.Raw).ConfigureAwait(false);
                    return Result(RecipeRunOutcome.Blocked, Sentences($"What KillerBench found has changed since the repair was confirmed: {Phrase.From(recheck.Evaluation.Detail)}", $"Look again and confirm it again.", NoChange));
                }

                await RecordAsync(recipe, RecipeJournalStage.Prepared, "Dispatching " + Describe(recipe.Action), null).ConfigureAwait(false);
                options.Progress?.Report((Phrase)$"{Phrase.From(recipe.Title)}: {Exact(Describe(recipe.Action))}");
                string? dispatchBootIdentity = ReadBootIdentity(options);
                ActionResult actionResult;
                using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(token))
                {
                    TimeSpan effectiveTimeout = recipe.Action.Timeout > recipe.ExecutionTimeout ? recipe.ExecutionTimeout : recipe.Action.Timeout;
                    deadline.CancelAfter(effectiveTimeout);
                    try
                    {
                        deadline.Token.ThrowIfCancellationRequested();
                        dispatchAttempted = true;
                        actionResult = await action.ExecuteAsync(recipe.Action.Parameters, effectiveTimeout, options.Progress, deadline.Token).ConfigureAwait(false)
                            ?? throw new InvalidOperationException("The action primitive returned no result.");
                    }
                    // A tool that provably never started changed nothing, so it is a plain failure that
                    // leaves no uncertainty barrier, not a dispatched action of unknown effect.
                    catch (ToolNotStartedException error)
                    {
                        actionResult = new ActionResult(false, false, "", error.Message);
                    }
                    catch (ToolStartCanceledException) when (!token.IsCancellationRequested)
                    {
                        actionResult = new ActionResult(false, false, "", (Phrase)$"The time limit ended before the tool started. Nothing was changed.");
                    }
                    catch (OperationCanceledException) when (!token.IsCancellationRequested)
                    {
                        actionResult = new ActionResult(true, false, "", (Phrase)$"The repair took longer than it may.") { TimedOut = true };
                    }
                    // Dispatch already began, so a provider exception is a failure of unknown effect, never "no change".
                    catch (Exception error) when (error is not OperationCanceledException)
                    {
                        actionResult = new ActionResult(true, false, "", (Phrase)$"It ended with an error: {Phrase.From(error.Message)}");
                    }
                }
                dispatchedAction = actionResult;
                if (!await RecordAfterDispatchAsync(RecipeJournalStage.Dispatched,
                    (actionResult.Dispatched ? "Dispatched" : "Not dispatched") + (actionResult.Succeeded ? ", reported success." : ", reported failure. ") + (actionResult.Error ?? ""),
                    actionResult.Raw).ConfigureAwait(false))
                    return Result(RecipeRunOutcome.Unknown, UnsavedRecord, actionResult, uncertain: true, journalFailure: true);
                if (!actionResult.Dispatched)
                    return Result(RecipeRunOutcome.Blocked, Sentences(actionResult.Error is { } reason ? (Phrase)$"The repair didn't start: {Phrase.From(reason)}" : (Phrase)$"The repair didn't start: nothing says why.", NoChange), actionResult);
                if (actionResult.TimedOut)
                    return Result(RecipeRunOutcome.Unknown, $"The repair took too long and may still be changing something, so its result wasn't checked.", actionResult, uncertain: true);
                // Doing it again does no harm, so its record doesn't have to wait for somebody to look at it.
                repeatable = actionResult is { Succeeded: false, Repeatable: true };
                if (!actionResult.Succeeded)
                    return Result(repeatable ? RecipeRunOutcome.NeedsAttention : RecipeRunOutcome.Unknown, Sentences($"The repair reported an error, so it isn't certain what it changed. Look at the current state before you try again.",
                        actionResult.Error is { } wrong ? (Phrase)$"The error: {Phrase.From(wrong)}" : (Phrase)$"Nothing says what went wrong."), actionResult, uncertain: !repeatable);
                if (actionResult.RestartRequired)
                {
                    // The barrier stays; recording the boot is what lets a run after the restart verify instead of staying blocked.
                    try { await operation.RecordRestartRequiredAsync(dispatchBootIdentity, actionResult.RecoveryParameters, CancellationToken.None).ConfigureAwait(false); }
                    catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                    {
                        return Result(RecipeRunOutcome.RestartRequired, Sentences($"The repair requires a restart, but its record couldn't be updated.",
                            library.SystemName is { } system ? (Phrase)$"Restart {Exact(system)}, then review this repair before running it again." : (Phrase)$"Restart the computer, then review this repair before running it again."), actionResult);
                    }
                    return Result(RecipeRunOutcome.RestartRequired, Sentences($"The repair requires a restart before it can be verified.", RestartFirst()), actionResult);
                }

                token.ThrowIfCancellationRequested();
                var verify = await ProbeAsync("verify", recipe.Verify ?? recipe.Detect, recipe.InspectionTimeout, token).ConfigureAwait(false);
                probes.Add(verify);
                if (!await RecordAfterDispatchAsync(RecipeJournalStage.Verified, verify.Evaluation.Verdict + ": " + verify.Evaluation.Detail, verify.Result.Raw).ConfigureAwait(false))
                    return Result(RecipeRunOutcome.Unknown, UnsavedRecord, actionResult, uncertain: true, journalFailure: true);
                if (verify.Evaluation.Verdict is ProbeVerdict.Clear or ProbeVerdict.Information)
                {
                    if (!await RecordAfterDispatchAsync(RecipeJournalStage.Completed, "Repaired and verified within scope: " + recipe.VerificationScope, null).ConfigureAwait(false))
                        return Result(RecipeRunOutcome.Unknown, UnsavedRecord, actionResult, uncertain: true, journalFailure: true);
                    verifiedOperation = true;
                    return Result(RecipeRunOutcome.Repaired, Sentences($"Verified: {Phrase.From(recipe.VerificationScope)}.", limitations), actionResult);
                }
                return Result(RecipeRunOutcome.NeedsAttention,
                    Sentences($"The repair ran, but the result isn't what it should be: {Phrase.From(verify.Evaluation.Detail)}", $"Look into it before you try again."),
                    actionResult, uncertain: true);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                bool uncertain = dispatchAttempted && dispatchedAction is not { Dispatched: false };
                return Result(RecipeRunOutcome.Canceled, $"Canceled. If the repair had already started, it may have changed something, so look at the current state before you try again.", dispatchedAction, uncertain);
            }
        }

        Phrase Checking() => $"{Phrase.From(recipe.Title)}: checking current state...";
    }

    private static Phrase UnsavedRecord => $"The repair ran, but KillerBench couldn't write down what it did. Don't start another repair before you have looked at the current state.";
    private static Phrase NoChange => $"No change was made.";
    private static Phrase NoRepair => $"KillerBench has no repair for this.";
    private static Phrase NoneSelected => $"So KillerBench offers no repair.";

    private Phrase RestartFirst() => library.SystemName is { } system ? (Phrase)$"Restart {Exact(system)}, then run this again; KillerBench verifies it without repeating it." : (Phrase)$"Restart the computer, then run this again; KillerBench verifies it without repeating it.";

    private string? ReadBootIdentity(RecipeRunOptions options) =>
        (options.BootIdentity ?? library.BootIdentity)?.Invoke();

    private bool HasRestarted(IRecipeRestartRecovery record, RecipeRunOptions options)
    {
        string? current = ReadBootIdentity(options);
        string then = record.RestartRequiredBootIdentity;
        if (string.IsNullOrWhiteSpace(current) || string.Equals(current, then, StringComparison.Ordinal)) return false;
        // Up to 1.2.1 Windows records named only the boot entry, without the number after the slash. Those go by the time of the start.
        if (!current.StartsWith(then + "/", StringComparison.Ordinal)) return true;
        var started = options.BootTimeUtc?.Invoke() ?? DateTimeOffset.UtcNow - TimeSpan.FromMilliseconds(Environment.TickCount64);
        return record.PreparedUtc is { } prepared && started > prepared;
    }

    private async Task<ProbeOutcome> ProbeAsync(string role, ProbeSpec probe, TimeSpan timeout, CancellationToken token)
    {
        var primitive = library.FindProbe(probe.Primitive)
            ?? throw new InvalidOperationException("Probe primitive " + probe.Primitive + " is not available on " + library.Platform + ".");
        PrimitiveResult result;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(timeout);
        try
        {
            result = await primitive.ObserveAsync(probe.Parameters, timeout, deadline.Token).ConfigureAwait(false)
                ?? PrimitiveResult.Unavailable((Phrase)$"The check gave no answer.");
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            result = new PrimitiveResult(false, null, "", (Phrase)$"The check took longer than it may.") { TimedOut = true };
        }
        return new(role, probe, result, Expectation.Evaluate(probe.Expect, result));
    }

    private Task RecordAsync(RecipeDefinition recipe, RecipeJournalStage stage, string detail, string? raw) =>
        journal.RecordAsync(new(DateTimeOffset.UtcNow, recipe.Id, recipe.Version, stage, detail) { Raw = raw }, CancellationToken.None);

    private static string Describe(ActionSpec action) =>
        action.Primitive + (action.Parameters.Count == 0 ? "" : " (" + string.Join(", ", action.Parameters.Select(pair => pair.Key + "=" + pair.Value)) + ")");
}
