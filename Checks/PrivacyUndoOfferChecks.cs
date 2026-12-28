using System.IO;
using KillerBench.Engine;

/// <summary>Whether the newest recorded change of a privacy setting can still be taken back, and why not when it can't. All settings here are pretend ones.</summary>
internal static class PrivacyUndoOfferChecks
{
    public static async Task RunAsync(string scratch)
    {
        string root = Path.Combine(scratch, "privacy-undo-offer");
        var camera = PrivacyBooleanSettingCatalog.CameraAccess;
        var setting = new Setting { User = 1 };
        Task<PrivacyUndoOffer> Offer() => PrivacyBooleanSettingExecution.OfferUndoAsync(camera, root, setting);
        async Task Turn(bool on) => Require((await PrivacyBooleanSettingExecution.RunAsync(camera, on, true, root, setting)).Outcome == PrivacyChangeOutcome.Verified, "The pretend setting can be changed");

        Require((await Offer()).State == PrivacyUndoState.Nothing && !Directory.Exists(root), "Nothing is offered, and nothing is written, for a setting that KillerBench never changed");

        await Turn(false);
        var offer = await Offer();
        Require(offer is { State: PrivacyUndoState.Ready, RequestedEnabled: false, Before: true, JournalPath: not null } &&
            DateTime.UtcNow - offer.ChangedUtc < TimeSpan.FromMinutes(5), "A recorded change is offered with what it did, when, and what was there before");
        Require(setting.Writes == 1, "Asking whether a change can be taken back changes nothing");

        setting.User = 1;
        Require((await Offer()).State == PrivacyUndoState.ChangedSince, "A value that was changed again since is left alone");
        setting.User = null;
        Require((await Offer()).State == PrivacyUndoState.ChangedSince, "A value that was removed since is left alone");
        setting.User = 0;
        setting.Policy = 2;
        Require((await Offer()).State == PrivacyUndoState.Managed, "A policy that came since is respected");
        setting.Policy = null;
        setting.Machine = 0;
        Require((await Offer()).State == PrivacyUndoState.Managed, "Camera access isn't turned on again where the whole computer forbids it");
        setting.Machine = null;
        setting.Complete = false;
        Require((await Offer()).State == PrivacyUndoState.Unreadable, "A setting that can't be read isn't offered");
        setting.Complete = true;

        string pending = Path.Combine(root, "camera-access.pending.json");
        await File.WriteAllTextAsync(pending, "{}");
        Require((await Offer()).State == PrivacyUndoState.Unfinished, "An unfinished change comes first");
        File.Delete(pending);

        var undone = await PrivacyBooleanSettingExecution.UndoAsync(camera, offer.JournalPath!, root, setting);
        Require(undone.Outcome == PrivacyChangeOutcome.Verified && setting.User == 1 && (await Offer()).State == PrivacyUndoState.Nothing,
            "What was offered can be taken back, and is not offered a second time");

        setting.User = null;
        await Turn(true);
        Require(await Offer() is { State: PrivacyUndoState.Ready, RequestedEnabled: true, Before: null }, "The newest change is the one that is offered, also when nothing was set before");
        // The name of one setting begins with the name of another, and each only sees its own records.
        Require((await PrivacyBooleanSettingExecution.OfferUndoAsync(PrivacyBooleanSettingCatalog.LockScreenSpotlight, root, setting)).State == PrivacyUndoState.Nothing, "Another setting's record is not offered");
        await PrivacyBooleanSettingExecution.RunAsync(PrivacyBooleanSettingCatalog.LockScreenSpotlightOverlay, false, true, root, new Setting { User = 1 });
        Require((await PrivacyBooleanSettingExecution.OfferUndoAsync(PrivacyBooleanSettingCatalog.LockScreenSpotlight, root, new Setting { User = 0 })).State == PrivacyUndoState.Nothing, "A setting with a longer name is another setting");

        string damaged = Path.Combine(root, "camera-access-" + Guid.NewGuid().ToString("N") + ".json");
        await File.WriteAllTextAsync(damaged, "{");
        Require((await Offer()).State == PrivacyUndoState.Unreadable, "A damaged newest record isn't skipped for an older one");
        File.Delete(damaged);

        var clipboard = new Clipboard { User = 1 };
        Task<PrivacyUndoOffer> OfferClipboard() => PrivacyClipboardHistoryExecution.OfferUndoAsync(root, clipboard);
        Require((await OfferClipboard()).State == PrivacyUndoState.Nothing, "Nothing is offered for a clipboard history that KillerBench never changed");
        Require((await PrivacyClipboardHistoryExecution.RunAsync(false, true, root, clipboard)).Outcome == PrivacyChangeOutcome.Verified, "The pretend clipboard history can be changed");
        offer = await OfferClipboard();
        Require(offer is { State: PrivacyUndoState.Ready, RequestedEnabled: false, Before: true }, "A recorded change of the clipboard history is offered");
        clipboard.Policy = 0;
        Require((await OfferClipboard()).State == PrivacyUndoState.Managed, "A policy for the clipboard history is respected");
        clipboard.Policy = null;
        clipboard.User = 1;
        Require((await OfferClipboard()).State == PrivacyUndoState.ChangedSince, "A clipboard history that was changed again since is left alone");
        clipboard.User = 0;
        Require((await PrivacyClipboardHistoryExecution.UndoAsync(offer.JournalPath!, root, clipboard)).Outcome == PrivacyChangeOutcome.Verified && clipboard.User == 1 &&
            (await OfferClipboard()).State == PrivacyUndoState.Nothing, "The clipboard history can be taken back once");

        Console.WriteLine("PASS: Only the newest recorded change of a privacy setting is offered to be taken back, and a later change, a policy, an unfinished change and a damaged record each say so.");
    }

    private static void Require(bool condition, string message) { if (!condition) throw new Exception("FAILED: " + message); }

    internal sealed class Setting : IPrivacyBooleanSettingHost
    {
        public int? User { get; set; }
        public int? Policy { get; set; }
        public int? Machine { get; set; }
        public bool Complete { get; set; } = true;
        public int Writes { get; private set; }
        public Task<PrivacyBooleanEvidence> ReadAsync(CancellationToken token) =>
            Task.FromResult(new PrivacyBooleanEvidence(Complete, User is not null, User, Policy is not null, Policy, "pretend", Machine is not null, Machine));
        public Task<ToolResult> WriteUserValueAsync(bool? enabled, CancellationToken token)
        {
            Writes++;
            User = enabled is { } on ? on ? 1 : 0 : null;
            return Task.FromResult(new ToolResult(0, "", "", false));
        }
    }

    internal sealed class Clipboard : IPrivacyClipboardHistoryHost
    {
        public int? User { get; set; }
        public int? Policy { get; set; }
        public Task<PrivacyClipboardHistoryEvidence> ReadAsync(CancellationToken token) =>
            Task.FromResult(new PrivacyClipboardHistoryEvidence(true, User is not null, User, Policy is not null, Policy, "pretend"));
        public Task<ToolResult> WriteUserValueAsync(bool? enabled, CancellationToken token)
        {
            User = enabled is { } on ? on ? 1 : 0 : null;
            return Task.FromResult(new ToolResult(0, "", "", false));
        }
    }
}
