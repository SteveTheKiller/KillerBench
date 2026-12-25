using KillerBench.Controls;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Recipes;
using KillerBench.Engine.Core.Texts;
using KillerBench.Engine.Linux;

namespace KillerBench;

/// <summary>How a look or a repair ended. Up to Unknown nobody asked for a change. From Repaired to Unproven something may be different now.</summary>
internal enum RepairEnd { Nothing, Choose, Ready, NotHere, Unknown, Repaired, Restart, Unproven, OpenBefore, NotDone }

/// <summary>One look at what a repair would do, or the repair itself. It never changes: picking something or looking again makes a new one.
/// So what a person confirms is what they have read, and the helper compares it with what it finds.</summary>
internal sealed record RepairRun(LinuxRepair Repair, IReadOnlyDictionary<string, string> Options)
{
    /// <summary>What the look found. A repair keeps the one that it was confirmed by.</summary>
    public RepairPreview? Preview { get; init; }
    /// <summary>The answer to the look, or to the repair. Null when it was stopped while it was certain that nothing had started.</summary>
    public HelperAnswer? Answer { get; init; }
    /// <summary>True when the answer is about the repair itself.</summary>
    public bool Fixing { get; init; }
    /// <summary>The command that takes it back.</summary>
    public string? Undo { get; init; }
    /// <summary>How to do it without KillerBench, where not even the look was possible. Otherwise the look says it.</summary>
    public string? Yourself { get; init; }

    public RepairEnd End => Fixing ? Answer switch
    {
        { Reply.Repair: { } done } => done.Outcome == RecipeRunOutcome.Repaired ? RepairEnd.Repaired : done.OpenBefore ? RepairEnd.OpenBefore : done.Outcome == RecipeRunOutcome.RestartRequired ? RepairEnd.Restart
            : done.Uncertain ? RepairEnd.Unproven : done.Outcome == RecipeRunOutcome.Clear ? RepairEnd.Nothing : done.Outcome == RecipeRunOutcome.NeedsAttention ? RepairEnd.NotHere : RepairEnd.NotDone,
        { Kind: HelperEnd.GoesOn or HelperEnd.Lost } => RepairEnd.Unproven,
        _ => RepairEnd.NotDone
    } : Preview switch
    {
        { Choices: not null } => RepairEnd.Choose,
        { Confirmation: not null } => RepairEnd.Ready,
        { Outcome: RecipeRunOutcome.Clear } => RepairEnd.Nothing,
        { Outcome: RecipeRunOutcome.NeedsAttention } => RepairEnd.NotHere,
        _ => RepairEnd.Unknown
    };

    /// <summary>True as soon as something may be different, also when nobody knows how it ended.</summary>
    public bool Changed => End is RepairEnd.Repaired or RepairEnd.Restart or RepairEnd.Unproven || Fixing && End == RepairEnd.NotHere;

    /// <summary>True while its record waits for somebody to look at it.</summary>
    public bool IsOpen => End is RepairEnd.Unproven or RepairEnd.OpenBefore or RepairEnd.Restart;

    /// <summary>True while what was found stands and can be confirmed. Somebody who only closed the password box can go on from there.</summary>
    public bool CanFix => Preview?.Confirmation is not null && (!Fixing || Answer is null or { Kind: HelperEnd.Dismissed or HelperEnd.NotAllowed });

    /// <summary>What was picked for it, such as one service.</summary>
    public string? Target => Repair.Choice is { } choice ? Options.GetValueOrDefault(choice.Option) : null;
    public string Title => Named(Repair.Title, Target);

    /// <summary>A repair and what it is about, so that another language can say it.</summary>
    internal static string Named(string repair, string? target) => target is null ? repair : (Phrase)$"{Phrase.From(repair)}: {Wording.Exact(target)}";

    private string Detail => Answer is null ? LocalizedText.Get("Str_Repair_StoppedDetail")
        : Fixing ? Answer.Reply?.Repair?.Detail ?? Answer.Reply?.Text ?? Answer.Explain()
        // How to get the package stands above the table, beside the button that copies it.
        : Preview?.Detail ?? Answer.Reply?.Text ?? (Answer with { Install = null }).ExplainLook();

    /// <summary>The same as a line of a report.</summary>
    public CheckResult Row => new(Repair.Id, LinuxChecks.Find(Repair.Check)?.Area ?? "", Title, CanFix ? CheckStatus.Problem : End switch
    {
        RepairEnd.Nothing or RepairEnd.Repaired => CheckStatus.Healthy,
        RepairEnd.Choose or RepairEnd.NotHere => CheckStatus.Problem,
        RepairEnd.Unproven when Answer?.Reply?.Repair?.Outcome == RecipeRunOutcome.NeedsAttention => CheckStatus.Problem,
        RepairEnd.Restart => CheckStatus.Information,
        _ => CheckStatus.Incomplete
    }, Detail.Trim())
    {
        CanFix = CanFix || End == RepairEnd.Choose,
        Items = Preview?.Choices ?? Preview?.Changes ?? [],
        Next = !Fixing ? Preview is { } found ? found.Next : Yourself : End == RepairEnd.Repaired && Undo is { } back ? LocalizedText.Format("Str_Repair_Undo", back) : null
    };
}
