using System.IO;
using System.Text;
using System.Windows;
using KillerBench.Engine;

namespace KillerBench.Shell;

public partial class MainWindow
{
    private void OnBrowseFileReviewFolder(object sender, RoutedEventArgs e)
    {
        var picker = new Controls.FileDialog(Controls.FileDialogMode.Folder) { Title = Controls.LocalizedText.Get("Str_FileReview_FolderTip"), Multiselect = false, HideFilesInFolderMode = true, AcceptHighlightedFolder = true };
        if (picker.ShowDialog(this) == true) FileReviewFolder.Text = picker.FileName;
    }

    private async void OnReviewDuplicates(object sender, RoutedEventArgs e) =>
        await RunFileReviewAsync(duplicates: true);

    private async void OnReviewLargeFiles(object sender, RoutedEventArgs e) =>
        await RunFileReviewAsync(duplicates: false);

    private async Task RunFileReviewAsync(bool duplicates)
    {
        if (readCancellation is not null) return;
        string folder = FileReviewFolder.Text.Trim().Trim('"');
        if (folder.Length == 0) { Report(Controls.LocalizedText.Get("Str_FileReview_FolderTip")); return; }
        using var stop = new CancellationTokenSource();
        readCancellation = stop;
        ReviewDuplicatesButton.IsEnabled = false;
        ReviewLargeFilesButton.IsEnabled = false;
        MainWorkflow.IsEnabled = false;   // locks the check tabs with it
        CancelButton.IsEnabled = true;
        BeginWorkflowOutput(WorkflowKind.Storage);
        SetScanLight("running", Controls.LocalizedText.Format("Str_Ui_Reading", Controls.LocalizedText.Get("Str_FileReview_Header")));
        AppendWorkflowOutput(duplicates ? "Reviewing duplicate files without changing them..." : "Reviewing large files without changing them...");
        try
        {
            string summary;
            bool complete;
            if (duplicates)
            {
                DuplicateFileReviewResult result = await DuplicateFileReview.ScanAsync(folder, token: stop.Token);
                stop.Token.ThrowIfCancellationRequested();
                complete = result.Complete;
                var text = new StringBuilder("DUPLICATE FILE REVIEW\nFolder: " + result.Root + "\nFiles examined: " + result.FilesExamined + "\nFiles large enough to compare: " + result.CandidateFiles + "\nDuplicate groups: " + result.Groups.Count + "\n\n");
                foreach (DuplicateFileGroup group in result.Groups)
                    text.AppendLine(group.Files.Count + " files | " + group.Length + " bytes | " + group.Sha256).AppendJoin('\n', group.Files.Select(file => "  " + file.Path)).AppendLine();
                summary = text.AppendLine().Append(result.Detail).ToString();
                CompleteFileReview("Duplicate file review", complete, summary,
                    result.FilesExamined, "Duplicate groups", result.Groups.Count);
            }
            else
            {
                LargeFileReviewResult result = await LargeFileReview.ScanAsync(folder, token: stop.Token);
                stop.Token.ThrowIfCancellationRequested();
                complete = result.Complete;
                var text = new StringBuilder("LARGE FILE REVIEW\nFolder: " + result.Root + "\nFiles examined: " + result.FilesExamined + "\nLarge files: " + result.Files.Count + "\n\n");
                foreach (LargeFile file in result.Files) text.AppendLine(file.Length + " bytes | " + file.LastWriteTimeUtc.ToString("O") + " | " + file.Path);
                summary = text.AppendLine().Append(result.Detail).ToString();
                CompleteFileReview("Large file review", complete, summary,
                    result.FilesExamined, "Large files", result.Files.Count);
            }
        }
        catch (OperationCanceledException)
        { CompleteStoppedFileReview(duplicates, folder, "canceled", "Folder review stopped before a complete result was available."); }
        catch (Exception error) when (error is ArgumentException or DirectoryNotFoundException or IOException or UnauthorizedAccessException)
        { CompleteStoppedFileReview(duplicates, folder, "unavailable", error.Message); }
        finally
        {
            readCancellation = null;
            CompleteWorkflowOutput();
            ReviewDuplicatesButton.IsEnabled = true;
            ReviewLargeFilesButton.IsEnabled = true;
            MainWorkflow.IsEnabled = true;
            CancelButton.IsEnabled = false;
        }
    }

    private void CompleteStoppedFileReview(bool duplicates, string folder, string outcome, string detail)
    {
        string title = duplicates ? "Duplicate file review" : "Large file review";
        string status = title + " " + outcome + ". Coverage is incomplete. No files changed.";
        AppendWorkflowOutput(status + "\nFolder: " + folder + "\n" + detail);
        RegisterWorkflowResult(new WorkflowResult(WorkflowKind.Storage, Environment.MachineName, DateTimeOffset.UtcNow,
            status,
            [new WorkflowCheck("Selected folder", CheckState.Information, folder),
             new WorkflowCheck("Files examined", CheckState.Unknown, "No completed file count is available for this attempt."),
             new WorkflowCheck("Review coverage", CheckState.Unknown, detail + " This attempt does not establish that every file was examined.")],
            [], "Read-only file review. No journal was written."), title);
        Report(status);
        SetScanLight("incomplete", status);
    }

    private void CompleteFileReview(string title, bool complete, string rawOutput, int filesExamined,
        string resultLabel, int resultCount)
    {
        AppendWorkflowOutput(rawOutput);
        var checks = new[]
        {
            new WorkflowCheck("Files examined", CheckState.Information, filesExamined + " files were examined in the selected folder."),
            new WorkflowCheck(resultLabel, resultCount == 0 ? CheckState.Clear : CheckState.Attention,
                resultCount == 0 ? "No matching files were identified." : resultCount + " matching result" + (resultCount == 1 ? " was" : "s were") + " identified. Review the raw output before choosing any action."),
            new WorkflowCheck("Review coverage", complete ? CheckState.Clear : CheckState.Unknown,
                complete ? "The selected folder review completed within its safety limits." : "The selected folder review was incomplete. Results do not establish that every file was examined.")
        };
        string status = complete ? title + " complete. No files changed." : title + " is incomplete. No files changed.";
        RegisterWorkflowResult(new WorkflowResult(WorkflowKind.Storage, Environment.MachineName, DateTimeOffset.UtcNow,
            status, checks, [], "Read-only file review. No journal was written."), title);
        Report(status);
        SetScanLight(complete ? "ready" : "incomplete", status);
    }
}
