using System.Text;
using System.Text.RegularExpressions;
using KillerBench.Engine.Core.Checks;

namespace KillerBench.Engine.Windows;

/// <summary>Looks for the cause of a problem in a person's words. It never changes anything: a repair is started from its own page.</summary>
public static partial class WindowsProblems
{
    /// <summary>What is looked at, in this order, as long as nothing that can be put right is found. Empty for a problem that only has advice.</summary>
    public static IReadOnlyList<RecipeDefinition> Steps(Symptom problem, RecipeDesk desk)
    {
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentNullException.ThrowIfNull(desk);
        var steps = new List<RecipeDefinition>();
        if (problem.TreeId is null || desk.Problems.FindTree(problem.TreeId) is not { } tree) return steps;
        var nodes = tree.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        string? next = tree.RootNodeId;
        while (next is not null && nodes.Remove(next, out var node) && node.Kind == TriageNodeKind.Recipe)
        {
            if (desk.Recipe(node.RecipeId ?? "") is { } recipe) steps.Add(recipe);
            next = node.Next.GetValueOrDefault(nameof(RecipeRunOutcome.Clear)) ?? node.Next.GetValueOrDefault("default");
        }
        return steps;
    }

    /// <summary>True for a repair that first wants to be told what to repair. Until then there is nothing to look at.</summary>
    public static bool NeedsValue(RecipeDefinition recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        return recipe.Options.Any(option => option.Required && option.Default is null);
    }

    /// <summary>What a step looks at, in one or two sentences, for the page that lists it before anything is read.</summary>
    public static string About(RecipeDefinition step)
    {
        ArgumentNullException.ThrowIfNull(step);
        if (ToolTexts.Steps.TryGetValue(step.Id, out string? about)) return about;
        return RecipeCatalog.All.FirstOrDefault(own => own.Id == step.Id) is { } service && Repairs.ServiceName(service.Action) is { } name
            ? (Phrase)$"Checks whether the service {Phrase.From(name)} runs. If it has stopped, KillerBench can start it." : "";
    }

    /// <summary>What a person can do next. The command line's own commands stand in brackets there, and a window has buttons for them.</summary>
    public static string Advice(Symptom problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        return CommandLine().Replace(problem.Guidance, "");
    }

    public static async Task<SymptomResult> RunAsync(string id, RecipeDesk desk, bool elevated, IProgress<string>? progress = null, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(desk);
        var started = DateTimeOffset.UtcNow;
        var report = await new GoalRunner(desk.Problems, desk.Packs, desk.Library, desk.OpenJournal("triage"), desk.Store).RunAsync(id, new() { Elevated = elevated, Progress = progress }, token).ConfigureAwait(false);
        var rows = new List<CheckResult>();
        var offers = new List<string>();
        foreach (var run in report.Steps.Select(step => step.Recipe).OfType<RecipeRunResult>())
        {
            if (desk.Recipe(run.RecipeId) is not { } recipe) continue;
            if (run.Outcome == RecipeRunOutcome.RepairAvailable && run.Probes.Count == 0) offers.Add(recipe.Id);
            else rows.Add(Row(recipe, run));
        }
        return new(report, new(Environment.MachineName, started, report.Elapsed, rows)) { Offers = offers };
    }

    /// <summary>A made-up result for the demo: everything is fine except the last thing that can be put right. Nothing is read.</summary>
    public static SymptomResult Demo(Symptom problem, RecipeDesk desk, string machine)
    {
        ArgumentNullException.ThrowIfNull(problem);
        var steps = Steps(problem, desk);
        var cause = steps.LastOrDefault(step => step.Action is not null && !NeedsValue(step));
        return new(new(problem.Id, problem.Title, GoalOutcome.NeedsHuman, "Demo.", []), new(machine, DateTimeOffset.UtcNow, TimeSpan.Zero,
            [.. steps.Where(step => !NeedsValue(step)).Select(step => step == cause
                ? new CheckResult(step.Id, step.Area, step.Title, CheckStatus.Problem, (Phrase)$"Demo: this is what was found.") { Repairs = [step.Id], Next = RepairTitle(step) }
                : new CheckResult(step.Id, step.Area, step.Title, CheckStatus.Healthy, (Phrase)$"Demo: nothing was found here."))]))
        { Offers = [.. steps.Where(NeedsValue).Select(step => step.Id)] };
    }

    /// <summary>One look of a recipe as a row of the results table.</summary>
    public static CheckResult Row(RecipeDefinition recipe, RecipeRunResult run)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(run);
        var seen = run.Probes.Count > 0 ? run.Probes[^1].Evaluation : null;
        var status = run.EffectiveOutcome switch
        {
            RecipeRunOutcome.Clear => seen?.Verdict == ProbeVerdict.Information ? CheckStatus.Information : CheckStatus.Healthy,
            RecipeRunOutcome.RepairAvailable or RecipeRunOutcome.NeedsAttention => CheckStatus.Problem,
            // A repair that waited for its restart and is proven now.
            RecipeRunOutcome.Repaired => CheckStatus.Healthy,
            _ => CheckStatus.Incomplete
        };
        bool fixable = run.EffectiveOutcome == RecipeRunOutcome.RepairAvailable;
        // The runner adds what it did about it, and that belongs to a command line. Where it stopped for another reason, only its own words say why.
        bool plain = !run.ExecutionUncertain && (run.Outcome is RecipeRunOutcome.Clear or RecipeRunOutcome.RepairAvailable or RecipeRunOutcome.NeedsAttention || run.Outcome == RecipeRunOutcome.Unknown && seen?.Verdict == ProbeVerdict.Unknown);
        return new(recipe.Id, recipe.Area, recipe.Title, status, plain && seen is not null ? seen.Detail : run.Detail)
        {
            Repairs = fixable ? [recipe.Id] : [],
            Next = fixable ? RepairTitle(recipe) : null
        };
    }

    /// <summary>What a repair does, in a few words. A service repair says it in its plan, any other is named after it.</summary>
    public static string RepairTitle(RecipeDefinition recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        return RecipeCatalog.All.FirstOrDefault(own => own.Id == recipe.Id) is { } service ? Repairs.Plan(service.Action).Title : recipe.Title;
    }

    /// <summary>What each step read, unshortened, for the raw output.</summary>
    public static string Raw(SymptomResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var text = new StringBuilder(result.Report.SymptomTitle).AppendLine().AppendLine(result.Scan.System);
        foreach (var run in result.Report.Steps.Select(step => step.Recipe).OfType<RecipeRunResult>())
        {
            text.AppendLine().Append(run.RecipeId).Append(" / ").AppendLine(run.EffectiveOutcome.ToString()).AppendLine(run.Detail);
            foreach (string raw in run.Probes.Select(probe => probe.Result.Raw.Trim()).Where(raw => raw.Length > 0).Distinct(StringComparer.Ordinal)) text.AppendLine(raw);
        }
        return text.ToString().TrimEnd();
    }

    [GeneratedRegex(@" ?\(symptom run [^)]*\)")]
    private static partial Regex CommandLine();
}
