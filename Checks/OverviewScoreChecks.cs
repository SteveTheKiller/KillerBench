using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Workflows;

internal static class OverviewScoreChecks
{
    private static readonly DateTimeOffset Started = DateTimeOffset.Parse("2026-11-18T12:00:00Z");

    internal static void Run()
    {
        var none = OverviewScore.From([]);
        Require(none.Tone == OverviewTone.NotChecked && none.CheckedPercent == 0 && none.Total == 0,
            "An empty session must read as not checked, never as clear.");

        var clean = OverviewScore.From([Result(Check(CheckState.Clear), Check(CheckState.Information))]);
        Require(clean.Tone == OverviewTone.Clear && clean.CheckedPercent == 100 && clean.NeedsAttention == 0,
            "Fully read evidence with no findings must report every check ran and nothing to review.");

        var blocked = OverviewScore.From([Result(Check(CheckState.Clear), Check(CheckState.Unknown), Check(CheckState.Unknown))]);
        Require(blocked.Tone == OverviewTone.Incomplete && blocked.CheckedPercent == 33 && blocked.Unknown == 2,
            "Unknown checks must lower coverage and keep the gauge out of the clear state.");

        var mixed = OverviewScore.From([
            Result(Check(CheckState.Attention), Check(CheckState.Clear)),
            Result(Check(CheckState.Repairable), Check(CheckState.Unknown))]);
        Require(mixed.Tone == OverviewTone.Fixable && mixed.Fixable == 1 && mixed.NeedsAttention == 2 && mixed.CheckedPercent == 75,
            "A repairable finding must set the fixable tone and still count toward needs attention.");

        var nearly = OverviewScore.From([Result([.. Enumerable.Repeat(Check(CheckState.Clear), 199), Check(CheckState.Unknown)])]);
        Require(nearly.CheckedPercent == 99, "Coverage must round down so one unread check never shows 100%.");

        var recipes = OverviewScore.From([Result([]) with
        {
            Recipes = [Recipe(RecipeOutcome.RepairAvailable), Recipe(RecipeOutcome.Blocked), Recipe(RecipeOutcome.Clear)]
        }]);
        Require(recipes.Fixable == 1 && recipes.NeedsAttention == 2 && recipes.Tone == OverviewTone.Fixable,
            "Recipe outcomes must feed the same two numbers as plain checks.");

        var stopped = OverviewScore.From([Result(Check(CheckState.Clear)) with { Status = "Stopped; checks or verification may be incomplete" }]);
        Require(stopped.Tone == OverviewTone.Incomplete && stopped.CheckedPercent == 50,
            "A run that was stopped never colors its area as clear.");
        Require(OverviewScore.From([Result() with { Status = "Stopped; checks or verification may be incomplete" }]).Tone == OverviewTone.Incomplete,
            "A run that was stopped before its first check is incomplete.");

        // Stopped among its repair checks: the areas are done, and the engine lists each repair it didn't get to.
        var late = OverviewScore.From([Result(Check(CheckState.Clear)) with
        {
            Status = "Stopped; checks or verification may be incomplete", AreasNotReached = 0, PlannedRecipeIds = ["fixture-Clear", "fixture-Canceled"],
            Recipes = [Recipe(RecipeOutcome.Clear) with { Check = Check(CheckState.Clear) with { Name = "Fixture repair check" } }, Recipe(RecipeOutcome.Canceled)]
        }]);
        Require(late == new OverviewScore(3, 1, 0, 0), "A repair check that a stopped run lists is counted once: " + late);

        // The checks of the neutral list, as the Linux window scores them.
        static CheckResult Row(CheckStatus status) => new("fixture", "Fixture area", "Fixture check", status, "Fixture detail");
        var plain = OverviewScore.From([Row(CheckStatus.Healthy), Row(CheckStatus.Information), Row(CheckStatus.NotPresent), Row(CheckStatus.Problem),
            Row(CheckStatus.Problem) with { Repairs = ["fixture-repair"] }, Row(CheckStatus.Incomplete)]);
        Require(plain == new OverviewScore(6, 1, 2, 1) && plain.Tone == OverviewTone.Fixable, "A neutral result must count the same way as a Windows check.");
        Require(OverviewScore.From([Row(CheckStatus.Healthy)], notReached: 3) == new OverviewScore(4, 3, 0, 0) &&
            OverviewScore.From(new List<CheckResult>(), notReached: 1).Tone == OverviewTone.Incomplete, "A neutral run that was stopped is never clear, and each check it didn't get to counts.");

        Console.WriteLine("PASS: overview score keeps coverage and findings separate.");
    }

    private static WorkflowCheck Check(CheckState state) => new("Fixture check", state, "Fixture detail");

    private static WorkflowResult Result(params WorkflowCheck[] checks) =>
        new(WorkflowKind.Vitals, "FIXTURE-PC", Started, "Completed", checks, [], "");

    private static RecipeResult Recipe(RecipeOutcome outcome) =>
        new("fixture-" + outcome, 1, outcome, null, null, "Fixture recipe");

    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
}
