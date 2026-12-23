using System.IO;
using KillerBench.Engine.Linux;

/// <summary>Goes the whole way of one repair, as the window and the helper do it: the person looks, confirms what was found, and the other side looks again by itself and acts.</summary>
internal sealed class RepairSample(string scratch, string id, string? option = null) : IAsyncDisposable
{
    private readonly string folder = Path.Combine(scratch, "linux-repair-" + id + "-" + Guid.NewGuid().ToString("N"));

    /// <summary>The records that nothing has confirmed.</summary>
    public IReadOnlyList<RecordAnswer> Open { get; private set; } = [];

    public Task<RepairPreview> LookAsync(RecordedLinux person, string? target = null) => RepairPreview.LookAsync(id, Options(target), person);

    public async Task<HelperReply> RepairAsync(RecordedLinux person, RecordedLinux root, string? target = null)
    {
        var preview = await LookAsync(person, target);
        LinuxSample.Require(preview.Confirmation is { Length: 64 }, id + " should be offered for '" + target + "': " + preview.Outcome + " " + preview.Detail);
        return await AskAsync(root, new(HelperRequest.CurrentVersion, HelperTask.Repair) { Repair = id, Options = target is null ? null : Options(target), Confirmed = preview.Confirmation });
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
        HelperReply reply;
        try { reply = await new HelperTasks(root, folder).RunAsync(HelperRequest.Read(HelperRequest.ModeOf(request.Task), request.Write()), new Silent()); }
        catch (HelperRefusedException refused) { reply = HelperReply.Refused(refused.Message); }
        Open = (await new HelperTasks(root, folder).RunAsync(new(HelperRequest.CurrentVersion, HelperTask.Records), new Silent())).Records ?? [];
        return reply;
    }

    private Dictionary<string, string> Options(string? target) => target is null || option is null ? [] : new() { [option] = target };

    public ValueTask DisposeAsync() { if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true); return default; }

    private sealed class Silent : IProgress<HelperReply> { public void Report(HelperReply value) { } }
}
