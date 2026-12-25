using System.IO;
using KillerBench.Engine.Core.Recipes;
using KillerBench.Engine.Core.Texts;
using KillerBench.Engine.Linux;

/// <summary>Goes the whole way of one repair, as the window and the helper do it: the person looks, confirms what was found, and the other side looks again by itself and acts.</summary>
internal sealed class RepairSample(string scratch, string id, string? option = null) : IAsyncDisposable
{
    private readonly string folder = Path.Combine(scratch, "linux-repair-" + id + "-" + Guid.NewGuid().ToString("N"));

    private readonly bool personal = LinuxRepairs.Find(id) is { Personal: true };

    /// <summary>The records that nothing has confirmed.</summary>
    public IReadOnlyList<RecordAnswer> Open { get; private set; } = [];

    public async Task<RepairPreview> LookAsync(RecordedLinux person, string? target = null)
    {
        var preview = await RepairPreview.LookAsync(id, Options(target), person);
        // Some would rather do it themselves, and a copy without its package leaves no other way.
        if (preview.Confirmation is not null && !personal)
            LinuxSample.Require(preview.Next?.Contains("with: sudo ", StringComparison.Ordinal) == true, id + " names the command for '" + target + "': " + preview.Next);
        return preview;
    }

    public async Task<HelperReply> RepairAsync(RecordedLinux person, RecordedLinux root, string? target = null)
    {
        var preview = await LookAsync(person, target);
        LinuxSample.Require(preview.Confirmation is { Length: 64 }, id + " should be offered for '" + target + "': " + preview.Outcome + " " + preview.Detail);
        return await AskAsync(root, new(HelperRequest.CurrentVersion, HelperTask.Repair) { Repair = id, Options = target is null ? null : Options(target), Confirmed = preview.Confirmation });
    }

    /// <summary>The repair works: the tool runs once, and nothing stays open.</summary>
    public async Task RepairedAsync(RecordedLinux person, RecordedLinux root, string change, string? target = null)
    {
        var answer = await RepairAsync(person, root, target);
        LinuxSample.Require(answer.Repair is { Outcome: RecipeRunOutcome.Repaired, Uncertain: false } && root.Asked.Count(command => command == change) == 1 && Open.Count == 0, id + " should repair '" + target + "' once: " + answer.Text + answer.Repair?.Outcome + " " + answer.Repair?.Detail);
    }

    /// <summary>The tool says that it worked, and the look afterwards doesn't. The record stays open, can be looked at again, and is closed here.</summary>
    public async Task UnprovenAsync(RecordedLinux person, RecordedLinux root, string says, string? target = null)
    {
        var answer = await RepairAsync(person, root, target);
        LinuxSample.Require(answer.Repair is { Outcome: RecipeRunOutcome.NeedsAttention, Uncertain: true } && answer.Repair.Detail.Contains(says, StringComparison.Ordinal), id + " shouldn't count as repaired and should say '" + says + "': " + answer.Text + answer.Repair?.Outcome + " " + answer.Repair?.Detail);
        LinuxSample.Require(Open is [{ } open] && open.Target == target, id + " leaves its record open.");
        await CloseAsync(root);
        LinuxSample.Require(Open.Count == 0, id + " can be closed after a look.");
    }

    /// <summary>The tool did a part and ended with an error. The answer names the cause without claiming that nothing was changed, and the repair can run again.</summary>
    public async Task PartlyAsync(RecordedLinux person, RecordedLinux root, string change, string says)
    {
        foreach (int run in new[] { 1, 2 })
        {
            var answer = await RepairAsync(person, root);
            string detail = answer.Text + answer.Repair?.Detail;
            LinuxSample.Require(answer.Repair is { Outcome: RecipeRunOutcome.NeedsAttention, Uncertain: false } && detail.Contains(says, StringComparison.Ordinal), id + " names what got in the way: " + answer.Repair?.Outcome + " " + detail);
            LinuxSample.Require(!detail.Contains("didn't start", StringComparison.Ordinal) && !detail.Contains("No change was made", StringComparison.Ordinal), id + " doesn't claim that nothing was changed: " + detail);
            LinuxSample.Require(Open.Count == 0 && root.Asked.Count(command => command == change) == run, id + " can run again.");
        }
    }

    /// <summary>The repair isn't offered here.</summary>
    public async Task NothingAsync(RecordedLinux person, RecipeRunOutcome outcome, string why)
    {
        var preview = await LookAsync(person);
        LinuxSample.Require(preview.Outcome == outcome && preview.Confirmation is null && preview.Choices is null, why + " " + id + ": " + preview.Outcome + " " + preview.Detail);
    }

    /// <summary>A request from a hostile program. The fingerprint is no secret, so it fits what the program claims to have found.</summary>
    public async Task<HelperReply> LieAsync(RecordedLinux claimed, RecordedLinux root, string target) =>
        await AskAsync(root, new(HelperRequest.CurrentVersion, HelperTask.Repair) { Repair = id, Options = Options(target), Confirmed = (await LookAsync(claimed, target)).Confirmation ?? new('A', 64) });

    /// <summary>Looks at the only open record again and closes it. Returns what the look said.</summary>
    public async Task<HelperReply> CloseAsync(RecordedLinux root)
    {
        var review = await AskAsync(root, new(HelperRequest.CurrentVersion, HelperTask.Review) { Record = Open[0].Id });
        LinuxSample.Require(review.Records is [{ }], "The look leaves the record open: " + review.Text);
        await AskAsync(root, new(HelperRequest.CurrentVersion, HelperTask.Close) { Record = Open[0].Id, Fingerprint = Open[0].Fingerprint });
        return review;
    }

    private async Task<HelperReply> AskAsync(RecordedLinux root, HelperRequest request)
    {
        // Through the same door as a real request, so what the helper would refuse to read is refused here too.
        // What belongs to the person never goes through it.
        HelperReply reply;
        try { reply = await new HelperTasks(root, folder).RunAsync(personal ? request : HelperRequest.Read(HelperRequest.ModeOf(request.Task), request.Write()), new Silent()); }
        catch (HelperRefusedException refused) { reply = HelperReply.Refused(Phrase.From(refused.Message)); }
        Open = (await new HelperTasks(root, folder).RunAsync(new(HelperRequest.CurrentVersion, HelperTask.Records), new Silent())).Records ?? [];
        return reply;
    }

    private Dictionary<string, string> Options(string? target) => target is null || option is null ? [] : new() { [option] = target };

    public ValueTask DisposeAsync() { if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true); return default; }

    private sealed class Silent : IProgress<HelperReply> { public void Report(HelperReply value) { } }
}
