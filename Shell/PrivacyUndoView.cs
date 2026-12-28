using System.IO;
using System.Windows;
using System.Windows.Controls;
using KillerBench.Controls;
using KillerBench.Engine;
using KillerBench.Engine.Core.Texts;
using KillerBench.Engine.Security;

namespace KillerBench.Shell;

/// <summary>Where the privacy settings are and where their changes are on record.</summary>
internal sealed record PrivacyDesk(string Folder, IPrivacyClipboardHistoryHost Clipboard, Func<PrivacyBooleanSettingDefinition, IPrivacyBooleanSettingHost> Setting)
{
    internal static PrivacyDesk ForThisAccount() => new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KillerBench", "Privacy"),
        new WindowsPrivacyClipboardHistoryHost(), setting => new WindowsPrivacyBooleanSettingHost(setting));
}

// Under the clipboard history and under the chosen privacy setting stands KillerBench's last change of it, with a button that puts the
// old value back. When that isn't safe anymore, the reason stands there instead of the button.
public partial class MainWindow
{
    /// <summary>A check puts its own in before it opens a window.</summary>
    internal static Func<PrivacyDesk> OpenPrivacy { get; set; } = PrivacyDesk.ForThisAccount;

    private PrivacyDesk Privacy => field ??= OpenPrivacy();

    // The setting is null for the clipboard history.
    private sealed record PrivacyUndo(PrivacyBooleanSettingDefinition? Setting, PrivacyUndoOffer Offer);

    private PrivacyUndo? privacyUndoRequested;
    private PrivacyUndo? clipboardUndo, settingUndo;
    private int privacyUndoLook;

    private async void RefreshPrivacyUndo()
    {
        if (!IsInitialized) return;
        clipboardUndo = settingUndo = null;
        ShowPrivacyUndo();
        await LookAtPrivacyUndoAsync();
    }

    private async System.Threading.Tasks.Task LookAtPrivacyUndoAsync()
    {
        int look = ++privacyUndoLook;
        if (App.DemoMode || PrivacySettings.Visibility != Visibility.Visible || PrivacyBooleanSettingChoice.SelectedItem is not PrivacyBooleanSettingDefinition setting) return;
        var desk = Privacy;
        var offers = await System.Threading.Tasks.Task.Run(async () => (
            Clipboard: await PrivacyClipboardHistoryExecution.OfferUndoAsync(desk.Folder, desk.Clipboard).ConfigureAwait(false),
            Setting: await PrivacyBooleanSettingExecution.OfferUndoAsync(setting, desk.Folder, desk.Setting(setting)).ConfigureAwait(false)));
        // Another setting was chosen in the meantime, and its own look is on the way.
        if (look != privacyUndoLook) return;
        clipboardUndo = new(null, offers.Clipboard);
        settingUndo = new(setting, offers.Setting);
        ShowPrivacyUndo();
    }

    private void ShowPrivacyUndo()
    {
        Show(PrivacyClipboardUndo, PrivacyClipboardUndoText, PrivacyClipboardUndoButton, clipboardUndo?.Offer);
        Show(PrivacySettingUndo, PrivacySettingUndoText, PrivacySettingUndoButton, settingUndo?.Offer);

        static void Show(StackPanel place, TextBlock text, Button button, PrivacyUndoOffer? offer)
        {
            place.Visibility = offer is null or { State: PrivacyUndoState.Nothing } ? Visibility.Collapsed : Visibility.Visible;
            if (offer is null) return;
            button.Visibility = offer.State == PrivacyUndoState.Ready ? Visibility.Visible : Visibility.Collapsed;
            string last = LocalizedText.Format("Str_Privacy_UndoLast", offer.ChangedUtc.ToLocalTime().ToString("g"), PrivacyState(offer.Before), PrivacyState(offer.RequestedEnabled));
            text.Text = offer.State switch
            {
                PrivacyUndoState.ChangedSince => last + " " + LocalizedText.Get("Str_Privacy_UndoChanged"),
                PrivacyUndoState.Managed => last + " " + LocalizedText.Get("Str_Privacy_UndoManaged"),
                PrivacyUndoState.Unfinished => last + " " + LocalizedText.Get("Str_Privacy_UndoUnfinished"),
                PrivacyUndoState.Unreadable => LocalizedText.Get("Str_Privacy_UndoUnreadable"),
                _ => last
            };
        }
    }

    private static string PrivacyState(bool? state) => LocalizedText.Get(state switch { true => "Str_Privacy_StateOn", false => "Str_Privacy_StateOff", null => "Str_Privacy_StateUnset" });

    private async void OnUndoPrivacy(object sender, RoutedEventArgs e)
    {
        if (readCancellation is not null) return;
        // Windows' own settings may have been open in the meantime, and then the reason takes the button's place.
        await LookAtPrivacyUndoAsync();
        var chosen = ReferenceEquals(sender, PrivacyClipboardUndoButton) ? clipboardUndo : settingUndo;
        if (readCancellation is not null || chosen is not { Offer: { State: PrivacyUndoState.Ready } offer }) return;
        string name = chosen.Setting is { } setting ? PrivacyTextConverter.NameOf(setting.Title) ?? setting.Title : LocalizedText.Get("Str_Privacy_ClipboardHistory");
        // Not the short "Undo" on the button: in some languages that is the same word as "Cancel" beside it.
        var question = new ConfirmDialog(name, LocalizedText.Format("Str_Privacy_UndoAsk", PrivacyState(offer.Before)), LocalizedText.Get("Str_Privacy_UndoButton")) { Owner = this };
        question.ShowDialog();
        if (!question.Confirmed) return;
        privacyUndoRequested = chosen;
        try { await StartMainWorkflowAsync(sender, e); }
        finally { privacyUndoRequested = null; }
    }

    private async System.Threading.Tasks.Task UndoPrivacyAsync(PrivacyUndo undo, IProgress<string> progress, CancellationToken token)
    {
        var desk = Privacy;
        string record = undo.Offer.JournalPath ?? throw new InvalidDataException("The recorded change is missing.");
        string title = undo.Setting?.Title ?? "Clipboard history";
        PrivacyChangeOutcome outcome;
        string detail;
        string? journal;
        if (undo.Setting is { } setting)
        {
            var result = await System.Threading.Tasks.Task.Run(() => PrivacyBooleanSettingExecution.UndoAsync(setting, record, desk.Folder, desk.Setting(setting), token: token));
            (outcome, detail, journal) = (result.Outcome, result.Detail, result.JournalPath);
        }
        else
        {
            var result = await System.Threading.Tasks.Task.Run(() => PrivacyClipboardHistoryExecution.UndoAsync(record, desk.Folder, desk.Clipboard, progress, token: token));
            (outcome, detail, journal) = (result.Outcome, result.Detail, result.JournalPath);
        }
        bool verified = outcome == PrivacyChangeOutcome.Verified;
        var came = Came(outcome);
        string output = title.ToUpperInvariant() + " / UNDO " + outcome + "\n" + detail + "\nJournal: " + (journal ?? "No change journal created.") +
            "\n\nMatching policy and unrelated privacy settings were preserved.";
        RegisterGuardedActionReport(WorkflowKind.Privacy, Phrase.From(title), came, output, detail, journal ?? "No change journal created.", verified, TryYourApps);
        SetScanLight(verified ? "ready" : "attention", Said(came, detail));
    }

    private static Phrase TryYourApps => $"See how your apps behave with it before you change another privacy setting.";
}
