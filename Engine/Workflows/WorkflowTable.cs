using KillerBench.Engine.Core.Checks;

namespace KillerBench.Engine.Workflows;

/// <summary>What a Windows tool found, in the form that every window shows.</summary>
public static class WorkflowTable
{
    public static ResultsTable From(WorkflowResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        // Fixed means that a repair ran and was proven. A check that merely says so is not enough.
        bool repaired = result.Repairs.Count > 0 && result.Repairs.All(Repairs.IsVerified);
        string area = result.Kind.ToString();
        return ResultsTable.From(result.Checks.Select(check => Row(area, check)), repaired, result.WasStopped);
    }

    private static CheckResult Row(string area, WorkflowCheck check)
    {
        var state = check.EffectiveState;
        var plan = state == CheckState.Repairable && check.Repair is { } repair ? Repairs.Plan(repair) : null;
        return new(check.Name, area, check.Name, state switch
        {
            CheckState.Clear => CheckStatus.Healthy,
            CheckState.Repairable or CheckState.Attention => CheckStatus.Problem,
            CheckState.Information => CheckStatus.Information,
            _ => CheckStatus.Incomplete
        }, check.Detail)
        {
            // A check can know that something is repairable without naming the repair.
            CanFix = state == CheckState.Repairable,
            Repairs = plan is null ? [] : [plan.Kind.ToString()],
            Next = plan?.Title
        };
    }
}
