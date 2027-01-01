using KillerBench.Engine;

internal static class WorkflowReportExportChecks
{
    internal static void Run()
    {
        var repair = RecipeChecks.Success(RepairKind.SystemFiles);
        var skippedStep = new RepairStepResult(new("sfc.exe", ["/scannow"], false),
            new(0, "Fresh evidence no longer authorizes repair.", "", false)) { CommandDispatched = false };
        var skipped = new RepairResult("FIXTURE-PC", RepairKind.SystemFiles,
            new DateTimeOffset(2026, 9, 14, 8, 31, 0, TimeSpan.Zero), "Skipped after final eligibility check",
            "private-skipped.json", [skippedStep]);
        var problem = new WorkflowCheck("System <files>", CheckState.Repairable,
            "Windows found <script>alert('fixture')</script> damage.", RepairKind.SystemFiles);
        var verdict = new WorkflowCheck("Network path readiness verdict", CheckState.Attention,
            "One network finding requires review. No repair is selected by this summary.");
        var result = new WorkflowResult(WorkflowKind.SystemFiles, "FIXTURE-PC", new DateTimeOffset(2026, 9, 14, 8, 30, 0, TimeSpan.Zero),
            "Needs attention", [verdict, problem, new("Restart", CheckState.Clear, "No restart is pending.")], [repair, skipped], @"C:\Users\fixture\private\journal.json")
        {
            Recipes = [new("windows.system-files", 1, RecipeOutcome.Repaired, problem, repair, "Repair completed and verified.")]
        };

        // A detection that its recipe repaired and verified is before-state evidence, not a current problem.
        var fixedOnly = result with { Checks = [problem, new("Restart", CheckState.Clear, "No restart is pending.")], Repairs = [repair], Status = "Repairs verified in checked scopes" };
        string fixedHtml = WorkflowReportExport.BuildHtml(fixedOnly, WorkflowReportScope.Diagnostics);
        string fixedText = WorkflowReportExport.BuildText(fixedOnly, WorkflowReportScope.Diagnostics);
        string fixedProblems = fixedText.Split("PROBLEMS AND THINGS TO LOOK AT")[1].Split("REPAIRED AND VERIFIED")[0];
        Require(fixedHtml.Contains("<strong>0</strong>Problems") && fixedHtml.Contains("<h2>Repaired and verified</h2>") && fixedHtml.Contains("Found before the repair") &&
            fixedHtml.Split("System &lt;files&gt;").Length == 2 && fixedText.Contains("REPAIRED AND VERIFIED") &&
            fixedProblems.Contains("The finished checks found no problem.") && !fixedProblems.Contains("System <files>") &&
            !fixedText.Split("REPAIRED AND VERIFIED")[1].Split("COMPLETED CHECKS")[0].Contains("What you can do"),
            "A verified recipe repair is kept as before-state evidence with zero current problems and no repeat repair suggestion");
        var unverified = fixedOnly with { Recipes = [fixedOnly.Recipes[0] with { Repair = skipped }], Repairs = [skipped] };
        string unverifiedText = WorkflowReportExport.BuildText(unverified, WorkflowReportScope.Diagnostics);
        Require(unverifiedText.Split("PROBLEMS AND THINGS TO LOOK AT")[1].Split("COMPLETED CHECKS")[0].Contains("System <files>") &&
            !unverifiedText.Contains("REPAIRED AND VERIFIED"), "An unverified repair stays a review item");

        Require(WorkflowReport.NextAction(result) == "Review the unresolved findings below. No broader repair has been selected automatically." &&
            WorkflowReport.Format(result).Contains("NEXT: " + WorkflowReport.NextAction(result)),
            "Report next action uses the same decision without rebuilding formatted output.");

        var defender = new WorkflowResult(WorkflowKind.Defender, "FIXTURE-PC", DateTimeOffset.UtcNow,
            "Defender overview needs review", [new("Real-time protection", CheckState.Attention, "Disabled in fixture evidence.")], [], "fixture-journal.json");
        Require(WorkflowReport.NextAction(defender).Contains("Windows Security") &&
            WorkflowReport.NextAction(defender).Contains("No scan, remediation, exclusion, policy or security setting was changed"),
            "Defender reports direct review to Windows Security without implying a security action");

        string diagnostic = WorkflowReportExport.BuildHtml(result, WorkflowReportScope.Diagnostics, "Dark");
        Require(diagnostic.StartsWith("<!DOCTYPE html>", StringComparison.Ordinal) && diagnostic.Contains("Diagnostic report") &&
            diagnostic.Contains("<h2>Start here</h2>") && diagnostic.Contains("Review the unresolved findings below") &&
            diagnostic.Contains("Results by area") && diagnostic.Contains("Problems and things to look at") && diagnostic.Contains("Completed checks") &&
            diagnostic.Split("Network path readiness verdict", StringSplitOptions.None).Length == 2 && diagnostic.Contains("class='item verdict'"),
            "Diagnostic HTML is a structured standalone report");
        Require(diagnostic.Contains("&lt;script&gt;alert(&#39;fixture&#39;)&lt;/script&gt;") && !diagnostic.Contains("<script>alert('fixture')</script>"),
            "Report values are HTML encoded");
        Require(!diagnostic.Contains("Steps started") && !diagnostic.Contains("private\\journal.json"),
            "Diagnostic report omits repair execution details and private journal paths");

        string full = WorkflowReportExport.BuildHtml(result, WorkflowReportScope.DiagnosticsAndRepairs, "retro98");
        Require(full.Contains("Diagnostic and repair report") && full.Contains("Actions and results") &&
            full.Contains("Steps started: ") && full.Contains("Check afterward") && full.Contains("theme-se98") &&
            full.Contains("Step that wasn&#39;t started") && full.Contains("Windows never got this command"),
            "Full HTML separates actions, results, and verification and accepts the app theme name");
        foreach (string theme in new[] { "Dark", "Light", "Black", "Bruised", "98SE", "Ectoplasm", "Decay", "Malaise", "Sepulchre", "Delirium", "Mourning", "Trash Polka", "Exposure" })
            Require(full.Contains(",\"" + theme + "\","), "HTML includes report theme: " + theme);
        BruisedReportChecks.Run((theme, accent) => WorkflowReportExport.BuildHtml(result, WorkflowReportScope.Diagnostics, theme, accent));
        foreach (string accent in new[] { "red", "orange", "green", "teal", "blue", "purple", "yellow", "magenta" })
            Require(full.Contains("[\"" + accent + "\","), "HTML includes report accent: " + accent);
        Require(full.Contains("html.theme-malaise{") && full.Split("html.theme-malaise{")[1].Split('}')[0].Contains("--accent:#ffb199;") &&
            full.Split("html.theme-mourning{")[1].Split('}')[0].Contains("--accent:#ffddd2;"), "Malaise is peach in a report, as in the app, and Mourning is light peach on lavender");
        Require(full.Split("border-radius:").Skip(1).All(rest => rest.StartsWith("50%", StringComparison.Ordinal)), "A report's panels and boxes have square corners, and only the round color buttons are round");
        // Saving a report passes the theme and the accent that the window has at that moment.
        foreach (var theme in Enum.GetValues<KillerBench.Services.Theme>())
            Require(WorkflowReportExport.BuildHtml(result, WorkflowReportScope.Diagnostics, theme.ToString()).Contains(" class='theme-", StringComparison.Ordinal), "A report can be saved in the theme " + theme);
        foreach (var accent in Enum.GetValues<KillerBench.Services.Accent>())
            Require(WorkflowReportExport.BuildHtml(result, WorkflowReportScope.Diagnostics, accentKey: accent.ToString()).Length > 0, "A report can be saved with the accent " + accent);
        var restartRecipe = result.Recipes[0] with { Outcome = RecipeOutcome.RestartRequired, Repair = null, Detail = "Restart pending." };
        Require(WorkflowReportExport.BuildHtml(result with { Repairs = [], Recipes = [restartRecipe] }, WorkflowReportScope.DiagnosticsAndRepairs).Contains("Restart required</h2>"),
            "A recipe restart requirement is visible in the full HTML report");
        var restartRepair = repair with
        {
            Status = "Restart required",
            Steps = [repair.Steps[0] with { Result = new ToolResult(3010, "Restart required", "", false) }]
        };
        Require(WorkflowReportExport.BuildHtml(result with { Repairs = [restartRepair] }, WorkflowReportScope.DiagnosticsAndRepairs).Contains("Restart required</h2>"),
            "A conventional repair restart requirement is visible in the full HTML report");

        var guardedAction = new WorkflowAction("POWER TIMERS / VERIFIED", "Verified",
            "Fresh evidence confirms the selected timer values on the same active plan.",
            "Review the completed action and test power behavior before making another change.", true);
        var actionResult = result with { Repairs = [], Recipes = [], Actions = [guardedAction], Status = "Power action verified" };
        string actionHtml = WorkflowReportExport.BuildHtml(actionResult, WorkflowReportScope.DiagnosticsAndRepairs);
        string actionText = WorkflowReportExport.BuildText(actionResult, WorkflowReportScope.DiagnosticsAndRepairs);
        Require(WorkflowReport.NextAction(actionResult) == guardedAction.NextAction &&
            actionHtml.Contains(guardedAction.Name) && actionHtml.Contains(guardedAction.Detail) &&
            actionText.Contains(guardedAction.Name) && actionText.Contains("Result: Verified"),
            "Guarded action reports retain the action, verification outcome and next step in the readable exports");
        var restartAction = guardedAction with { Status = "Restart required", Verified = false, RequiresRestart = true };
        var restartActionResult = actionResult with { Actions = [restartAction], Status = "Restart required" };
        Require(restartActionResult.RequiresRestart && restartActionResult.GetExitCode() == 4 &&
            WorkflowReportExport.BuildHtml(restartActionResult, WorkflowReportScope.DiagnosticsAndRepairs).Contains("Restart required</h2>"),
            "Guarded actions that require a restart retain the restart outcome in workflow reports");

        string text = WorkflowReportExport.BuildText(result, WorkflowReportScope.DiagnosticsAndRepairs);
        Require(text.Contains("START HERE") && text.Contains("Review the unresolved findings below") &&
            text.Contains("PROBLEMS AND THINGS TO LOOK AT") && text.Contains("ACTIONS AND RESULTS") &&
            text.Contains("RESULTS BY AREA") && text.Split("Network path readiness verdict", StringSplitOptions.None).Length == 2 &&
            text.Contains("Check afterward: ") && text.Contains("Step that wasn't started: sfc.exe /scannow") &&
            text.Contains("Result: Windows never got this command") && !text.Contains(result.JournalPath) && !text.Contains(skipped.JournalPath),
            "Text report retains readable sections without exposing the journal path");
        var prioritized = result with
        {
            Checks =
            [
                new("Unknown item", CheckState.Unknown, "Fixture incomplete item"),
                new("Attention item", CheckState.Attention, "Fixture attention item"),
                new("Repairable item", CheckState.Repairable, "Fixture repairable item", RepairKind.SystemFiles)
            ]
        };
        string prioritizedHtml = WorkflowReportExport.BuildHtml(prioritized, WorkflowReportScope.Diagnostics);
        string prioritizedText = WorkflowReportExport.BuildText(prioritized, WorkflowReportScope.Diagnostics);
        Require(prioritizedHtml.IndexOf("Repairable item", StringComparison.Ordinal) < prioritizedHtml.IndexOf("Attention item", StringComparison.Ordinal) &&
            prioritizedHtml.IndexOf("Attention item", StringComparison.Ordinal) < prioritizedHtml.IndexOf("Unknown item", StringComparison.Ordinal) &&
            prioritizedText.IndexOf("Repairable item", StringComparison.Ordinal) < prioritizedText.IndexOf("Attention item", StringComparison.Ordinal) &&
            prioritizedText.IndexOf("Attention item", StringComparison.Ordinal) < prioritizedText.IndexOf("Unknown item", StringComparison.Ordinal),
            "HTML and text reports order actionable findings before attention and incomplete evidence");
        try { WorkflowReportExport.BuildHtml(result, WorkflowReportScope.Diagnostics, "unknown"); throw new Exception("Unknown theme was accepted."); }
        catch (ArgumentException) { }
        try { WorkflowReportExport.BuildHtml(result, WorkflowReportScope.Diagnostics, "dark", "unknown"); throw new Exception("Unknown accent was accepted."); }
        catch (ArgumentException) { }
        Console.WriteLine("PASS: structured workflow reports, report scope, themes, encoding, dispatch truth, verification, and path privacy.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
