using System.IO;
using KillerBench.Engine.Core.Recipes;
using KillerBench.Engine.Linux;

/// <summary>Repairs of what belongs to the person: no password, never as root, and a record in their own folder. The answers are handwritten.</summary>
internal static class LinuxPersonalRepairChecks
{
    internal const string SignIn = "system.sign-in-files-aside";
    internal const string File = "/home/person/.Xauthority", Aside = "mv --no-target-directory --backup=numbered -- " + File + " " + File + ".killerbench-old";

    internal static async Task RunAsync(string scratch)
    {
        string folder = Path.Combine(scratch, "linux-personal-" + Guid.NewGuid().ToString("N"));
        try
        {
            await SignInFilesAsync(folder);
            await RolesAsync(folder);
            await StoppedAsync(folder);
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true); }
        Console.WriteLine("PASS: what belongs to the person is repaired without a password and never as root, its record stays in their own folder, and Ctrl+C doesn't leave it half done; handwritten answers only.");
    }

    private static async Task SignInFilesAsync(string folder)
    {
        var scan = await LinuxSample.CheckAsync(Blocked(), "system.sign-in-files");
        LinuxSample.Require(scan.Repairs is [SignIn] && scan.Items.Count == 2, "The check names the repair: " + scan.Detail);
        // Only the two files that the next sign-in makes again. The settings folder isn't one of them.
        var preview = await RepairPreview.LookAsync(SignIn, new Dictionary<string, string>(), Blocked());
        LinuxSample.Require(preview.Choices is [{ Value: ".Xauthority" }], "Only the sign-in file can be picked: " + preview.Detail);
        // A link leads somewhere else, and a folder isn't a sign-in file.
        LinuxSample.Require(await RepairPreview.LookAsync(SignIn, new Dictionary<string, string>(), Blocked().Link(File, "/etc/shadow")) is { Outcome: RecipeRunOutcome.Clear }, "A link is left alone.");

        var computer = Blocked().Change(Aside, computer => computer.Gone(File));
        var answer = await RepairAsync(computer, folder);
        LinuxSample.Require(answer is { Repair.Outcome: RecipeRunOutcome.Repaired } && computer.Asked.Count(command => command == Aside) == 1, "The file is moved aside: " + answer.Text + answer.Repair?.Detail);

        // The tool says that it worked, and the file is still there.
        answer = await RepairAsync(Blocked().Change(Aside, _ => { }), folder);
        LinuxSample.Require(answer.Repair is { Outcome: RecipeRunOutcome.NeedsAttention, Uncertain: true }, "The file itself is the proof: " + answer.Repair?.Detail);
        var hands = Hands(Blocked(), folder);
        LinuxSample.Require(hands.Own() is [{ Repair: SignIn, Target: ".Xauthority" }], "The record is in the person's own folder.");
        var open = hands.Own()[0];
        var review = await hands.AskAsync(new(HelperRequest.CurrentVersion, HelperTask.Review) { Record = open.Id });
        LinuxSample.Require(review.Reply is { Kind: HelperReplyKind.Review, Records: [{ }] }, "It can be looked at again without a password: " + review.Reply?.Text);
        review = await hands.AskAsync(new(HelperRequest.CurrentVersion, HelperTask.Close) { Record = open.Id, Fingerprint = open.Fingerprint });
        LinuxSample.Require(review.Reply is { Closed: CloseRepairOutcome.Closed } && hands.Own().Count == 0, "And closed.");
    }

    private static async Task RolesAsync(string folder)
    {
        // Root has a home folder too. It isn't the one that this is about.
        var root = new RecordedLinux { IsRoot = true, UserId = 0, Home = "/home/person" }.File("/etc/os-release", LinuxRepairChecks.Trixie).Fact("/home/person", Owner(1000)).Fact(File, Owner(1000));
        LinuxSample.Require(LinuxRepairs.Find(SignIn) is { } moves && !LinuxRepairs.IsOffered(moves, root), "Root isn't offered it.");
        var refused = (await Hands(root, folder).AskAsync(await RequestAsync(Blocked()))).Reply;
        LinuxSample.Require(refused is { Kind: HelperReplyKind.Refused, Text: { } why } && why.Contains("without sudo", StringComparison.Ordinal), "With sudo it is refused: " + refused?.Text);
        bool taken = false;
        try { HelperRequest.Read("repair", (await RequestAsync(Blocked())).Write()); taken = true; }
        catch (HelperRefusedException) { }
        LinuxSample.Require(!taken, "The helper doesn't take a request for it.");

        // Everything else still goes to the helper.
        var helper = new Counting();
        await new RepairHands(Blocked(), helper, folder).AskAsync(new(HelperRequest.CurrentVersion, HelperTask.Repair) { Repair = "network.clock-sync", Confirmed = new('A', 64) });
        await new RepairHands(Blocked(), helper, folder).AskAsync(new(HelperRequest.CurrentVersion, HelperTask.Review) { Record = new('A', 64) });
        await new RepairHands(Blocked(), helper, folder).AskAsync(new(HelperRequest.CurrentVersion, HelperTask.Deeper) { Checks = ["boot.menu"] });
        LinuxSample.Require(helper.Asked == 3, "What needs root goes to the helper.");

        // Without a record nothing may start. The place for it can be broken by the same program that broke the sign-in files.
        Directory.CreateDirectory(folder);
        string blocked = Path.Combine(folder, "file");
        await System.IO.File.WriteAllTextAsync(blocked, "");
        var computer = Blocked().Change(Aside, computer => computer.Gone(File));
        var reply = await RepairAsync(computer, blocked);
        LinuxSample.Require(reply is { Kind: HelperReplyKind.Refused, Text: { } because } && because.Contains("record", StringComparison.Ordinal) && !computer.Asked.Contains(Aside), "Without a record nothing is done: " + reply.Text);
        string full = Path.Combine(folder, "full");
        Directory.CreateDirectory(Path.Combine(full, "journal.jsonl"));
        reply = await RepairAsync(computer, full);
        LinuxSample.Require(reply is { Kind: HelperReplyKind.Refused, Text: { } unwritten } && unwritten.Contains("record", StringComparison.Ordinal) && !computer.Asked.Contains(Aside), "Nor without a journal: " + reply.Text);
    }

    // The terminal's Ctrl+C comes in the middle. The change is made to its end, looked at and written down.
    private static async Task StoppedAsync(string folder)
    {
        using var stop = new CancellationTokenSource();
        var computer = Blocked().Change(Aside, computer => { stop.Cancel(); computer.Gone(File); });
        var answer = await RepairAsync(computer, folder, stop.Token);
        LinuxSample.Require(answer is { Repair.Outcome: RecipeRunOutcome.Repaired } && Hands(computer, folder).Own().Count == 0, "Once it has started, it is finished: " + answer.Text + answer.Repair?.Detail);
        bool stopped = false;
        computer = Blocked().Change(Aside, computer => computer.Gone(File));
        try { await RepairAsync(computer, folder, stop.Token); }
        catch (OperationCanceledException) { stopped = true; }
        LinuxSample.Require(stopped && !computer.Asked.Contains(Aside), "Before that, it is canceled.");
    }

    private static FileFacts Owner(uint owner) => new(50, owner, DateTimeOffset.UnixEpoch) { Mode = 0x8180 };
    /// <summary>A computer on which root owns the person's sign-in file and their settings folder.</summary>
    internal static RecordedLinux Blocked() => new RecordedLinux().File("/etc/os-release", LinuxRepairChecks.Trixie).Fact("/home/person", Owner(1000)).Fact(File, Owner(0)).Fact("/home/person/.config", Owner(0) with { Mode = 0x41C0 });
    internal static RecordedLinux Movable(bool moves = true) => Blocked().Change(Aside, computer => { if (moves) computer.Gone(File); });
    private static RepairHands Hands(RecordedLinux computer, string folder) => new(computer, new Counting(), folder);

    private static async Task<HelperRequest> RequestAsync(RecordedLinux computer)
    {
        var options = new Dictionary<string, string> { ["file"] = ".Xauthority" };
        return new(HelperRequest.CurrentVersion, HelperTask.Repair) { Repair = SignIn, Options = options, Confirmed = (await RepairPreview.LookAsync(SignIn, options, computer)).Confirmation };
    }

    private static async Task<HelperReply> RepairAsync(RecordedLinux computer, string folder, CancellationToken token = default)
    {
        var answer = await Hands(computer, folder).AskAsync(await RequestAsync(Blocked()), null, token);
        return answer is { Kind: HelperEnd.Answered, Reply: { } reply } ? reply : throw new Exception("No answer: " + answer.Explain().English);
    }

    private sealed class Counting : IHelper
    {
        public int Asked { get; private set; }
        public Task<HelperAnswer> AskAsync(HelperRequest request, IProgress<HelperReply>? progress = null, CancellationToken token = default) { Asked++; return Task.FromResult(new HelperAnswer(HelperEnd.Dismissed)); }
    }
}
