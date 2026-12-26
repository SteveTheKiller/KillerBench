// Log files that are picked or dropped on the window. Engine.Linux/SavedLog.cs reads them. What stands in one says how things were on the computer
// that wrote it, so it colors nothing on Home and offers no repair.
using System.IO;
using System.Windows.Input;
using Avalonia.Platform.Storage;
using KillerBench.Controls;
using KillerBench.Engine.Linux;

namespace KillerBench.Shell;

public partial class MainWindow
{
    private const string OpenLogText = "Str_Shortcuts_OpenEvidence";
    private static readonly RoutedUICommand OpenLogCommand = new();

    /// <summary>The keys for files. Captures belong to Windows.</summary>
    private static KsBinding[] KsCaptureRows => [new("Ctrl+O", OpenLogText, KsCat.File, "O")];

    private void BindCaptureShortcuts()
    {
        BindShortcutCommand(OpenLogCommand, OpenLogText, () => Idle, OnOpenLog);
        SetShortcutHint(OpenLogButton, OpenLogText);
    }

    private void InitializeSources()
    {
        Avalonia.Input.DragDrop.SetAllowDrop(this, true);
        AddHandler(Avalonia.Input.DragDrop.DragOverEvent, (_, e) =>
        {
            e.DragEffects = Idle && e.DataTransfer.Contains(Avalonia.Input.DataFormat.File) ? Avalonia.Input.DragDropEffects.Copy : Avalonia.Input.DragDropEffects.None;
            e.Handled = true;
        });
        AddHandler(Avalonia.Input.DragDrop.DropEvent, async (_, e) =>
        {
            e.Handled = true;
            await OpenLogsAsync([.. (e.DataTransfer.TryGetFiles() ?? []).Select(file => file.TryGetLocalPath()).OfType<string>()]);
        });
    }

    private async void OnOpenLog(object? sender, RoutedEventArgs e)
    {
        if (!Idle) return;
        // Most logs on Linux have no ending of their own, so none is asked for.
        var picker = new Controls.FileDialog(FileDialogMode.Open) { Filter = LocalizedText.Get("Str_Dlg_AllFiles") + "|*.*", Title = LocalizedText.Get(OpenLogText), Multiselect = true };
        if (picker.ShowDialog(this) == true) await OpenLogsAsync(picker.FileNames);
    }

    /// <summary>One file shows its report. Several stand in History, where each can be opened.</summary>
    private async Task OpenLogsAsync(IReadOnlyList<string> paths)
    {
        if (paths.Count == 0 || !MayRun()) return;
        using var stop = new CancellationTokenSource();
        var read = new List<PageReport>();
        string? unread = null;
        readCancellation = stop;
        SetBusy(true);
        try
        {
            foreach (string path in paths)
            {
                string name = Path.GetFileName(path);
                Report(LocalizedText.Format("Str_Ui_Reading", name));
                try
                {
                    var (log, found) = await Desk.Current.OpenLogAsync(path, stop.Token);
                    read.Add(new("log " + log.Source, () => name, found, []) { Log = log });
                }
                catch (IncompleteException error) { unread = LocalizedText.Format("Str_Ui_Error", name, LocalizedText.Of(error.Message)); }
            }
        }
        catch (OperationCanceledException) { unread = LocalizedText.Get("Str_Ui_ReadStopped"); }
        finally
        {
            readCancellation = null;
            SetBusy(false);
        }
        foreach (var report in read) Register(report, show: paths.Count == 1);
        if (paths.Count > 1 && read.Count > 0) WorkspaceNavigation.SelectedIndex = 2;
        // Last, or the footer would only tell of the ones that worked.
        if (unread is not null) Report(unread);
    }
}
