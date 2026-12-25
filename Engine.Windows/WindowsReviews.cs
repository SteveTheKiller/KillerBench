using KillerBench.Engine.Core;
using KillerBench.Engine.Core.Checks;

namespace KillerBench.Engine.Windows;

/// <summary>What the check of a repair that was cut off says now. Confirmed means that the repair is proven and its record is closed.</summary>
public sealed record RepairRecheck(OpenRepair Open, CheckResult Row, bool Confirmed);

/// <summary>
/// Repairs that were started on this computer and that nothing has confirmed. A look repairs nothing, and only a person closes a record.
/// The records are the ones of the command line too.
/// </summary>
public static class WindowsReviews
{
    /// <summary>What was being repaired. Null when the record is damaged, or when this version doesn't have that repair.</summary>
    public static string? TitleOf(OpenRepair open, RecipeDesk desk) => RecipeOf(open, desk)?.Title;

    /// <summary>
    /// Runs the repair's own check again. A record keeps only a fingerprint of what the repair was pointed at, so everything that it
    /// could have been is tried until one fits.
    /// </summary>
    public static async Task<RepairRecheck> CheckAsync(OpenRepair open, RecipeDesk desk, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(desk);
        var recipe = RecipeOf(open, desk);
        string label = recipe?.Title ?? "";
        try
        {
            var review = Review(desk);
            IReadOnlyDictionary<string, string>? values = null;
            var result = await review.CheckAsync(open, null, token).ConfigureAwait(false);
            if (result.Now is null && recipe is { Options.Count: > 0 } && open.Identity is { Target: null } identity && identity.Machine == Environment.MachineName)
            {
                var (targets, unreadable) = await WindowsRepairs.EverythingAsync(recipe, desk, token).ConfigureAwait(false);
                var fits = targets.SelectMany(target => WindowsRepairs.Fillings(recipe, target).Select(values => (target.Label, Values: values))).FirstOrDefault(pair => Fits(recipe, pair.Values, identity));
                if (fits.Values is null)
                    return Row(CheckStatus.Incomplete, unreadable is null ? (Phrase)$"What this repair was working on isn't on this computer anymore, or it has another name now. Look at it yourself before you close the record."
                        : (Phrase)$"What this repair was working on can't be told, because this list couldn't be read: {Phrase.From(unreadable)}");
                label = fits.Label;
                values = fits.Values;
                result = await review.CheckAsync(open, values, token).ConfigureAwait(false);
            }
            if (result.Now is not { } now) return Row(CheckStatus.Incomplete, result.Detail);
            if (now.Outcome == RecipeRunOutcome.Canceled) return Row(CheckStatus.Incomplete, (Phrase)$"Stopped. Nothing was changed.");
            if (now.EffectiveOutcome == RecipeRunOutcome.Repaired) return Row(CheckStatus.Healthy, now.Detail) with { Confirmed = true };
            // While it waits for a restart, what is seen now can still change.
            if (open.State == OpenRepairState.WaitsForRestart || recipe is null) return Row(CheckStatus.Incomplete, now.Detail);
            // What the repair looks at first and what would have proven it both have to be fine. The first look of some repairs always says
            // that they can run, so there only the proof counts.
            var first = await LookAsync(recipe.Detect).ConfigureAwait(false);
            var proof = recipe.Verify is null ? first : await LookAsync(recipe.Verify).ConfigureAwait(false);
            bool counts = recipe.Verify is null || recipe.Detect.Expect.Clauses.Any(clause => clause.Verdict == ProbeVerdict.Clear);
            var worse = counts && Weight(first.Status) > Weight(proof.Status) ? first : proof;
            return Row(worse.Status, worse.Detail);

            async Task<CheckResult> LookAsync(ProbeSpec probe)
            {
                var look = recipe with { Detect = probe, Verify = null, RestartVerify = null, Action = null, Preconditions = [], RequiresExplicitOptions = false, RequiresElevation = false, MayRequireRestart = false };
                return WindowsProblems.Row(look, await new RecipeRunner(desk.Library, desk.OpenJournal("review"), desk.Store).RunAsync(look, new() { Elevated = desk.Elevated(), Options = values }, token).ConfigureAwait(false));
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { return Row(CheckStatus.Incomplete, (Phrase)$"Stopped. Nothing was changed."); }

        RepairRecheck Row(CheckStatus status, string detail) => new(open, new(open.Id, recipe?.Area ?? "", label, status, detail), false);
    }

    /// <summary>Closes the record that a person looked at. Nothing is repaired, and the same repair can run again afterwards.</summary>
    public static Task<CloseRepairOutcome> CloseAsync(OpenRepair open, RecipeDesk desk, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(desk);
        return Review(desk).CloseAsync(open, token);
    }

    private static int Weight(CheckStatus status) => status switch { CheckStatus.Problem => 2, CheckStatus.Incomplete => 1, _ => 0 };

    private static RepairReview Review(RecipeDesk desk) => new(desk.Packs, desk.Library, desk.OpenJournal("review"), desk.Store);

    private static RecipeDefinition? RecipeOf(OpenRepair open, RecipeDesk desk) => open.Identity is { } identity ? desk.Recipe(identity.RecipeId) : null;

    private static bool Fits(RecipeDefinition recipe, IReadOnlyDictionary<string, string> values, RecipeOperationIdentity identity) =>
        RecipeOptions.Resolve(recipe, values, out var resolved).Count == 0 && RecipeOperationIdentity.FromResolvedRecipe(RecipeOptions.Apply(recipe, resolved)).TargetHash == identity.TargetHash;
}
