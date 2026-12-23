using KillerBench.Engine.Core.Checks;

namespace KillerBench.Engine.Core.Symptoms;

/// <summary>What came out for one problem: the engine's own report, and its steps in the form that every window and report shows.</summary>
public sealed record SymptomResult(GoalReport Report, ScanResult Scan)
{
    /// <summary>Repairs that first want to be told what to repair. Nobody looked yet, so they aren't results.</summary>
    public IReadOnlyList<string> Offers { get; init; } = [];
    /// <summary>True when the look was cut off, so what is missing is unknown.</summary>
    public bool Stopped => Report.Outcome is GoalOutcome.Canceled or GoalOutcome.BudgetExhausted;
}
