using System.IO;
using System.Security;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using KillerBench.Controls;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Windows;

namespace KillerBench.Shell;

// Repairs that were started and that nothing has confirmed, at the top of History. The records are the ones of the command line too, so
// one that was cut off there shows up here. Looking again repairs nothing, and only a person closes a record.
public partial class MainWindow
{
    // What the looks said since History was opened. A look counts only for the record as it was then.
    private readonly Dictionary<string, RepairRecheck> rechecks = new(StringComparer.Ordinal);
    private string? recheckRunning;

    private void ShowOpenRepairs()
    {
        rechecks.Clear();
        BuildOpenRepairs();
    }

    private void BuildOpenRepairs()
    {
        OpenRepairs.Children.Clear();
        OpenRepairs.Visibility = Visibility.Collapsed;
        if (App.DemoMode) return;
        IReadOnlyList<OpenRepair> open;
        string? unreadable = null;
        try { open = Desk.Store.ListOpen(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { (open, unreadable) = ([], error.Message); }
        OpenRepair[] shown = [.. open, .. rechecks.Values.Where(check => check.Confirmed).Select(check => check.Open)];
        if (shown.Length == 0 && unreadable is null) return;

        OpenRepairs.Visibility = Visibility.Visible;
        OpenRepairs.Children.Add(Heading(LocalizedText.Get("Str_Review_Title"), 13));
        OpenRepairs.Children.Add(Body(unreadable ?? LocalizedText.Get("Str_Review_Hint"), 12, new Thickness(0, 0, 0, 8), "MutedTextBrush"));
        foreach (var repair in shown) OpenRepairs.Children.Add(OpenRepairCard(repair));
    }

    private Border OpenRepairCard(OpenRepair repair)
    {
        string title = OpenRepairTitle(repair);
        var body = new StackPanel();
        var name = Body(title, 13, new Thickness(0, 0, 0, 2));
        name.FontWeight = FontWeights.SemiBold;
        body.Children.Add(name);
        body.Children.Add(Body(string.Join(" ", new[]
        {
            repair.StartedUtc is { } started ? LocalizedText.Format("Str_Review_Started", started.ToLocalTime().ToString("g")) : null,
            repair.InUse ? LocalizedText.Get("Str_Review_InUse") : repair.State switch
            {
                OpenRepairState.WaitsForRestart when rechecks.GetValueOrDefault(repair.Id) is not { Confirmed: true } => LocalizedText.Get("Str_Review_Waits"),
                OpenRepairState.Unreadable => LocalizedText.Get("Str_Review_Damaged"),
                _ => null
            }
        }.OfType<string>()), 12, new Thickness(0), "MutedTextBrush"));

        var seen = rechecks.GetValueOrDefault(repair.Id);
        if (seen is not null)
        {
            var answer = BuildResultsTable([seen.Row], row => row.Length > 0 ? row : title, detail => detail);
            answer.Margin = new Thickness(0, 10, 0, 0);
            body.Children.Add(answer);
            if (seen.Confirmed) body.Children.Add(Body(LocalizedText.Get("Str_Review_Confirmed"), 13, new Thickness(0, 8, 0, 0), StatusBrush("StatusClearTextBrush")));
        }
        if (seen is { Confirmed: true } || repair.InUse) return AreaCard(body);

        var actions = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        void Add(string key, RoutedEventHandler click, bool enabled = true)
        {
            var button = ResultsButton(LocalizedText.Get(key), "OutlineButton");
            button.Margin = new Thickness(0, 0, 8, 0);
            button.IsEnabled = enabled;
            AutomationProperties.SetName(button, LocalizedText.Get(key) + ": " + title);
            button.Click += click;
            actions.Children.Add(button);
        }
        if (recheckRunning == repair.Id) Add("Str_Main_Stop", (_, _) => readCancellation?.Cancel());
        else
        {
            bool free = recheckRunning is null;
            if (repair.State != OpenRepairState.Unreadable) Add("Str_Results_CheckAgain", async (_, _) => await CheckOpenRepairAsync(repair), free);
            // Nobody can look at a damaged record, so that one can be closed right away.
            if (seen is not null || repair.State == OpenRepairState.Unreadable)
            {
                Add("Str_Review_Close", async (_, _) => await CloseOpenRepairAsync(repair), free);
                body.Children.Add(Body(LocalizedText.Get("Str_Review_CloseNote"), 12, new Thickness(0, 8, 0, 0), "MutedTextBrush"));
            }
        }
        body.Children.Add(actions);
        return AreaCard(body);
    }

    private string OpenRepairTitle(OpenRepair repair) => WindowsReviews.TitleOf(repair, Desk) ?? repair.Identity?.RecipeId ?? LocalizedText.Get("Str_Review_Unknown");

    private async Task CheckOpenRepairAsync(OpenRepair repair)
    {
        if (readCancellation is not null || workflowOutputActive || RefuseForUpdate()) return;
        using var stop = new CancellationTokenSource();
        readCancellation = stop;
        recheckRunning = repair.Id;
        SetWorkspaceBusy(true);
        SetScanLight("running", LocalizedText.Get("Str_Ui_Working"));
        BuildOpenRepairs();
        try
        {
            var desk = Desk;
            var seen = await Task.Run(() => WindowsReviews.CheckAsync(repair, desk, stop.Token));
            rechecks[repair.Id] = seen;
            Report(OpenRepairTitle(repair) + ": " + seen.Row.Detail);
            SetScanLight(seen.Row.Status switch { CheckStatus.Problem => "attention", CheckStatus.Incomplete => "incomplete", _ => "ready" }, seen.Row.Detail);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException or SecurityException)
        {
            Report(OpenRepairTitle(repair) + ": " + error.Message);
            SetScanLight("incomplete", error.Message);
        }
        finally
        {
            readCancellation = null;
            recheckRunning = null;
            SetWorkspaceBusy(false);
            BuildOpenRepairs();
            if (closeAfterOperation) Close();
        }
    }

    private async Task CloseOpenRepairAsync(OpenRepair repair)
    {
        if (readCancellation is not null || workflowOutputActive || RefuseForUpdate()) return;
        string title = OpenRepairTitle(repair);
        try
        {
            var outcome = await WindowsReviews.CloseAsync(rechecks.GetValueOrDefault(repair.Id)?.Open ?? repair, Desk);
            Report(LocalizedText.Format(outcome == CloseRepairOutcome.Closed ? "Str_Review_Closed" : "Str_Review_NotClosed", title));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { Report(title + ": " + error.Message); }
        rechecks.Remove(repair.Id);
        BuildOpenRepairs();
    }
}
