using KillerBench.Engine.Core.Checks;

namespace KillerBench.Engine.Workflows;

/// <summary>The Overview numbers of the Windows checks.</summary>
public static class WorkflowScore
{
    extension(OverviewScore)
    {
        public static OverviewScore From(IEnumerable<WorkflowResult> results)
        {
            ArgumentNullException.ThrowIfNull(results);
            int total = 0, unknown = 0, attention = 0, fixable = 0;
            foreach (var result in results)
            {
                var summary = result.Summary;
                total += summary.ClearChecks + summary.VerifiedRepairs + summary.AvailableRepairs + summary.NeedsAttention +
                    summary.Incomplete + summary.Deferred + summary.Informational;
                unknown += summary.Incomplete;
                int notReached = result.WasStopped ? NotReached(result, summary) : 0;
                total += notReached;
                unknown += notReached;
                attention += summary.AvailableRepairs + summary.NeedsAttention + summary.Deferred;
                // The summary files repairable checks under attention; count them as fixable as well.
                fixable += summary.AvailableRepairs + result.Checks.Count(check =>
                    check.EffectiveState == CheckState.Repairable &&
                    !result.Recipes.Any(recipe => Equals(recipe.Check, check) || recipe.RecipeId == check.Name));
            }
            return new(total, unknown, attention, fixable);
        }
    }

    // An area can give several answers, and nobody knows how many it would have given. So it counts once, as the least it can be.
    private static int NotReached(WorkflowResult result, WorkflowSummary summary)
    {
        int areas = Math.Clamp(result.AreasNotReached ?? 1, 0, CommonDiagnosticCatalog.All.Count);
        int repairs = result.PlannedRecipeIds.Except(result.Recipes.Select(recipe => recipe.RecipeId), StringComparer.Ordinal).Count();
        // Stopped after its last look, it still isn't a finished run.
        return Math.Max(areas + repairs, summary.Incomplete == 0 ? 1 : 0);
    }
}
