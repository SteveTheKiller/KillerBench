using System.IO;
using System.Text;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Recipes;
using KillerBench.Engine.Core.Texts;
using KillerBench.Engine.Linux;
using static KillerBench.Engine.Core.Texts.Wording;
using static LinuxRepairChecks;

/// <summary>The helper that runs as root: it takes names from fixed lists and nothing else, does one thing at a time, and keeps a record that tells the truth.</summary>
internal static class LinuxHelperChecks
{
    private static readonly string Hash = new('A', 64);

    internal static async Task RunAsync(string scratch)
    {
        Refusals();
        Place();
        string folder = Path.Combine(scratch, "linux-helper-" + Guid.NewGuid().ToString("N"));
        try
        {
            await RepairAsync(Path.Combine(folder, "repair"));
            await ReviewAsync(Path.Combine(folder, "review"));
            await LookAsync(Path.Combine(folder, "look"));
            await ProgramAsync(Path.Combine(folder, "program"));
            await WithoutPackageAsync(Path.Combine(folder, "loose"));
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true); }
        Answers();
        if (OperatingSystem.IsLinux()) await StopWaitingAsync(scratch);
        else Console.WriteLine("SKIPPED: stopping to wait for the helper needs Linux.");
        Console.WriteLine("PASS: the Linux helper refuses every wrong request, repairs one confirmed thing at a time, keeps its record until someone closes it, and a lost window doesn't stop it; recorded computer only.");
    }

    private static void Refusals()
    {
        string version = HelperRequest.CurrentVersion, good = Repair();
        LinuxSample.Require(HelperRequest.Read("repair", Bytes(good)) is { Task: HelperTask.Repair, Repair: Clock }, "The right request is accepted.");
        LinuxSample.Require(HelperRequest.Read("look", Bytes($$"""{"Version":"{{version}}","Task":"Deeper","Checks":["boot.menu","system.memory"]}""")) is { Checks.Count: 2 }, "So is a deeper look.");
        foreach (var (why, mode, text) in new[]
        {
            ("nothing", "repair", ""), ("no JSON", "repair", "hello"), ("a list", "repair", "[]"), ("null", "repair", "null"), ("something behind it", "repair", good + "{}"), ("a comment", "repair", "/* */" + good),
            ("too long", "repair", good + new string(' ', HelperRequest.MostBytes)), ("no version", "repair", """{"Task":"Repair"}"""), ("another version", "repair", good.Replace(version, "1.9.0", StringComparison.Ordinal)),
            ("an unknown field", "repair", good.Replace("{", """{"Command":"sh",""", StringComparison.Ordinal)), ("a field twice", "repair", good.Replace("{", $$"""{"Version":"{{version}}",""", StringComparison.Ordinal)),
            ("an unknown task", "repair", good.Replace("\"Task\":\"Repair\"", "\"Task\":\"Run\"", StringComparison.Ordinal)), ("a task by number", "repair", good.Replace("\"Task\":\"Repair\"", "\"Task\":77", StringComparison.Ordinal)),
            ("a repair with the permission to look", "look", good), ("a look with the permission to repair", "repair", $$"""{"Version":"{{version}}","Task":"Deeper","Checks":["boot.menu"]}"""), ("another mode", "job", good),
            ("no repair", "repair", $$"""{"Version":"{{version}}","Task":"Repair","Confirmed":"{{Hash}}"}"""), ("an unknown repair", "repair", good.Replace(Clock, "network.format-disk", StringComparison.Ordinal)), ("a path as repair", "repair", good.Replace(Clock, "/tmp/evil", StringComparison.Ordinal)),
            ("nothing confirmed", "repair", $$"""{"Version":"{{version}}","Task":"Repair","Repair":"{{Clock}}"}"""), ("a wrong confirmation", "repair", good.Replace(Hash, "yes", StringComparison.Ordinal)),
            ("a line break in an option", "repair", Repair(""", "Options":{"unit":"a\nb"}""")), ("an empty option", "repair", Repair(""", "Options":{"unit":null}""")), ("a long option", "repair", Repair($$""", "Options":{"unit":"{{new string('x', 300)}}"}""")),
            ("the field of another task", "repair", Repair($$""", "Record":"{{Hash}}" """)), ("a check in a repair", "repair", Repair(""", "Checks":["boot.menu"]""")),
            ("a preview that anyone can have", "look", $$"""{"Version":"{{version}}","Task":"Preview","Repair":"{{Clock}}"}"""), ("a preview of nothing", "look", $$"""{"Version":"{{version}}","Task":"Preview"}"""), ("a preview with a confirmation", "look", $$"""{"Version":"{{version}}","Task":"Preview","Repair":"packages.reinstall","Confirmed":"{{Hash}}"}"""),
            ("a preview with the permission to repair", "repair", $$"""{"Version":"{{version}}","Task":"Preview","Repair":"packages.reinstall"}"""), ("a line break in a preview", "look", $$"""{"Version":"{{version}}","Task":"Preview","Repair":"packages.reinstall","Options":{"package":"a\nb"} }"""),
            ("no checks", "look",$$"""{"Version":"{{version}}","Task":"Deeper"}"""), ("an empty list", "look", $$"""{"Version":"{{version}}","Task":"Deeper","Checks":[]}"""), ("an unknown check", "look", $$"""{"Version":"{{version}}","Task":"Deeper","Checks":["no.such"]}"""),
            ("a check that needs no root", "look", $$"""{"Version":"{{version}}","Task":"Deeper","Checks":["devices.sound"]}"""), ("the same check twice", "look", $$"""{"Version":"{{version}}","Task":"Deeper","Checks":["boot.menu","boot.menu"]}"""), ("no name in the list", "look", $$"""{"Version":"{{version}}","Task":"Deeper","Checks":[null]}"""),
            ("a record that is a path", "look", $$"""{"Version":"{{version}}","Task":"Review","Record":"../../etc/shadow"}"""), ("closing what nobody saw", "repair", $$"""{"Version":"{{version}}","Task":"Close","Record":"{{Hash}}"}"""), ("broken text", "repair", "\u00ff\u00fe{")
        })
        {
            try { HelperRequest.Read(mode, why == "broken text" ? [0xff, 0xfe, 0x7b] : Bytes(text)); }
            catch (HelperRefusedException) { continue; }
            throw new Exception("The helper has to refuse " + why + ".");
        }
    }

    // Anyone who could change the program, or a folder above it, would be root.
    private static void Place()
    {
        static RecordedLinux At(string program, uint owner = 0, uint mode = 0x81ED, uint folder = 0x41ED) => Placed(new RecordedLinux { IsRoot = true, UserId = 0 }).Link("/proc/self/exe", program)
            .Fact("/usr/libexec/killerbench", new(0, 0, default) { Mode = folder }).Fact(HelperPlace.Program, new(1, owner, default) { Mode = mode });
        HelperPlace.Require(At(HelperPlace.Program));
        foreach (var (why, computer) in new[]
        {
            ("from another place", At("/tmp/killerbench-helper")), ("that a person owns", At(HelperPlace.Program, owner: 1000)), ("that everyone can change", At(HelperPlace.Program, mode: 0x81FF)), ("in a folder that a group can change", At(HelperPlace.Program, folder: 0x41FD)),
            ("without root", new RecordedLinux().Link("/proc/self/exe", HelperPlace.Program))
        })
        {
            try { HelperPlace.Require(computer); }
            catch (HelperRefusedException) { continue; }
            throw new Exception("A helper " + why + " must not work.");
        }
    }

    private static async Task RepairAsync(string folder)
    {
        string confirmed = await ConfirmAsync(Off());
        var works = Works();
        var said = new Heard();
        var answer = await new HelperTasks(works, folder).RunAsync(Request(confirmed), said);
        LinuxSample.Require(answer is { Kind: HelperReplyKind.Repair, Repair: { Outcome: RecipeRunOutcome.Repaired, Uncertain: false } }, "The repair is done and proven: " + answer.Text + answer.Repair?.Detail);
        LinuxSample.Require(said.Replies.Count > 1 && said.Replies[0].Kind == HelperReplyKind.Started, "It says that it starts before it starts.");
        LinuxSample.Require(Open(folder).Count == 0 && File.ReadAllText(Path.Combine(folder, "journal.jsonl")).Contains("Repaired and verified", StringComparison.Ordinal), "A proven repair leaves a journal and nothing open.");
        if (!OperatingSystem.IsWindows()) LinuxSample.Require(File.GetUnixFileMode(folder) == (UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute), "Only root can look into the folder with the records.");

        // Something else was confirmed than what is there now.
        var other = Works();
        answer = await new HelperTasks(other, folder).RunAsync(Request(Hash), new Heard());
        LinuxSample.Require(answer.Repair is { Outcome: RecipeRunOutcome.Blocked } && !other.Asked.Contains(Switch), "Only the confirmed finding is repaired: " + answer.Text + answer.Repair?.Detail);
        // Not on a system where it wasn't tried, whatever the window says.
        var untested = Works("ID=fedora\nVERSION_ID=44\n");
        answer = await new HelperTasks(untested, folder).RunAsync(Request(confirmed), new Heard());
        LinuxSample.Require(answer.Kind == HelperReplyKind.Refused && !untested.Asked.Contains(Switch), "The helper decides by itself where a repair is offered.");
        var option = Works();
        answer = await new HelperTasks(option, folder).RunAsync(Request(confirmed) with { Options = new() { ["unit"] = "ssh.service" } }, new Heard());
        LinuxSample.Require(answer.Kind == HelperReplyKind.Refused && !option.Asked.Contains(Switch), "An option that the repair doesn't have is refused.");
        // One at a time.
        using (new FileStream(Path.Combine(folder, "busy.lock"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var second = Works();
            var heard = new Heard();
            answer = await new HelperTasks(second, folder).RunAsync(Request(confirmed), heard);
            LinuxSample.Require(answer.Kind == HelperReplyKind.Refused && answer.Text?.StartsWith("Another repair", StringComparison.Ordinal) == true && heard.Replies.Count == 0 && !second.Asked.Contains(Switch), "A second repair waits its turn.");
        }
        // The journal can't be written, as on a full disk. Nothing has started then, and the answer says why.
        string full = folder + "-full";
        Directory.CreateDirectory(Path.Combine(full, "journal.jsonl"));
        var unwritten = Works();
        answer = await new HelperTasks(unwritten, full).RunAsync(Request(confirmed), new Heard());
        LinuxSample.Require(answer.Kind == HelperReplyKind.Refused && answer.Text?.StartsWith("The record of the repair can't be written", StringComparison.Ordinal) == true && !unwritten.Asked.Contains(Switch) && Open(full).Count == 0, "Without a record nothing is changed: " + answer.Kind + " " + answer.Text);
        // The lock can't be opened although nobody holds it, as on a disk that is read-only now.
        if (OperatingSystem.IsLinux())
        {
            string closed = folder + "-closed";
            Directory.CreateDirectory(closed);
            File.CreateSymbolicLink(Path.Combine(closed, "busy.lock"), Path.Combine(closed, "missing", "busy.lock"));
            var heard = new Heard();
            answer = await new HelperTasks(unwritten, closed).RunAsync(Request(confirmed), heard);
            LinuxSample.Require(answer.Kind == HelperReplyKind.Refused && answer.Text?.StartsWith("The record of the repair can't be written", StringComparison.Ordinal) == true && heard.Replies.Count == 0 && !unwritten.Asked.Contains(Switch), "Only a repair that is running is called one: " + answer.Text);
        }
        // The window is gone, and nobody reads what the helper says.
        var alone = Works();
        var lost = new HelperOutput(new BrokenPipe());
        answer = await new HelperTasks(alone, folder).RunAsync(Request(confirmed), lost);
        lost.Report(answer);
        LinuxSample.Require(answer.Repair is { Outcome: RecipeRunOutcome.Repaired } && Open(folder).Count == 0, "A lost window doesn't stop a repair.");
    }

    private static async Task ReviewAsync(string folder)
    {
        string confirmed = await ConfirmAsync(Off());
        // No time server answers, so the repair stays open.
        var silent = Off();
        silent.Change(Switch, SwitchedOn);
        var answer = await new HelperTasks(silent, folder).RunAsync(Request(confirmed), new Heard());
        LinuxSample.Require(answer.Repair is { Outcome: RecipeRunOutcome.NeedsAttention, Uncertain: true }, "It isn't proven: " + answer.Repair?.Detail);
        var again = Works();
        answer = await new HelperTasks(again, folder).RunAsync(Request(confirmed), new Heard());
        LinuxSample.Require(answer.Repair is { Outcome: RecipeRunOutcome.Unknown, OpenBefore: true } && !again.Asked.Contains(Switch), "While its record is open, it isn't done again, and the answer says that it was started before.");

        var tasks = new HelperTasks(silent, folder);
        var list = await tasks.RunAsync(new(HelperRequest.CurrentVersion, HelperTask.Records), new Heard());
        if (list.Records is not [{ Repair: Clock, State: OpenRepairState.NotConfirmed, Id.Length: 64, Fingerprint.Length: 64 } record]) throw new Exception("The open repair is listed.");
        var review = await tasks.RunAsync(new(HelperRequest.CurrentVersion, HelperTask.Review) { Record = record.Id }, new Heard());
        LinuxSample.Require(review.Kind == HelperReplyKind.Review && review.Text is { Length: > 0 } && review.Records is [{ } seen] && seen == record && Open(folder).Count == 1, "Looking at it again closes nothing and says which record it saw.");
        // The service is on, as it was right after the repair. What was missing is the answer of a time server, so that is what the look is about.
        LinuxSample.Require(review is { Status: CheckStatus.Problem, Text: { } missing } && missing.Contains("no time server", StringComparison.Ordinal), "The look says what is still missing: " + review.Status + " " + review.Text);
        silent.File("/run/systemd/timesync/synchronized", "");
        review = await tasks.RunAsync(new(HelperRequest.CurrentVersion, HelperTask.Review) { Record = record.Id }, new Heard());
        LinuxSample.Require(review is { Status: CheckStatus.Healthy, Records: [{ }] } && silent.Asked.Count(command => command == Switch) == 1, "It worked after all, nothing was done again, and a person still closes the record: " + review.Status + " " + review.Text);
        var wrong = await tasks.RunAsync(new(HelperRequest.CurrentVersion, HelperTask.Close) { Record = record.Id, Fingerprint = Hash }, new Heard());
        LinuxSample.Require(wrong.Closed == CloseRepairOutcome.Changed && Open(folder).Count == 1, "Only the record that someone saw can be closed.");
        // The journal can't be written, as on a full disk. The look says so instead of ending without an answer.
        string journal = Path.Combine(folder, "journal.jsonl"), kept = journal + ".kept";
        File.Move(journal, kept);
        Directory.CreateDirectory(journal);
        review = await tasks.RunAsync(new(HelperRequest.CurrentVersion, HelperTask.Review) { Record = record.Id }, new Heard());
        LinuxSample.Require(review.Kind == HelperReplyKind.Refused && review.Text?.StartsWith("The record of the repair can't be written, so nothing was changed.", StringComparison.Ordinal) == true && Open(folder).Count == 1, "A look that can't be written down says why: " + review.Kind + " " + review.Text);
        // Closing only gives the record another name, and that works without room. So it is closed, and the answer says so.
        string records = Path.Combine(folder, "records"), open = Directory.GetFiles(records, "*.pending.json").Single(), saved = File.ReadAllText(open);
        var tight = await tasks.RunAsync(new(HelperRequest.CurrentVersion, HelperTask.Close) { Record = record.Id, Fingerprint = record.Fingerprint }, new Heard());
        LinuxSample.Require(tight.Closed == CloseRepairOutcome.Closed && Open(folder).Count == 0 && File.ReadAllText(Directory.GetFiles(records, "*.reviewed").Single()) == saved, "A record that was closed is called closed, and it is kept: " + tight.Kind + " " + tight.Text);
        File.WriteAllText(open, saved);
        // Not even the name can be changed, as on a disk that is read-only now. Here somebody who holds the file does that, which only works on Windows.
        if (OperatingSystem.IsWindows())
            using (new FileStream(open, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var stuck = await tasks.RunAsync(new(HelperRequest.CurrentVersion, HelperTask.Close) { Record = record.Id, Fingerprint = record.Fingerprint }, new Heard());
                LinuxSample.Require(stuck.Kind == HelperReplyKind.Refused && stuck.Text?.StartsWith("The record of the repair can't be written, so nothing was changed.", StringComparison.Ordinal) == true && Open(folder).Count == 1, "A record that can't be closed stays open, and the answer says why: " + stuck.Kind + " " + stuck.Text);
            }
        Directory.Delete(journal);
        File.Move(kept, journal);
        var closed = await tasks.RunAsync(new(HelperRequest.CurrentVersion, HelperTask.Close) { Record = record.Id, Fingerprint = record.Fingerprint }, new Heard());
        LinuxSample.Require(closed.Closed == CloseRepairOutcome.Closed && Open(folder).Count == 0 && File.ReadAllText(Path.Combine(folder, "journal.jsonl")).Contains("Closed after a review", StringComparison.Ordinal), "A person closes it, and that is written down.");
        LinuxSample.Require((await tasks.RunAsync(new(HelperRequest.CurrentVersion, HelperTask.Review) { Record = Hash }, new Heard())).Kind == HelperReplyKind.Refused, "A record that isn't there is said.");
    }

    private static async Task LookAsync(string folder)
    {
        var computer = Off().File("/proc/meminfo", "x");
        var answer = await new HelperTasks(computer, folder).RunAsync(new(HelperRequest.CurrentVersion, HelperTask.Deeper) { Checks = ["storage.snapshots"] }, new Heard());
        LinuxSample.Require(answer.Scan?.Checks is [{ Id: "storage.snapshots", Status: CheckStatus.NotPresent }] && !Directory.Exists(folder), "A deeper look answers and writes nothing.");
        // Some repairs can only be looked at as root. That needs the permission to look and changes nothing.
        HelperRequest preview = new(HelperRequest.CurrentVersion, HelperTask.Preview) { Repair = "packages.reinstall" };
        answer = await new HelperTasks(LinuxPackageRepairChecks.Damaged(root: true), folder).RunAsync(HelperRequest.Read("look", preview.Write()), new Heard());
        LinuxSample.Require(answer is { Kind: HelperReplyKind.Preview, Preview: { Outcome: RecipeRunOutcome.RepairAvailable, Choices.Count: 4 } } && !Directory.Exists(folder), "Root lists what can be picked: " + answer.Text);
        answer = await new HelperTasks(LinuxPackageRepairChecks.Damaged(root: true), folder).RunAsync(preview with { Options = new() { ["package"] = "libfoo1:amd64" } }, new Heard());
        LinuxSample.Require(answer.Preview is { Confirmation.Length: 64, Changes.Count: 1 } && HelperClient.Reply(HelperOutput.Line(answer)) is { Preview: { Changes: [{ Value: "libfoo1:amd64=1.4-2" }] } passed } && passed.Confirmation == answer.Preview.Confirmation, "What was picked comes with its confirmation, and all of it gets through.");
        answer = await new HelperTasks(LinuxPackageRepairChecks.Damaged(root: true), folder).RunAsync(preview with { Options = new() { ["package"] = "../etc" } }, new Heard());
        LinuxSample.Require(answer.Kind == HelperReplyKind.Refused, "A name that can't be one is refused.");
        answer = await new HelperTasks(LinuxPackageRepairChecks.Damaged(root: true, "ID=arch\n"), folder).RunAsync(preview, new Heard());
        LinuxSample.Require(answer.Kind == HelperReplyKind.Refused, "Where it isn't offered, there is nothing to look at.");
        // Root's answer counts, except where it has none.
        static CheckResult Result(CheckStatus status, string text) => new("a", "b", "c", status, text);
        foreach (var (own, root, wanted) in new[]
        {
            (CheckStatus.Incomplete, CheckStatus.Healthy, "root"), (CheckStatus.Incomplete, CheckStatus.Problem, "root"), (CheckStatus.Healthy, CheckStatus.Incomplete, "own"), (CheckStatus.Problem, CheckStatus.Healthy, "own"), (CheckStatus.Problem, CheckStatus.Problem, "root")
        })
            LinuxSample.Require(DeeperLook.Merge(Result(own, "own"), Result(root, "root")).Detail == wanted, own + " and " + root + " should give the answer of " + wanted + ".");
        // In a scan from earlier, what this account said counts only after it was read again. Where root's answer stands alone, nothing has to be.
        static ScanResult Scan(params (string Id, CheckStatus Status)[] checks) => new("Debian 13", DateTimeOffset.UnixEpoch, TimeSpan.Zero, [.. checks.Select(check => new CheckResult(check.Id, "b", "c", check.Status, ""))]);
        string[] again = DeeperLook.Again(
            Scan(("mended", CheckStatus.Problem), ("closed", CheckStatus.Incomplete), ("unread", CheckStatus.Healthy), ("fine", CheckStatus.Healthy), ("elsewhere", CheckStatus.Problem)),
            Scan(("mended", CheckStatus.Healthy), ("closed", CheckStatus.Healthy), ("unread", CheckStatus.Incomplete), ("fine", CheckStatus.Healthy)));
        LinuxSample.Require(again.SequenceEqual(["mended", "unread"]), "What has to be read again: " + string.Join(", ", again));
        // Root doesn't know the repairs that belong to the person.
        var both = DeeperLook.Merge(Result(CheckStatus.Problem, "own") with { Repairs = ["own.repair", "shared.repair"] }, Result(CheckStatus.Problem, "root") with { Repairs = ["shared.repair", "root.repair"] });
        LinuxSample.Require(both.Repairs.Order(StringComparer.Ordinal).SequenceEqual(["own.repair", "root.repair", "shared.repair"]), "The repairs of both are offered: " + string.Join(", ", both.Repairs));
    }

    // The program itself: what comes in, who carries it out, and what it ends with.
    private static async Task ProgramAsync(string folder)
    {
        byte[] repair = Request(await ConfirmAsync(Off())).Write();
        HelperReply done = new(HelperReplyKind.Repair) { Repair = new(Clock, RecipeRunOutcome.Repaired, "Verified.", false) };
        Task<HelperReply?> Never(HelperRequest _, IProgress<HelperReply> __) => throw new Exception("No job may be started for this.");

        // With the permission to repair it only hands the request on.
        var hands = Placed(Works());
        HelperRequest? given = null;
        var (code, replies) = await RunAsync(["repair"], hands, repair, (request, said) => { given = request; said.Report(new(HelperReplyKind.Started)); return Task.FromResult<HelperReply?>(done); });
        LinuxSample.Require(code == 0 && given?.Repair == Clock && replies is [{ Kind: HelperReplyKind.Started }, { Kind: HelperReplyKind.Repair }] && !hands.Asked.Contains(Switch), "The first program hands the repair to a job and passes its words on.");
        (code, replies) = await RunAsync(["job"], Placed(Works()), repair, Never);
        LinuxSample.Require(code == 0 && replies is [{ Kind: HelperReplyKind.Started }, .., { Repair.Outcome: RecipeRunOutcome.Repaired }], "The job repairs.");
        // The job was lost after it had started. Then nobody says how it ended.
        (code, replies) = await RunAsync(["repair"], Placed(Works()), repair, (_, said) => { said.Report(new(HelperReplyKind.Started)); return Task.FromResult<HelperReply?>(null); });
        LinuxSample.Require(code == 1 && replies is [{ Kind: HelperReplyKind.Started }], "A lost job is never called finished.");
        (code, replies) = await RunAsync(["repair"], Placed(Works()), repair, (_, said) => { said.Report(new(HelperReplyKind.Started)); throw new IOException("disk"); });
        LinuxSample.Require(code == 1 && replies is [{ Kind: HelperReplyKind.Started }], "Neither is one that broke.");
        (code, replies) = await RunAsync(["repair"], Placed(Works()), repair, (_, _) => throw new IOException("There is no space left on the device."));
        LinuxSample.Require(code == 0 && replies is [{ Kind: HelperReplyKind.Refused, Text: "There is no space left on the device." }], "Before the start, it says why nothing happened.");
        // The job starts and can't write its journal. Its last word still says that nothing was changed.
        string journal = Path.Combine(folder, "journal.jsonl");
        File.Delete(journal);
        Directory.CreateDirectory(journal);
        var unwritten = Placed(Works());
        (code, replies) = await RunAsync(["job"], unwritten, repair, Never);
        LinuxSample.Require(code == 0 && replies is [{ Kind: HelperReplyKind.Started }, .., { Kind: HelperReplyKind.Refused, Text: { } because }] && because.StartsWith("The record of the repair can't be written", StringComparison.Ordinal) && !unwritten.Asked.Contains(Switch), "A job without a journal ends with a reason.");
        Directory.Delete(journal);

        byte[] records = new HelperRequest(HelperRequest.CurrentVersion, HelperTask.Records).Write(), close = new HelperRequest(HelperRequest.CurrentVersion, HelperTask.Close) { Record = Hash, Fingerprint = Hash }.Write();
        (code, replies) = await RunAsync(["look"], Placed(Off()), records, Never);
        LinuxSample.Require(code == 0 && replies is [{ Kind: HelperReplyKind.Records, Records.Count: 0 }], "Looking needs no job.");
        foreach (var (why, args, computer, input) in new[]
        {
            ("without a word", Array.Empty<string>(), Placed(Works()), repair), ("with two words", ["repair", "now"], Placed(Works()), repair), ("with another word", ["shell"], Placed(Works()), repair),
            ("to repair with the permission to look", ["look"], Placed(Works()), repair), ("to close in a job", ["job"], Placed(Works()), close), ("from another place", ["job"], Works().Link("/proc/self/exe", "/tmp/killerbench-helper"), repair),
            ("with too much", ["job"], Placed(Works()), [.. repair, .. new byte[HelperRequest.MostBytes]])
        })
        {
            (code, replies) = await RunAsync(args, computer, input, Never);
            LinuxSample.Require(code == 0 && replies is [{ Kind: HelperReplyKind.Refused, Text.Length: > 0 }] && !computer.Asked.Contains(Switch), "The helper must refuse to be started " + why + ".");
        }

        // What systemd-run says when it starts nothing.
        LinuxSample.Require(HelperJob.Refusal("Failed to start transient service unit: Unit killerbench-repair.service was already loaded or has a fragment file.").Text?.Contains("Another repair", StringComparison.Ordinal) == true, "A second repair is told why.");
        LinuxSample.Require(HelperJob.Refusal("System has not been booted with systemd as init system.").Text?.Contains("not been booted", StringComparison.Ordinal) == true, "Another reason is shown as it is.");

        async Task<(int, HelperReply[])> RunAsync(string[] args, RecordedLinux computer, byte[] input, Func<HelperRequest, IProgress<HelperReply>, Task<HelperReply?>> job)
        {
            var output = new StringWriter();
            int code = await HelperProgram.RunAsync(args, computer, new MemoryStream(input), output, folder, job);
            return (code, [.. output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => Read(line.TrimEnd('\r')))]);
        }
    }

    // A copy from a folder or an AppImage has no helper, on purpose: a program that a normal account can change must never start as root.
    // So it says how to get the package. The commands are those of the Help page.
    private static async Task WithoutPackageAsync(string folder)
    {
        const string Repo = "https://packages.killertools.net/killertools";
        static RecordedLinux Apt() => new RecordedLinux().Tool("dpkg", "apt-get").File("/var/lib/dpkg/status", "");
        foreach (var (computer, command) in new (RecordedLinux, string?)[]
        {
            (Apt(), $"sudo wget -nv -NP /usr/share/keyrings {Repo}.gpg && sudo wget -nv -NP /etc/apt/sources.list.d {Repo}.sources && sudo apt update && sudo apt install killerbench"),
            (Apt().File("/etc/apt/sources.list.d/killertools.sources", ""), "sudo apt update && sudo apt install killerbench"),
            (new RecordedLinux().Tool("dnf"), $"sudo curl -fsSL -o /etc/yum.repos.d/killertools.repo {Repo}.repo && sudo dnf install killerbench"),
            (new RecordedLinux().Tool("dnf").File("/etc/yum.repos.d/killertools.repo", ""), "sudo dnf install killerbench"),
            (new RecordedLinux().Tool("zypper"), $"sudo zypper addrepo -f {Repo}.repo && sudo zypper refresh && sudo zypper install killerbench"),
            (new RecordedLinux().Tool("zypper").File("/etc/zypp/repos.d/killertools.repo", ""), "sudo zypper refresh && sudo zypper install killerbench"),
            // A system that comes as one image takes no package this way, and on others there is none to take.
            (new RecordedLinux().Tool("dnf").File("/run/ostree-booted", ""), null),
            (new RecordedLinux(), null),
        })
        {
            var hands = new RepairHands(computer, new HelperClient(computer), folder);
            var missing = hands.Missing();
            LinuxSample.Require(missing is { Kind: HelperEnd.NotInstalled } && missing.Install == command, "How to get the package: " + missing?.Install);
            LinuxSample.Require(missing?.Explain().English.EndsWith(command is null ? "It comes with KillerBench's package." : "To install it, run this in a terminal:\n" + command, StringComparison.Ordinal) == true, "What a person reads: " + missing?.Explain().English);
            var asked = await hands.AskAsync(new(HelperRequest.CurrentVersion, HelperTask.Records));
            LinuxSample.Require(asked.Kind == HelperEnd.NotInstalled && asked.Install == command, "The same when it was asked anyway: " + asked.Install);
            LinuxSample.Require(computer.Asked.Count == 0, "Nothing was started: " + string.Join(", ", computer.Asked));
        }
        // Where only root can look, there is no finding that could name the command. So it is there without one, unless something has to be picked first.
        var debian = Apt().File("/etc/os-release", LinuxRepairChecks.Trixie);
        var loose = new RepairHands(debian, new HelperClient(debian), folder);
        string? Yourself(string id) => loose.Yourself(LinuxRepairs.Find(id) ?? throw new Exception("There is no repair named " + id + "."), new Dictionary<string, string>());
        LinuxSample.Require(Yourself("boot.write-menu") == "Or do it yourself with: sudo update-grub", "Without a look: " + Yourself("boot.write-menu"));
        LinuxSample.Require(Yourself("packages.reinstall") is null, "Nobody knows yet which package it is.");
    }

    // What the window makes of the answers.
    private static void Answers()
    {
        string line = HelperOutput.Line(new(HelperReplyKind.Repair) { Repair = new(Clock, RecipeRunOutcome.Repaired, "Line 1\nLine 2 \u00fc", false) });
        LinuxSample.Require(!line.Contains('\n') && HelperClient.Reply(line) is { Repair.Detail: "Line 1\nLine 2 \u00fc" } && HelperClient.Reply("what?") is null, "Each answer is one line and comes out as it went in.");
        // Root only knows English. How its sentences are made goes along, and one that can't be read never costs the answer.
        Phrase full = $"{3} disks are full: {Exact("sda \"1\"")}.", free = $"Nothing is free on {Exact("sdb")}.";
        var scan = new ScanResult("Debian 13", DateTimeOffset.UnixEpoch, TimeSpan.Zero, [new("a", "b", "c", CheckStatus.Problem, full) { Items = [new("sdb", "sdb") { Detail = free }] }]);
        string sentences = string.Join('\n', Read(HelperOutput.Line(new(HelperReplyKind.Scan) { Scan = scan })).Phrases ?? []);
        LinuxSample.Require(sentences == PhraseJson.Write(full) + "\n" + PhraseJson.Write(free), "The answer says how its sentences are made: " + sentences);
        var heard = Read("""{"Kind":"Refused","Text":"Only 7 programs came through.","Phrases":["[3]","no","[\"Only {0} programs came through.\",7]"]}""");
        LinuxSample.Require(heard.Text is { } text && Phrase.From(text).Pattern == "Only {0} programs came through.", "The window knows how a sentence of the helper is made.");
        LinuxSample.Require(Read(HelperOutput.Line(HelperReply.Refused($"Nothing in here varies."))).Phrases is null, "A sentence without values says it all by itself.");
        HelperReply started = new(HelperReplyKind.Started), done = Read(line);
        LinuxSample.Require(HelperClient.Understand([started, done], 0) is { Kind: HelperEnd.Answered, Reply.Repair.Outcome: RecipeRunOutcome.Repaired }, "The answer is read.");
        LinuxSample.Require(HelperClient.Understand([], 126) is { Kind: HelperEnd.Dismissed }, "Cancel is Cancel.");
        LinuxSample.Require(HelperClient.Understand([], 127) is { Kind: HelperEnd.NotAllowed }, "No permission is said as such.");
        LinuxSample.Require(HelperClient.Understand([started], 126) is { Kind: HelperEnd.Lost }, "After the start, nobody says that nothing happened.");
        LinuxSample.Require(HelperClient.Understand([started], 0) is { Kind: HelperEnd.Lost } && HelperClient.Understand([], 0) is { Kind: HelperEnd.Lost }, "An answer that is missing is never a good one.");
    }

    // A small script plays the password box and the helper, so this runs real programs and changes nothing.
    private static async Task StopWaitingAsync(string scratch)
    {
        const string Started = """echo '{"Kind":"Started"}'""", Last = """echo '{"Kind":"Refused","Text":"no"}'""";
        string done = Path.Combine(scratch, "helper-went-on");
        var request = Request(Hash);

        var (talk, _) = await TalkAsync("read -r line; " + Started + "; " + Last + "; exit 5", stopAfter: null, passwordBox: true);
        LinuxSample.Require(talk is { Last.Text: "no", ExitCode: 5, GoesOn: false }, "A talk without a stop is heard to its end.");
        // The password box is still open. It is closed, and nothing can have happened.
        (_, bool canceled) = await TalkAsync("sleep 2; " + Started + "; echo x > '" + done + "'", stopAfter: 300, passwordBox: true);
        await Task.Delay(2500);
        LinuxSample.Require(canceled && !File.Exists(done), "Before the permission was given, canceling ends it.");
        // It has started. Nobody waits any more, and it goes on.
        (talk, canceled) = await TalkAsync(Started + "; sleep 1; echo x > '" + done + "'", stopAfter: 300, passwordBox: true);
        LinuxSample.Require(!canceled && talk is { GoesOn: true }, "After the start, canceling only ends the waiting.");
        await Task.Delay(1800);
        LinuxSample.Require(File.Exists(done), "The repair goes on by itself.");
        File.Delete(done);
        // As root there is no password box, so canceling can come between the request and the start.
        (talk, canceled) = await TalkAsync("sleep 1; " + Started + "; sleep 1; echo x > '" + done + "'", stopAfter: 200, passwordBox: false);
        LinuxSample.Require(!canceled && talk is { GoesOn: true }, "A start that comes a moment later is noticed.");
        await Task.Delay(1800);
        LinuxSample.Require(File.Exists(done), "It goes on too.");
        File.Delete(done);
        (_, canceled) = await TalkAsync("sleep 1; exit 1", stopAfter: 200, passwordBox: false);
        LinuxSample.Require(canceled, "When it ends without a start, nothing happened.");
        // Closing a record never says that it starts, so its answer is what tells that it was done.
        (talk, canceled) = await TalkAsync("sleep 1; echo '{\"Kind\":\"Closed\",\"Closed\":\"Closed\"}'", stopAfter: 200, passwordBox: false);
        LinuxSample.Require(!canceled && talk is { GoesOn: false, Last.Closed: CloseRepairOutcome.Closed }, "What was done before the stop is reported.");

        // pkexec ends when the thread that started it does, and an idle thread of the pool ends after 20 seconds. Somebody who types slowly keeps the password box.
        Task<HelperTalk>? slow = null;
        var brief = new Thread(() =>
        {
            slow = HelperTalk.RunAsync(new("setpriv", ["--pdeathsig", "TERM", "/bin/sh", "-c", "sleep 2; " + Last]), request, null, passwordBox: true, CancellationToken.None);
            // Long enough for the program to say that it wants to end with this thread.
            Thread.Sleep(700);
        });
        brief.Start();
        brief.Join();
        LinuxSample.Require(slow is not null && await slow is { Last.Text: "no", ExitCode: 0 }, "The password box stays open after the thread that asked for it is gone.");

        async Task<(HelperTalk?, bool)> TalkAsync(string script, int? stopAfter, bool passwordBox)
        {
            using var stop = new CancellationTokenSource();
            if (stopAfter is { } wait) stop.CancelAfter(wait);
            try { return (await HelperTalk.RunAsync(new("/bin/sh", ["-c", script]), request, null, passwordBox, stop.Token), false); }
            catch (OperationCanceledException) { return (null, true); }
        }
    }

    private static RecordedLinux Placed(RecordedLinux computer) => PlayedHelper.Placed(computer);

    private static string Repair(string more = "") => $$"""{"Version":"{{HelperRequest.CurrentVersion}}","Task":"Repair","Repair":"{{Clock}}","Confirmed":"{{Hash}}"{{more}}}""";
    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);
    private static HelperRequest Request(string confirmed) => new(HelperRequest.CurrentVersion, HelperTask.Repair) { Repair = Clock, Confirmed = confirmed };
    private static IReadOnlyList<OpenRepair> Open(string folder) => new FileRecipeOperationStore(Path.Combine(folder, "records")).ListOpen();

    // What the window does before it asks: it looks, shows the finding, and remembers exactly that.
    private static async Task<string> ConfirmAsync(RecordedLinux computer)
    {
        var preview = await RepairPreview.LookAsync(Clock, new Dictionary<string, string>(), computer);
        return preview is { Outcome: RecipeRunOutcome.RepairAvailable, Confirmation: { Length: 64 } confirmed } ? confirmed : throw new Exception("The preview offers the repair: " + preview.Detail);
    }

    private static HelperReply Read(string line) => HelperClient.Reply(line) ?? throw new Exception("The window can't read this line: " + line);

    private sealed class Heard : IProgress<HelperReply>
    {
        public List<HelperReply> Replies { get; } = [];
        public void Report(HelperReply value) => Replies.Add(value);
    }

    private sealed class BrokenPipe : StringWriter
    {
        public override void Write(string? value) => throw new IOException("Broken pipe");
        public override void WriteLine(string? value) => throw new IOException("Broken pipe");
        public override void Flush() => throw new IOException("Broken pipe");
    }
}
