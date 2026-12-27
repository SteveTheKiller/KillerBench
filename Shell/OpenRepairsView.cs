using System.IO;
using System.Security;
using System.Windows;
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
        bool shownBefore = OpenRepairs.Visibility == Visibility.Visible;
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
        if (!shownBefore) Controls.Anim.FadeIn(OpenRepairs);
        OpenRepairs.Children.Add(Heading(LocalizedText.Get("Str_Review_Title"), 13));
        OpenRepairs.Children.Add(Body(unreadable ?? LocalizedText.Get("Str_Review_Hint"), 12, new Thickness(0, 0, 0, 8), "MutedTextBrush"));
        foreach (var repair in shown) OpenRepairs.Children.Add(OpenRepairCard(repair));
    }

    private Border OpenRepairCard(OpenRepair repair)
    {
        string title = OpenRepairTitle(repair);
        string about = string.Join(" ", new[]
        {
            repair.StartedUtc is { } started ? LocalizedText.Format("Str_Review_Started", started.ToLocalTime().ToString("g")) : null,
            repair.InUse ? LocalizedText.Get("Str_Review_InUse") : repair.State switch
            {
                OpenRepairState.WaitsForRestart when rechecks.GetValueOrDefault(repair.Id) is not { Confirmed: true } => LocalizedText.Get("Str_Review_Waits"),
                OpenRepairState.Unreadable => LocalizedText.Get("Str_Review_Damaged"),
                _ => null
            }
        }.OfType<string>());
        var seen = rechecks.GetValueOrDefault(repair.Id);
        return Review(new(title, about)
        {
            Answer = seen is null ? null : ReviewAnswer(seen.Row, title),
            Confirmed = seen is { Confirmed: true },
            InUse = repair.InUse,
            Running = recheckRunning == repair.Id,
            Free = recheckRunning is null,
            CanLook = repair.State != OpenRepairState.Unreadable,
            // Nobody can look at a damaged record, so that one can be closed right away.
            CanClose = seen is not null || repair.State == OpenRepairState.Unreadable,
            Look = async () => await CheckOpenRepairAsync(repair),
            Close = async () => await CloseOpenRepairAsync(repair),
            Stop = () => readCancellation?.Cancel()
        });
    }

    private string OpenRepairTitle(OpenRepair repair) => WindowsReviews.TitleOf(repair, Desk) is { } title ? LocalizedText.Of(title) : repair.Identity?.RecipeId ?? LocalizedText.Get("Str_Review_Unknown");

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
            Report(() => OpenRepairTitle(repair) + ": " + LocalizedText.Of(seen.Row.Detail));
            SetScanLight(seen.Row.Status switch { CheckStatus.Problem => "attention", CheckStatus.Incomplete => "incomplete", _ => "ready" }, () => LocalizedText.Of(seen.Row.Detail));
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
