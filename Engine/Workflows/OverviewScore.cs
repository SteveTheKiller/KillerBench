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
                // What a stopped run didn't get to counts as one more thing that nobody read.
                if (result.WasStopped) { total++; unknown++; }
                attention += summary.AvailableRepairs + summary.NeedsAttention + summary.Deferred;
                // The summary files repairable checks under attention; count them as fixable as well.
                fixable += summary.AvailableRepairs + result.Checks.Count(check =>
                    check.EffectiveState == CheckState.Repairable &&
                    !result.Recipes.Any(recipe => Equals(recipe.Check, check) || recipe.RecipeId == check.Name));
            }
            return new(total, unknown, attention, fixable);
        }
    }
}
