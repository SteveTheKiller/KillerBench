using KillerBench.Controls;
using KillerBench.Engine;
using KillerBench.Engine.Core.Texts;
using KillerBench.Services;
using static KillerBench.Engine.Core.Texts.Wording;

namespace KillerBench.Shell;

// How a check ended and how a change came out, in words for a person and in the window's language.
// What the engine calls it goes into records, the raw output and the command line, and stays as it is there.
public partial class MainWindow
{
    private static Phrase Checked => $"Checked, nothing was changed";
    private static Phrase OnlyLooked => $"This was only a look, nothing was changed";
    private static Phrase CutShort => $"Not finished, so something may be missing";
    private static Phrase Unsure => $"It isn't clear how it ended";
    private static Phrase Confirmed => $"Done and checked";
    private static Phrase NeedsRestart => $"Restart Windows to finish it";
    private static Phrase Stopped => $"It was stopped. Look at the result before you try again";
    private static Phrase NeedsALook => $"Something needs a look";
    private static Phrase NotStarted => $"Not started, because something is missing or in the way";
    private static Phrase TookTooLong => $"It took too long, and Windows may still be working on it. The other steps were left out. Check again before you repair anything else";
    private static Phrase NotConfirmed => $"It isn't confirmed that it worked. Look at the result and check again";

    private static Phrase ChooseFromTheList => $"Choose something from the list first.";
    private static Phrase OnlyAFile => $"This is what a saved file says, not how the computer is now. No command was run, and nothing may be done again because of it.";

    // The names of rows that the window adds, and what to do after a change when several actions say the same.
    private static Phrase HowItEnded => $"How it ended";
    private static Phrase ToDoNext => $"What to do next";
    private static Phrase UnfinishedTimeChange => $"Unfinished change of the time source";
    private static Phrase PrintSomething => $"Print something on this printer before you change anything else about it.";
    private static Phrase PrintItAgain => $"Print the document again if you still need it, or see that nothing is waiting anymore, before you change anything else about printing.";
    private static Phrase LookAtTheClock => $"See where the time comes from now and whether Windows keeps it in sync, before you change it again.";
    private static Phrase LookAtTheDrive => $"Check the drive again to make sure that it's healthy before you choose another repair for it.";
    private static Phrase TryTheApp => $"Start the app and see whether it works before you repair another one.";

    /// <summary>How a change came out. Every action of the engine has an enum of its own for that, with the same names in all of them.</summary>
    private static Phrase Came(Enum outcome) => outcome.ToString() switch
    {
        "Verified" or "Enabled" or "Resolved" => Confirmed,
        "Preview" => OnlyLooked,
        "Blocked" => NotStarted,
        "NoPending" or "NoPendingRecord" => $"Nothing was left unfinished",
        "NotApplied" or "NotChanged" => $"The change wasn't made",
        "Failed" => $"It didn't work",
        "Stopped" => Stopped,
        "RestartRequired" or "AwaitingRestart" => NeedsRestart,
        "NotRepaired" or "StillDamaged" or "StillFailing" => $"The problem is still there",
        "CurrentStateDiffers" or "Conflict" => $"It isn't set the way you wanted it",
        "StillPending" or "StillUnverified" => $"It isn't finished yet",
        "Invalid" or "InvalidRecord" => $"The saved record can't be used",
        "Missing" => $"The file isn't there",
        "Started" => $"It was started and goes on in the background",
        "Accepted" => $"Windows accepted it",
        "RetryRequested" => $"Windows was asked to try again",
        "TransferReported" => $"The transfer is finished",
        "Active" => $"The transfer is still running",
        "StableFailure" => $"The transfer still fails",
        "TerminalOrRemoved" => $"The transfer has ended or isn't there anymore",
        _ => Unsure
    };

    private static readonly Dictionary<string, Func<Phrase>> Endings = new(StringComparer.Ordinal)
    {
        [WorkflowStatus.AdministratorNeeded] = () => $"Administrator rights are needed for the rest",
        [WorkflowStatus.UpdatesSearched] = () => $"Search finished, nothing was installed",
        [WorkflowStatus.CleanupPreviewed] = () => $"Only counted, nothing was deleted",
        [WorkflowStatus.NoRepairsSelected] = () => $"Checked, no repair was selected",
        [WorkflowStatus.Stopped] = () => $"It was stopped, so some checks may be missing",
        [WorkflowStatus.Clean[WorkflowKind.Privacy]] = () => $"The settings were read. Whether every app follows them wasn't tested",
        [WorkflowStatus.Clean[WorkflowKind.Applications]] = () => $"Past crashes were read. How the apps run now wasn't tested",

        [RepairStatus.Prepared] = () => $"Prepared, but not started",
        [RepairStatus.StoppedBeforeNextStep] = () => $"It was stopped before the next step, so it isn't confirmed that it worked",
        [RepairStatus.TimedOutWaiting] = () => TookTooLong,
        [RepairStatus.TimedOut] = () => TookTooLong,
        [RepairStatus.StoppedWhileRunning] = () => $"It was stopped in the middle, and something may already be changed. Look at the saved record before you try again",
        [RepairStatus.Interrupted] = () => $"It was cut off, so it isn't clear whether it finished. The other steps were left out. Check again before you repair anything else",
        [RepairStatus.RestartRequired] = () => NeedsRestart,
        [RepairStatus.CommandCompleted] = () => $"The repair ran. Whether it worked wasn't checked yet",
        [RepairStatus.OutputTruncated] = () => $"The answer from Windows was cut short, so it isn't confirmed that it worked. Look at the saved record and check again before you repair anything else",
        [RepairStatus.DhcpVerified] = () => $"The network adapters have a new address, or their old one is still good. Whether they reach the internet wasn't tested",
        [RepairStatus.PrinterOfflineVerified] = () => $"The printers aren't set to offline anymore. Printing wasn't tested",
        [RepairStatus.SelectedQueuesVerified] = () => $"The printers aren't paused anymore. Printing wasn't tested",
        [RepairStatus.QueuesVerified] = () => $"The printers aren't paused anymore. Printing wasn't tested",
        [RepairStatus.ComponentCleanupVerified] = () => $"Windows doesn't recommend this cleanup anymore. How much space it freed wasn't measured",
        [RepairStatus.DefenderVerified] = () => $"The virus definitions are up to date. This wasn't a virus scan",
        [RepairStatus.TimeVerified] = () => $"Windows keeps the clock in sync. How exact it is wasn't measured",
        [RepairStatus.WmiVerified] = () => $"The WMI database is in order. The programs that use it weren't tested",
        [RepairStatus.RecoveryEnvironmentVerified] = () => $"The recovery tools of Windows are turned on. Starting them wasn't tested",
        [RepairStatus.SpoolDirectoryVerified] = () => $"The folder for print jobs is there again. Writing to it and printing weren't tested",
        [RepairStatus.DeliveryOptimizationVerified] = () => $"Delivery Optimization is running. Downloads and updates weren't tested",
        [RepairStatus.ServiceVerified] = () => $"The service is running. What needs it wasn't tested",
        [RepairStatus.NoCorruption] = () => $"No damage was found in what was checked. That doesn't mean that the whole computer is healthy",
        [RepairStatus.VerificationCompleted] = () => $"The last check has finished. Read its answer in the raw output",

        ["Finished"] = () => Confirmed,
        ["Blocked"] = () => NotStarted,
        ["Needs review"] = () => NotConfirmed,
        ["Restart required"] = () => NeedsRestart,
        ["Stopped"] = () => Stopped,
        ["Time limit reached"] = () => $"It took too long and was ended, so not everything was done",
        ["Historical evidence - current verification required"] = () => $"An older report. Check again to see how it is now",
        ["Imported evidence reviewed"] = () => Checked,
        ["Imported evidence review incomplete"] = () => CutShort,
        ["Windows Update capture reviewed"] = () => Checked
    };

    /// <summary>How a check came out, in the words of its report's first line where nothing wrong was found and something wasn't looked at.</summary>
    private static string InWords(WorkflowResult result) => UnfinishedOnly(result) ? LocalizedText.Get("Str_Results_Incomplete") : InWords(result.Status);

    /// <summary>How a check, a repair or a change ended, in the window's language.</summary>
    private static string InWords(string status)
    {
        string? key = status switch
        {
            WorkflowStatus.Running => "Str_Status_Running",
            WorkflowStatus.NeedsAttention or "Imported evidence needs review" or "Windows Update capture needs review" => "Str_Status_NeedsAttention",
            WorkflowStatus.NoIssues => "Str_Status_NoIssues",
            WorkflowStatus.RepairsVerified => "Str_Status_RepairsVerified",
            WorkflowStatus.RestartRequired => "Str_Status_RestartRequired",
            _ => status.StartsWith(RepairStatus.Running, StringComparison.Ordinal) ? "Str_Status_Running" : null
        };
        return key is not null ? LocalizedText.Get(key) : Ending(status) is { } ending ? LocalizedText.Of(ending) : Known(status);
    }

    private static Phrase? Ending(string status)
    {
        if (Endings.TryGetValue(status, out var ending)) return ending();
        if (WorkflowStatus.Clean.Values.Contains(status)) return Checked;
        if (RepairStatus.FailedExitCode(status) is { } code) return $"Windows reported error {code}, and the other steps were left out";
        if (Reason(RepairStatus.StepSkipped) is { } skipped) return $"A step was left out: {Exact(skipped)}";
        if (Reason(RepairStatus.StoppedBeforeCommand) is { } stopped) return $"It was stopped before the next step: {Exact(stopped)}";
        if (Reason(RepairStatus.Skipped) is { } nothing) return $"It wasn't started: {Exact(nothing)}";
        if (Reason(RepairStatus.Failed) is not { } failed) return status.EndsWith("; review required", StringComparison.Ordinal) ? NotConfirmed : null;
        const string changed = " " + RepairStatus.MayHaveChanged;
        if (failed.EndsWith(changed, StringComparison.Ordinal))
            return $"It didn't work: {Exact(failed[..^changed.Length])} Something may already be changed, and the other steps were left out. Check again before you repair anything else";
        return $"It didn't work: {Exact(failed)}";

        string? Reason(string start) => status.StartsWith(start, StringComparison.Ordinal) ? status[start.Length..] : null;
    }

    /// <summary>How an update ended. The engine calls it completed too when Windows didn't confirm every part of it.</summary>
    private static Phrase CameOut(string status, bool verified, bool restart = false) =>
        restart ? NeedsRestart : verified ? Confirmed : status == "Completed" ? NotConfirmed : Ending(status) ?? Unsure;

    /// <summary>A text that a report was given. Those about profiles, BitLocker, app packages and privacy settings are in the window's own texts, and the others are sentences like the engine's.</summary>
    private static string Known(string text)
    {
        string said = PrivacyTextConverter.NameOf(text) ?? LocalizePackageReviewText(LocalizeBitLockerResultText(LocalizeProfileResultText(text)));
        return said == text ? LocalizedText.Of(text) : said;
    }

    /// <summary>For the line at the bottom. The engine's answer is there in English only, so another language gets how it came out.</summary>
    private static Func<string> Said(Phrase came, string detail) => () => LocaleManager.LanguageTag == "en-US" && detail.Length > 0 ? detail : LocalizedText.Of(came);

    /// <summary>The same with the place of the record.</summary>
    private static Func<string> SaidWithRecord(Func<string> said, string journal) => () => said() + ". " + LocalizedText.Of((Phrase)$"The record is in {Exact(journal)}.");

    /// <summary>The report of something that a person looked at or did just now.</summary>
    private void RegisterLook(WorkflowKind kind, Phrase title, Phrase status, IReadOnlyList<WorkflowCheck> checks, string journal, WorkflowAction? action = null) =>
        RegisterWorkflowResult(new WorkflowResult(kind, Environment.MachineName, DateTimeOffset.UtcNow, status, checks, [], journal) { Actions = action is null ? [] : [action] }, title);

    /// <summary>The report of a change that a person confirmed.</summary>
    /// <param name="came">How it came out.</param>
    /// <param name="output">What goes into the raw output, in English like the rest there.</param>
    /// <param name="detail">The engine's own answer, in English.</param>
    /// <param name="afterwards">What to do next when it is done and checked.</param>
    private void RegisterGuardedActionReport(WorkflowKind kind, Phrase title, Phrase came, string output, string detail, string journal,
        bool verified, Phrase afterwards, bool requiresRestart = false)
    {
        // The list with the internal names is for the raw output only.
        AppendWorkflowOutput(output + "\n\n" + NativeCapabilityDetails(kind));
        Phrase next = requiresRestart ? (Phrase)$"Restart Windows, then choose the same thing here again. KillerBench won't do it a second time then, it only checks whether it worked."
            : verified ? afterwards : (Phrase)$"Look at the saved record and at how things are now before you try again.";
        RegisterWorkflowResult(new WorkflowResult(kind, Environment.MachineName, DateTimeOffset.UtcNow, came,
            [new WorkflowCheck(HowItEnded, verified ? CheckState.Information : CheckState.Unknown, detail)], [], journal)
        { Actions = [new WorkflowAction(title, came, detail, next, verified, requiresRestart)] }, title);
    }
}
