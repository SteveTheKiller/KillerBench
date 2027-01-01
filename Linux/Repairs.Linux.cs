// Repairs in the Linux window. Every one belongs to a check, and the row of that check offers it. It has a tab of its own: its page says what
// it does, a look changes nothing, and a repair runs only for what a person has read and confirmed. Shell/RepairPageView.cs does this for Windows.
using KillerBench.Controls;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Primitives;
using KillerBench.Engine.Linux;

namespace KillerBench.Shell;

public partial class MainWindow
{
    // The window stays open until a repair has ended or goes on without it.
    private bool repairRunning, closeAfterOperation;

    private static string RepairKey(LinuxRepair repair) => "repair " + repair.Id;

    private void OpenRepair(LinuxRepair repair) => OpenPage(RepairKey(repair), key => CheckTab.ForRepair(key, repair));

    // ---- The page ----

    private static string WhatItDoes(LinuxRepair repair) =>
        LocalizedText.Of(repair.Effects) + (repair.NoWayBack ? "\n" + LocalizedText.Of(Engine.Core.Texts.Wording.NoWayBack) : "");

    private void BuildRepairPage(LinuxRepair repair)
    {
        PageBody.Children.Clear();
        PageBody.Children.Add(Heading(LocalizedText.Get("Str_Results_ConfirmTitle"), 13));
        PageBody.Children.Add(Body(WhatItDoes(repair), 13, new Thickness(0, 0, 0, 14)));
        PageBody.Children.Add(Heading(LocalizedText.Get("Str_Repair_Steps"), 13));
        PageBody.Children.Add(Facts(RepairSteps(repair)));
        if (NoWay(repair) is not { } why) return;
        PageBody.Children.Add(Heading(LocalizedText.Get("Str_Report_NextStep"), 13));
        PageBody.Children.Add(Body(LocalizedText.Of(why.Explain()), 13, new Thickness(0, 0, 0, 4)));
        if (why.Install is { } command) PageBody.Children.Add(CopyButton(command));
    }

    /// <summary>Puts a command on the clipboard. It stands under the text that shows it, because it is too long to type.</summary>
    private static Button CopyButton(string command)
    {
        var copy = ResultsButton(LocalizedText.Get("Str_About_CopyCommand"), "OutlineButton");
        copy.Margin = new Thickness(0, 4, 8, 6);
        copy.Click += (_, _) => KillerFamily.Compat.Clipboard.SetText(command);
        return copy;
    }

    // From the first look to the proof. It says beforehand where the password is asked for.
    private static IEnumerable<(string Title, string About)> RepairSteps(LinuxRepair repair)
    {
        static string L(string key) => LocalizedText.Get(key);
        yield return (L("Str_Repair_StepLook"), L("Str_Repair_StepLookHint") + (Desk.Current.AsksToLook(repair) ? " " + L("Str_Repair_Password") : ""));
        if (repair.Choice is not null) yield return (L("Str_Repair_StepChoose"), L("Str_Repair_StepChooseHint"));
        yield return (L("Str_Repair_StepConfirm"), L("Str_Repair_StepConfirmHint") + " " + L(Desk.Current.AsksToRepair(repair) ? "Str_Repair_Password" : "Str_Repair_NoPassword"));
        yield return (L("Str_Repair_StepProof"), LocalizedText.Format("Str_Repair_Proven", LocalizedText.Of(repair.Scope)));
    }

    /// <summary>Why this repair can't be done from here, although it is offered on this system. Null when it can.</summary>
    private static HelperAnswer? NoWay(LinuxRepair repair) => Desk.Current.AsksToRepair(repair) ? Desk.Current.NoHelper : null;

    // ---- Running ----

    /// <summary>Looks what the repair would do. With something picked, it looks at exactly that.</summary>
    private async Task LookAtRepairAsync(LinuxRepair repair, IReadOnlyDictionary<string, string>? picked = null)
    {
        if (!MayRun()) return;
        using var stop = new CancellationTokenSource();
        var desk = Desk.Current;
        var started = DateTimeOffset.UtcNow;
        var run = new RepairRun(repair, picked ?? new Dictionary<string, string>());
        BeginRun(stop, RepairKey(repair), run.Title, null);
        if (desk.AsksToLook(repair)) AppendOutput(LocalizedText.Get("Str_Repair_Password"));
        try
        {
            run = await desk.LookAsync(repair, run.Options, stop.Token);
            // One thing on the list is no choice. Where that takes the password again, the person starts it.
            if (run is { Options.Count: 0, Preview.Choices: [var only], Repair.Choice: { } choice } && !desk.AsksToLook(repair))
                run = await desk.LookAsync(repair, new Dictionary<string, string> { [choice.Option] = only.Value }, stop.Token);
        }
        catch (OperationCanceledException) { run = run with { Preview = null, Answer = null }; }
        catch (Exception error) { run = run with { Preview = null, Answer = new(HelperEnd.Lost) { Said = error.Message } }; }
        var report = await RepairReportAsync(run, started, [], []);
        EndRun(null);
        Register(report, show: true);
    }

    /// <summary>Repairs exactly what this look found and a person confirmed. The helper looks again by itself first.</summary>
    private async Task FixAsync(RepairRun found)
    {
        if (!MayRun() || found is not { CanFix: true, Preview.Confirmation: { } confirmed }) return;
        ShowRepair(found.Repair);
        using var stop = new CancellationTokenSource();
        var desk = Desk.Current;
        var started = DateTimeOffset.UtcNow;
        BeginRun(stop, RepairKey(found.Repair), found.Title, null);
        if (desk.AsksToRepair(found.Repair)) AppendOutput(LocalizedText.Get("Str_Repair_Password"));
        repairRunning = true;
        var progress = new Progress<HelperReply>(reply => { if (reply.Text is { } text) AppendOutput(text); });
        HelperAnswer? answer = null;
        try
        {
            answer = await desk.AskAsync(new(HelperRequest.CurrentVersion, HelperTask.Repair)
            {
                Repair = found.Repair.Id, Options = found.Options.Count > 0 ? new(found.Options, StringComparer.Ordinal) : null, Confirmed = confirmed
            }, progress, stop.Token);
        }
        // Said only when it is certain that nothing had started.
        catch (OperationCanceledException) { }
        catch (Exception error) { answer = new(HelperEnd.Lost) { Said = error.Message }; }
        // It can have left a record or closed one, so the list from before isn't believed anymore.
        systemRecords = null;
        var run = found with { Fixing = true, Answer = answer };
        var (plan, after) = await CheckAfterAsync(run, stop.Token);
        var report = await RepairReportAsync(run, started, plan, after);
        repairRunning = false;
        EndRun(null);
        Register(report, show: true);
        if (!closeAfterOperation) return;
        closeAfterOperation = false;
        Close();
    }

    // The check that offered the repair runs again, so its row, its area and Home follow. What it said before is out of date now. One that
    // takes minutes doesn't run by itself. Then nobody knows how it stands, and that is what the area says.
    private async Task<(LinuxCheck[] Plan, IReadOnlyList<CheckResult> Results)> CheckAfterAsync(RepairRun run, CancellationToken token)
    {
        if (!run.Changed || LinuxChecks.Find(run.Repair.Check) is not { } check || check.Slow && !latest.ContainsKey(check.Id)) return ([], []);
        if (check.Slow) return ([check], []);
        AppendOutput(check.Title);
        try { return ([check], (await Desk.Current.ScanAsync([check], new Progress<CheckResult>(), token)).Checks); }
        catch (OperationCanceledException) { return ([check], []); }
        catch (Exception error) { AppendOutput(error.Message); return ([check], []); }
    }

    private static async Task<PageReport> RepairReportAsync(RepairRun run, DateTimeOffset started, LinuxCheck[] plan, IReadOnlyList<CheckResult> after)
    {
        string system = await Task.Run(() => Desk.Current.SystemName);
        return new(RepairKey(run.Repair), () => run.Repair.Title, new(system, started, DateTimeOffset.UtcNow - started, [run.Row, .. after]), plan) { Repair = run };
    }

    /// <summary>What runs always shows under its own tab, also when it is started from History or from another page's row.</summary>
    private void ShowRepair(LinuxRepair repair)
    {
        ShowToolsWorkspace();
        OpenRepair(repair);
        SetOutputOpen(false);
    }

    /// <summary>A click on an offered repair looks at once, because that changes nothing. Where the look asks for the password, the page says so first.</summary>
    private async void FollowOffer(LinuxRepair repair)
    {
        if (!Idle) return;
        ShowRepair(repair);
        if (!Desk.Current.AsksToLook(repair)) await LookAtRepairAsync(repair);
    }

    // ---- The report ----

    /// <summary>One button for each repair that fits what the check found, and one for looking with the password where this account couldn't.</summary>
    private StackPanel? Offers(PageReport report, CheckResult row, LinuxRepair? except = null)
    {
        var buttons = new StackPanel();
        foreach (var repair in row.Repairs.Where(id => id != except?.Id).Select(LinuxRepairs.Find).OfType<LinuxRepair>())
        {
            var button = OfferButton(LocalizedText.Of(repair.Title));
            button.Click += (_, _) => FollowOffer(repair);
            buttons.Children.Add(button);
        }
        if (DeeperOffer(report, row) is { } look) buttons.Children.Add(look);
        foreach (var next in buttons.Children.Skip(1)) next.Margin = new Thickness(0, 4, 0, 0);
        return buttons.Children.Count > 0 ? buttons : null;
    }

    /// <summary>The column is narrow, so a long name takes two lines.</summary>
    private Button OfferButton(string name)
    {
        var button = ResultsButton("", "OutlineButton");
        button.Content = new TextBlock { Text = name, TextWrapping = TextWrapping.Wrap };
        System.Windows.Automation.AutomationProperties.SetName(button, name);
        return button;
    }

    // The headline is about the repair. The check that ran again can still show something else.
    private static (string Headline, string Explain, string Tone) RepairWords(PageReport report, RepairRun run)
    {
        static string L(string key) => LocalizedText.Get(key);
        return run.End switch
        {
            RepairEnd.Repaired => (L("Str_Results_Fixed"), L(report.Scan.Checks.Count == 1 ? "Str_Repair_FixedUnseen"
                : report.Scan.Checks.Skip(1).Any(row => row.Status == CheckStatus.Problem) ? "Str_Repair_FixedMore" : "Str_Results_FixedDetail"), "StatusClearTextBrush"),
            RepairEnd.Restart => (L("Str_Recipe_RestartRequired"), L("Str_Repair_RestartDetail"), "StatusLookTextBrush"),
            RepairEnd.OpenBefore => (L("Str_Review_StillOpen"), L("Str_Review_StillOpenDetail"), "StatusLookTextBrush"),
            RepairEnd.Unproven => (L("Str_Recipe_VerificationIncomplete"), L("Str_Repair_UnprovenDetail"), "StatusLookTextBrush"),
            RepairEnd.Ready => (L("Str_Recipe_RepairAvailable"), NoWay(run.Repair) is { } why ? LocalizedText.Of(why.Explain()) : L("Str_Results_CanFixAll"), "StatusFixTextBrush"),
            RepairEnd.Choose => (L("Str_Recipe_RepairAvailable"), L("Str_Repair_ChooseDetail") + (Desk.Current.AsksToLook(run.Repair) ? " " + L("Str_Repair_Password") : ""), "StatusFixTextBrush"),
            RepairEnd.Nothing => (L("Str_Repair_Nothing"), L("Str_Repair_NothingDetail"), "StatusClearTextBrush"),
            RepairEnd.NotHere => (L("Str_Results_OneProblem"), L("Str_Results_CantFix"), "StatusLookTextBrush"),
            RepairEnd.NotDone => (L("Str_Recipe_Stopped"), L("Str_Repair_UnknownDetail"), "TextBrush"),
            _ when run.Answer is { Kind: HelperEnd.NotInstalled } missing => (L("Str_Recipe_Unknown"), LocalizedText.Of(missing.Explain()), "TextBrush"),
            _ => (L(run.Answer is null ? "Str_Recipe_Stopped" : "Str_Recipe_Unknown"), L("Str_Repair_UnknownDetail"), "TextBrush")
        };
    }

    private static string RepairLight(RepairRun run) => run.End switch
    {
        RepairEnd.Repaired or RepairEnd.Nothing => "ready",
        RepairEnd.Choose or RepairEnd.Ready or RepairEnd.NotHere or RepairEnd.Restart => "attention",
        _ => "incomplete"
    };

    // Fix it asks first, in place, and only then something can be changed. An older report only looks again, because its finding may be gone.
    private void AddRepairActions(StackPanel host, PageReport report, RepairRun run)
    {
        bool newest = ReferenceEquals(LatestReport(report.Key), report);
        var actions = new WrapPanel { Margin = new Thickness(0, 4, 0, 12) };
        var confirm = new StackPanel { Visibility = Visibility.Collapsed };
        if (newest && run.CanFix && NoWay(run.Repair) is null)
        {
            var fix = ResultsButton(LocalizedText.Get("Str_Results_Fix"), "PrimaryButton");
            fix.Click += (_, _) =>
            {
                confirm.Visibility = Visibility.Visible;
                Anim.FadeIn(confirm);
                actions.Visibility = Visibility.Collapsed;
            };
            actions.Children.Add(fix);
            BuildRepairConfirm(confirm, actions, run);
        }
        bool filled = actions.Children.Count > 0 || run.IsOpen;
        // Also where already the look needs the part that isn't installed.
        if (newest && run.End is RepairEnd.Ready or RepairEnd.Unknown && NoWay(run.Repair)?.Install is { } command) actions.Children.Add(CopyButton(command));
        // Nobody knows how it ended, so it doesn't run again before a person has looked at its record.
        if (run.IsOpen)
        {
            var records = ResultsButton(LocalizedText.Get("Str_Review_Title"), "PrimaryButton");
            records.Click += (_, _) => { if (Idle) WorkspaceNavigation.SelectedIndex = 2; };
            actions.Children.Add(records);
        }
        var again = CheckAgainButton(filled);
        again.Click += async (_, _) =>
        {
            if (!MayRun()) return;
            ShowRepair(run.Repair);
            await LookAtRepairAsync(run.Repair);
        };
        actions.Children.Add(again);
        foreach (var button in actions.Children.OfType<Button>()) button.Margin = new Thickness(0, 0, 8, 6);
        host.Children.Add(actions);
        host.Children.Add(confirm);
        if (newest && run is { End: RepairEnd.Choose, Preview.Choices: { } choices, Repair.Choice: { } choice }) AddRepairChoices(host, run.Repair, choice, choices);
    }

    /// <summary>What can be picked, one card each. A click looks closer and shows what would change, which is what a person confirms then.</summary>
    private void AddRepairChoices(StackPanel host, LinuxRepair repair, RepairChoice choice, IReadOnlyList<ProbeChoice> choices)
    {
        host.Children.Add(Heading(LocalizedText.Get("Str_Repair_Which"), 13));
        var cards = new ColumnsPanel { Margin = new Thickness(0, 0, 0, 8) };
        foreach (var item in choices)
            cards.Children.Add(MoreCard(new(LocalizedText.Of(item.Label), LocalizedText.Of(item.Detail ?? "")), async () => await LookAtRepairAsync(repair, new Dictionary<string, string> { [choice.Option] = item.Value })));
        host.Children.Add(cards);
    }

    private void BuildRepairConfirm(StackPanel confirm, WrapPanel actions, RepairRun run)
    {
        var body = new StackPanel();
        var title = Body(LocalizedText.Get("Str_Results_ConfirmTitle"), 15, new Thickness(0, 0, 0, 8));
        title.FontWeight = FontWeights.SemiBold;
        body.Children.Add(title);
        if (run.Target is { } target) body.Children.Add(Body("•  " + LocalizedText.Of(target), 13, new Thickness(0, 0, 0, 4)));
        body.Children.Add(Body(WhatItDoes(run.Repair), 13, new Thickness(0, 0, 0, 4)));
        // The confirmation covers every one of these, so every one is there, however many there are.
        if (run.Preview?.Changes is { Count: > 0 } changes)
        {
            var heading = Body(LocalizedText.Get("Str_Repair_Changes"), 13, new Thickness(0, 6, 0, 4));
            heading.FontWeight = FontWeights.SemiBold;
            body.Children.Add(heading);
            var list = new ColumnsPanel();
            foreach (var change in changes) list.Children.Add(Body("•  " + LocalizedText.Of(change.Label) + (change.Detail is null ? "" : ": " + LocalizedText.Of(change.Detail)), 12.5, new Thickness(0, 0, 12, 3)));
            body.Children.Add(list);
        }
        if (run.Undo is { } undo) body.Children.Add(Body(LocalizedText.Format("Str_Repair_Undo", undo), 13, new Thickness(0, 4, 0, 0)));
        body.Children.Add(Body(LocalizedText.Get("Str_Results_ConfirmNote") + " " + LocalizedText.Get(Desk.Current.AsksToRepair(run.Repair) ? "Str_Repair_Password" : "Str_Repair_NoPassword"), 12, new Thickness(0, 6, 0, 10), "MutedTextBrush"));
        var now = ResultsButton(LocalizedText.Get("Str_Results_FixNow"), "PrimaryButton");
        now.Click += async (_, _) => await FixAsync(run);
        AddConfirmButtons(confirm, actions, body, now);
    }

    // ---- Closing ----

    private bool closeFaded;

    /// <summary>What belongs to the person is repaired in this program, so closing it would cut the repair off halfway. One that runs as root goes on by itself.</summary>
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!repairRunning)
        {
            if (e.Cancel) return;
            SavePlace();   // MainWindow.Linux.cs
            // The fade cancels this close for its own later one, and a session takes a canceled close as a refusal to sign out.
            bool ending = e is Avalonia.Controls.WindowClosingEventArgs { CloseReason: Avalonia.Controls.WindowCloseReason.ApplicationShutdown or Avalonia.Controls.WindowCloseReason.OSShutdown };
            if (!ending && Anim.FadeOutAndClose(this, ref closeFaded)) e.Cancel = true;
            else FinishKeeping();   // SavedReports.Linux.cs
            return;
        }
        e.Cancel = true;
        closeAfterOperation = true;
        OnCancel(this, new RoutedEventArgs());
        Report(LocalizedText.Get("Str_Ui_CloseWaiting"));
    }
}
