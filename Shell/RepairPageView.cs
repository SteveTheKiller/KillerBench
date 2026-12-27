using System.IO;
using System.Security;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using KillerBench.Controls;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Windows;

namespace KillerBench.Shell;

// A repair that none of the checks has. Its area lists it, and it has a tab like a check: its page says what it does and what it can't
// tell, Start check looks, and the report asks which one is meant before anything is changed. It is never part of the full scan or its Fix.
public partial class MainWindow
{
    private void OpenRepair(BenchTool repair) => OpenPage("repair " + repair.Id, key => CheckTab.ForRepair(key, repair));

    private void BuildRepairPage(BenchTool repair)
    {
        PageBody.Children.Clear();
        if (Desk.Recipe(repair.Id) is not { Action: { } action } recipe) return;
        PageBody.Children.Add(Heading(LocalizedText.Get("Str_Results_ConfirmTitle"), 13));
        PageBody.Children.Add(Body(LocalizedText.Of(action.Effects), 13, new Thickness(0, 0, 0, 14)));
        PageBody.Children.Add(Heading(LocalizedText.Get("Str_Repair_Steps"), 13));
        PageBody.Children.Add(Facts(RepairSteps(recipe)));
        PageBody.Children.Add(Heading(LocalizedText.Get("Str_Report_ScopeAndLimits"), 13));
        PageBody.Children.Add(Body(LocalizedText.Of(recipe.Limitations), 13, new Thickness(0, 0, 0, 14)));
        if (WrongStart(recipe) is not { } why) return;
        PageBody.Children.Add(Heading(LocalizedText.Get("Str_Report_NextStep"), 13));
        PageBody.Children.Add(Body(why, 13, new Thickness(0)));
    }

    // What happens from the first look to the proof. Only a repair that has to be told which one asks for it.
    private static IEnumerable<(string Title, string About)> RepairSteps(RecipeDefinition recipe)
    {
        static (string, string) Step(string name, string about) => (LocalizedText.Get(name), LocalizedText.Get(about));
        yield return Step("Str_Repair_StepLook", "Str_Repair_StepLookHint");
        if (WindowsProblems.NeedsValue(recipe)) yield return Step("Str_Repair_StepChoose", "Str_Repair_StepChooseHint");
        yield return Step("Str_Repair_StepConfirm", "Str_Repair_StepConfirmHint");
        yield return Step("Str_Repair_StepProof", "Str_Results_ConfirmNote");
    }

    // How KillerBench has to be started for this repair. Null when it is fine as it is.
    private string? WrongStart(RecipeDefinition recipe) =>
        App.DemoMode ? null
        : WindowsRepairs.MustStartNormally(recipe.Id, Desk) ? LocalizedText.Get("Str_Repair_StartNormallyDetail")
        : recipe.RequiresElevation && !Desk.Elevated() ? LocalizedText.Get("Str_Guidance_Admin") : null;

    /// <summary>Looks whether there is something to repair. With <paramref name="fix"/> it repairs what a person confirmed.</summary>
    private async Task RunRepairPageAsync(CheckTab tab, BenchTool repair, bool fix = false, RepairTarget? target = null, IReadOnlyDictionary<string, string>? inputs = null)
    {
        if (readCancellation is not null || workflowOutputActive || RefuseForUpdate()) return;
        using var stop = new CancellationTokenSource();
        readCancellation = stop;
        repairRunning = fix;
        BeginPageRun(tab);
        try
        {
            var progress = new Progress<string>(AppendWorkflowOutput);
            var desk = Desk;
            var look = App.DemoMode ? WindowsRepairs.Demo(repair.Id, desk, DemoWorkflow.MachineName, fix)
                : await Task.Run(() => fix ? WindowsRepairs.FixAsync(repair.Id, desk, target, inputs, progress, stop.Token) : WindowsRepairs.LookAsync(repair.Id, desk, progress, stop.Token));
            repairRunning = false;
            RegisterPageReport(new(tab.Key, repair.Title, look.Scan) { Repair = look }, look.Raw);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException or SecurityException) { FailPageRun(error); }
        finally
        {
            repairRunning = false;
            EndPageRun();
        }
    }

    // The headline says how it ended. "1 problem found" would be wrong here, because some of these repairs are only asked for.
    private (string Headline, string Explain, string Tone) RepairVerdict(RepairLook look, string title)
    {
        static string L(string key) => LocalizedText.Get(key);
        if (!App.DemoMode && WindowsRepairs.MustStartNormally(look.Recipe.Id, Desk)) return (L("Str_Repair_StartNormally"), L("Str_Repair_StartNormallyDetail"), "TextBrush");
        return look.Outcome switch
        {
            RecipeRunOutcome.Repaired => (L("Str_Results_Fixed"), L("Str_Results_FixedDetail"), "StatusClearTextBrush"),
            RecipeRunOutcome.RestartRequired => (L("Str_Recipe_RestartRequired"), L("Str_Report_RestartThenRerun"), "StatusLookTextBrush"),
            _ when look.OpenBefore => (L("Str_Review_StillOpen"), L("Str_Review_StillOpenDetail"), "StatusLookTextBrush"),
            _ when look.Changed => (L("Str_Recipe_VerificationIncomplete"), L("Str_Ui_UnverifiedResult"), "StatusLookTextBrush"),
            RecipeRunOutcome.RepairAvailable => (L("Str_Recipe_RepairAvailable"), WrongStart(look.Recipe) ?? L(look.Targets.Count > 1 ? "Str_Repair_SeveralDetail" : "Str_Results_CanFixAll"), "StatusFixTextBrush"),
            RecipeRunOutcome.Clear => (L("Str_Repair_Nothing"), L("Str_Repair_NothingDetail"), "StatusClearTextBrush"),
            RecipeRunOutcome.NeedsAttention => (L("Str_Results_OneProblem"), L("Str_Results_CantFix"), "StatusLookTextBrush"),
            RecipeRunOutcome.Canceled => (L("Str_Recipe_Stopped"), LocalizedText.Format("Str_Ui_Stopped", title), "TextBrush"),
            _ => (L("Str_Recipe_Unknown"), WrongStart(look.Recipe) ?? L("Str_Repair_UnknownDetail"), "TextBrush")
        };
    }

    private static string RepairLight(RepairLook look) => look.Outcome switch
    {
        RecipeRunOutcome.Repaired or RecipeRunOutcome.Clear => "ready",
        RecipeRunOutcome.RepairAvailable or RecipeRunOutcome.RestartRequired or RecipeRunOutcome.NeedsAttention => "attention",
        _ => "incomplete"
    };

    // Fix it asks first, in place, and only then something can be changed.
    private void AddRepairActions(StackPanel host, WrapPanel actions, RepairLook look)
    {
        if (look is { Outcome: RecipeRunOutcome.RepairAvailable, Changed: false } && WrongStart(look.Recipe) is null)
        {
            var confirm = new StackPanel { Visibility = Visibility.Collapsed };
            var fix = ResultsButton(LocalizedText.Get("Str_Results_Fix"), "PrimaryButton");
            fix.Click += (_, _) =>
            {
                confirm.Visibility = Visibility.Visible;
                Anim.FadeIn(confirm);
                actions.Visibility = Visibility.Collapsed;
            };
            actions.Children.Add(fix);
            BuildRepairConfirm(confirm, actions, look);
            host.Children.Add(confirm);
        }
        // Nobody knows how it ended, so it doesn't run again before a person has looked at its record.
        if (look.OpenBefore || look is { Changed: true, Outcome: not (RecipeRunOutcome.Repaired or RecipeRunOutcome.RestartRequired) } && !App.DemoMode)
        {
            var records = ResultsButton(LocalizedText.Get("Str_Review_Title"), "PrimaryButton");
            records.Click += (_, _) => SelectPage("History");
            actions.Children.Add(records);
        }
        var again = CheckAgainButton(besideFilled: actions.Children.Count > 0);
        again.Click += async (_, _) => await RunRepairFromReportAsync(look);
        actions.Children.Add(again);
    }

    private async Task RunRepairFromReportAsync(RepairLook look, bool fix = false, RepairTarget? target = null, IReadOnlyDictionary<string, string>? inputs = null)
    {
        if (readCancellation is not null || workflowOutputActive || WindowsBench.List.Find(look.Recipe.Id) is not { } repair) return;
        // From History the page isn't open, and what runs always shows under its own tab.
        ShowToolsWorkspace();
        OpenRepair(repair);
        if (CheckTabs.SelectedItem is CheckTab { Repair: not null } tab) await RunRepairPageAsync(tab, repair, fix, target, inputs);
    }

    private void BuildRepairConfirm(StackPanel confirm, WrapPanel actions, RepairLook look)
    {
        var body = new StackPanel();
        var title = Body(LocalizedText.Get("Str_Results_ConfirmTitle"), 15, new Thickness(0, 0, 0, 8));
        title.FontWeight = FontWeights.SemiBold;
        body.Children.Add(title);

        var now = ResultsButton(LocalizedText.Get("Str_Results_FixNow"), "PrimaryButton");
        var target = look.Targets.Count == 1 ? look.Targets[0] : null;
        var values = look.Inputs.ToDictionary(input => input.Option, input => input.Default, StringComparer.Ordinal);
        void Ready() => now.IsEnabled = (look.Targets.Count == 0 || target is not null) && WindowsRepairs.Accepts(look, target, values);

        if (target is not null) body.Children.Add(Body("•  " + LocalizedText.Of(target.Label), 13, new Thickness(0, 0, 0, 4)));
        else if (look.Targets.Count > 1)
        {
            var about = Body("", 12, new Thickness(0, 0, 0, 10), "MutedTextBrush");
            var which = new ComboBox { ItemsSource = look.Targets.Select(one => new ShownTarget(one)).ToArray(), MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 4) };
            which.SelectionChanged += (_, _) =>
            {
                target = (which.SelectedItem as ShownTarget)?.Target;
                about.Text = LocalizedText.Of(target?.Detail ?? "");
                Ready();
            };
            // One with a fault is most likely the one. Where none has a fault, a person has to say which.
            if (look.Targets[0].Status == CheckStatus.Problem) which.SelectedIndex = 0;
            AddLabeled(body, LocalizedText.Get("Str_Repair_Which"), which);
            body.Children.Add(about);
        }
        foreach (var input in look.Inputs)
        {
            FrameworkElement field;
            if (input.Choices.Count > 0)
            {
                var list = new ComboBox { ItemsSource = input.Choices, SelectedItem = input.Default, MinWidth = 90, HorizontalAlignment = HorizontalAlignment.Left };
                list.SelectionChanged += (_, _) => { values[input.Option] = list.SelectedItem as string ?? ""; Ready(); };
                field = list;
            }
            else
            {
                var text = new TextBox { Text = input.Default, MinWidth = 90, HorizontalAlignment = HorizontalAlignment.Left };
                text.TextChanged += (_, _) => { values[input.Option] = text.Text.Trim(); Ready(); };
                field = text;
            }
            field.Margin = new Thickness(0, 0, 0, 10);
            AddLabeled(body, LocalizedText.Of(input.Label), field);
        }
        body.Children.Add(Body(LocalizedText.Of(look.Recipe.Action?.Effects ?? ""), 13, new Thickness(0, 0, 0, 4)));
        body.Children.Add(Body(LocalizedText.Get("Str_Results_ConfirmNote"), 12, new Thickness(0, 6, 0, 10), "MutedTextBrush"));

        now.Click += async (_, _) => await RunRepairFromReportAsync(look, fix: true, target, new Dictionary<string, string>(values, StringComparer.Ordinal));
        AddConfirmButtons(confirm, actions, body, now);
        Ready();
    }

    /// <summary>What a repair can be pointed at, as the list shows it.</summary>
    private sealed record ShownTarget(RepairTarget Target)
    {
        public override string ToString() => LocalizedText.Of(Target.Label);
    }

    private static void AddLabeled(StackPanel body, string label, FrameworkElement field)
    {
        body.Children.Add(Body(label, 13, new Thickness(0, 0, 0, 4)));
        AutomationProperties.SetName(field, label);
        body.Children.Add(field);
    }
}
