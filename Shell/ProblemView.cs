using System.IO;
using System.Windows;
using System.Windows.Controls;
using KillerBench.Controls;
using KillerBench.Engine;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Symptoms;
using KillerBench.Engine.Windows;
using KillerBench.Engine.Workflows;
using KillerBench.Services;

namespace KillerBench.Shell;

// A problem in a person's words, found with the search at the top. It has a tab like a check: its page says what is looked at, Start
// check looks, and the report lands under the same tab. Nothing is repaired here. A repair opens the page it belongs to.
public partial class MainWindow
{
    /// <summary>Where problems and single repairs read from and write to. A check puts its own in before it opens a window.</summary>
    internal static Func<RecipeDesk> OpenDesk { get; set; } = RecipeDesk.ForThisComputer;

    private RecipeDesk Desk => field ??= OpenDesk();

    private void OpenProblem(Symptom problem) => OpenPage("problem " + problem.Id, key => CheckTab.ForProblem(key, problem));

    // What can be read from here. A repair that first wants to be told what to repair isn't among it.
    private bool CanLook(Symptom problem) => WindowsProblems.Steps(problem, Desk).Any(step => !WindowsProblems.NeedsValue(step));

    private void BuildProblemPage(Symptom problem)
    {
        PageBody.Children.Clear();
        PageBody.Children.Add(Body(LocalizedText.Of(problem.Description), 13, new Thickness(0, 0, 0, 14)));
        if (CanLook(problem))
        {
            PageBody.Children.Add(Heading(LocalizedText.Get("Str_Problem_Checked"), 13));
            PageBody.Children.Add(Facts(WindowsProblems.Steps(problem, Desk).Where(step => !WindowsProblems.NeedsValue(step)).Select(step => (LocalizedText.Of(step.Title), LocalizedText.Of(WindowsProblems.About(step))))));
            if (WindowsProblems.Advice(problem) is not { Length: > 0 } advice) return;
            PageBody.Children.Add(Heading(LocalizedText.Get("Str_Problem_Otherwise"), 13));
            PageBody.Children.Add(Body(LocalizedText.Of(advice), 13, new Thickness(0, 0, 0, 4)));
            return;
        }
        PageBody.Children.Add(Heading(LocalizedText.Get("Str_Report_NextStep"), 13));
        // The repairs and the check it names stand under it as cards, with what they do (MorePages.cs).
        PageBody.Children.Add(Body(LocalizedText.Of(WindowsProblems.Advice(problem)), 13, new Thickness(0, 0, 0, 4)));
    }

    private async Task RunProblemAsync(CheckTab tab, Symptom problem)
    {
        if (readCancellation is not null || workflowOutputActive || RefuseForUpdate()) return;
        using var stop = new CancellationTokenSource();
        readCancellation = stop;
        BeginPageRun(tab);
        try
        {
            var progress = new Progress<string>(AppendWorkflowOutput);
            var desk = Desk;
            var result = App.DemoMode ? WindowsProblems.Demo(problem, desk, DemoWorkflow.MachineName)
                : await Task.Run(() => WindowsProblems.RunAsync(problem.Id, desk, desk.Elevated(), progress, stop.Token));
            RegisterPageReport(new(tab.Key, problem.Title, result.Scan) { Problem = problem, Offers = result.Offers, Stopped = result.Stopped, Advice = WindowsProblems.Advice(problem) }, WindowsProblems.Raw(result));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException) { FailPageRun(error); }
        finally { EndPageRun(); }
    }

    // The repairs that have a page of their own. The button only opens it, so its name ends like that of any button that asks something first.
    private IEnumerable<Button> RepairButtons(IEnumerable<string> repairs, string style)
    {
        foreach (var repair in repairs.Where(WindowsRepairs.All.Contains).Distinct(StringComparer.Ordinal).Select(WindowsBench.List.Find).OfType<BenchTool>())
        {
            var button = ResultsButton(LocalizedText.Of(repair.Title) + "...", style);
            button.Click += (_, _) => { ShowToolsWorkspace(); OpenRepair(repair); SetOutputOpen(false); };
            yield return button;
        }
    }

    // The check that goes on where the problem's own steps end.
    private Button? ProblemToolButton(Symptom problem)
    {
        if (WindowsBench.ToolFor(problem, Desk) is not { } name || WorkflowCatalog.Find(name) is not { } tool) return null;
        var button = ResultsButton(LocalizedText.Format("Str_Tray_Open", LocalizedText.Workflow(tool.Kind)), "OutlineButton");
        button.Click += (_, _) => OnReviewRepairOptions(tool.Kind);
        return button;
    }

    private static WorkflowDefinition[] HomesOfRepairs(PageReport report) =>
        [.. report.Scan.Checks.SelectMany(row => row.Repairs).Select(WindowsBench.HomeOf).OfType<string>().Distinct(StringComparer.Ordinal).Select(WorkflowCatalog.Find).OfType<WorkflowDefinition>()];

    /// <summary>What the buttons of a problem's report open.</summary>
    private string[] ToolsNamedIn(PageReport report, Symptom problem)
    {
        string[] found = [.. HomesOfRepairs(report).Select(home => home.Key), .. report.Scan.Checks.SelectMany(row => row.Repairs).Concat(report.Offers).Where(WindowsRepairs.All.Contains)];
        return found.Length > 0 || report.Stopped || WindowsBench.ToolFor(problem, Desk) is not { } tool ? found : [tool];
    }

    private IEnumerable<Button> ProblemButtons(PageReport report, Symptom problem)
    {
        var homes = HomesOfRepairs(report);
        foreach (var home in homes)
        {
            string title = LocalizedText.Workflow(home.Kind);
            var button = ResultsButton(LocalizedText.Format("Str_Report_ReviewWorkflowRepair", title), "PrimaryButton");
            button.ToolTip = LocalizedText.Format("Str_Report_ReviewWorkflowRepairTip", title);
            button.Click += (_, _) => OnReviewRepairOptions(home.Kind);
            yield return button;
        }
        Button[] fixes = [.. RepairButtons(report.Scan.Checks.SelectMany(row => row.Repairs), "PrimaryButton")];
        bool filled = homes.Length + fixes.Length > 0;
        Button[] pages = [.. fixes, .. RepairButtons(report.Offers, filled ? "SurfaceButton" : "OutlineButton")];
        foreach (var page in pages) yield return page;
        if (homes.Length + pages.Length == 0 && !report.Stopped && ProblemToolButton(problem) is { } open) yield return open;
        var again = CheckAgainButton(filled);
        again.Click += async (_, _) =>
        {
            if (readCancellation is not null || workflowOutputActive) return;
            // From History the page isn't open, and what runs always shows under its own tab.
            ShowToolsWorkspace();
            OpenProblem(problem);
            if (CheckTabs.SelectedItem is CheckTab { Problem: not null } tab) await RunProblemAsync(tab, problem);
        };
        yield return again;
    }
}
