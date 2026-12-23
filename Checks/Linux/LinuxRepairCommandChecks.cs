using System.IO;
using KillerBench.Cli.Linux;
using KillerBench.Engine.Linux;

/// <summary>Repairing from the Linux command line. The helper behind it is the real one with both of its stages; only the password box and the system's job are played.</summary>
internal static class LinuxRepairCommandChecks
{
    private const string Clock = "network.clock-sync";

    internal static async Task RunAsync(string scratch)
    {
        string folder = Path.Combine(scratch, "linux-repair-commands-" + Guid.NewGuid().ToString("N"));
        try
        {
            await PreviewAsync(folder);
            await RepairAsync(folder);
            await ChangesAsync(folder);
            await PickAsync(folder);
            await PersonalAsync(folder);
            await ReviewAsync(folder);
            await EndsAsync(folder);
            await DeeperAsync(folder);
            await RootLooksAsync(folder);
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true); }
        Console.WriteLine("PASS: the Linux command line shows a repair before it does it, asks the helper once, and never says that nothing happened when something did; recorded computer only.");
    }

    private static async Task PreviewAsync(string folder)
    {
        var computer = Person(LinuxRepairChecks.Off());
        var helper = new PlayedHelper(LinuxRepairChecks.Works(), folder);
        var (code, text, error) = await RunAsync(computer, helper, "repair", Clock);
        LinuxSample.Require(code == 0 && error.Length == 0 && helper.Asked.Count == 0, "Looking at a repair needs no password: " + code + text + error);
        foreach (string part in new[] { "Turn on clock sync", "is switched off", "The clock can jump", "sudo timedatectl set-ntp false", "Nothing was changed", "killerbench-cli repair " + Clock + " --execute" })
            LinuxSample.Require(text.Contains(part, StringComparison.Ordinal), "The preview says '" + part + "': " + text);

        (code, text, _) = await RunAsync(computer, helper, "repair", "list");
        LinuxSample.Require(code == 0 && text.Contains(Clock, StringComparison.Ordinal), "The repairs of this system are listed: " + text);
        var other = Person(LinuxRepairChecks.Off("ID=fedora\nVERSION_ID=44\n"));
        (code, text, _) = await RunAsync(other, helper, "repair", "list");
        LinuxSample.Require(code == 0 && !text.Contains(Clock, StringComparison.Ordinal) && text.Contains("services.restart", StringComparison.Ordinal), "Each system lists what was tried there: " + text);
        (code, text, _) = await RunAsync(Person(LinuxRepairChecks.Off("ID=fedora\nVERSION_ID=45\n")), helper, "repair", "list");
        LinuxSample.Require(code == 0 && !text.Contains("services.restart", StringComparison.Ordinal) && text.Contains("on this system", StringComparison.Ordinal), "Where none was tried, the list says so: " + text);
        // It shows the command there and doesn't offer to do it.
        (code, text, _) = await RunAsync(other, helper, "repair", Clock, "--execute");
        LinuxSample.Require(code == 3 && helper.Asked.Count == 0 && text.Contains("sudo timedatectl set-ntp true", StringComparison.Ordinal) && !text.Contains("--execute", StringComparison.Ordinal), "It isn't done where it wasn't tried: " + code + text);
        var fine = LinuxRepairChecks.Off();
        LinuxRepairChecks.SwitchedOn(fine);
        (code, text, _) = await RunAsync(Person(fine), helper, "repair", Clock, "--execute");
        LinuxSample.Require(code == 0 && helper.Asked.Count == 0 && text.Contains("nothing to repair", StringComparison.OrdinalIgnoreCase), "What works isn't repaired: " + code + text);
        // The scan says that there is a repair.
        (code, text, _) = await RunAsync(computer, helper, "check", "network.clock");
        LinuxSample.Require(code == 3 && text.Contains("killerbench-cli repair " + Clock, StringComparison.Ordinal), "The check leads to the repair: " + text);

        foreach (string[] wrong in new string[][] { ["repair"], ["repair", "no.such"], ["repair", Clock, "--now"], ["repair", Clock, "--option"], ["repair", Clock, "--option", "unit"], ["repair", Clock, "--option", "unit=x"], ["review", "x", "y"], ["review", "x", "--close"], ["review", "x"], ["review", new string('A', 64), "--close", "x"] })
        {
            (code, text, error) = await RunAsync(computer, helper, wrong);
            LinuxSample.Require(code == 2 && text.Length == 0 && error.Length > 0 && helper.Asked.Count == 0, "'" + string.Join(' ', wrong) + "' is refused with 2: " + code + text);
        }
    }

    private static async Task RepairAsync(string folder)
    {
        var helper = new PlayedHelper(LinuxRepairChecks.Works(), Path.Combine(folder, "a"));
        var (code, text, error) = await RunAsync(Person(LinuxRepairChecks.Off()), helper, "repair", Clock, "--execute");
        LinuxSample.Require(code == 0 && helper.Asked is ["repair"] && text.Contains("Repaired", StringComparison.Ordinal) && !text.Contains("Nothing was changed", StringComparison.Ordinal), "It is repaired with one question for the password: " + code + text + error);
    }

    // What a person confirms is every single package, so every single one is shown.
    private static async Task ChangesAsync(string folder)
    {
        var (code, text, error) = await RunAsync(LinuxPackageRepairChecks.Apt(root: false).Answer("dpkg --dry-run --configure -a", string.Concat(Enumerable.Range(1, 12).Select(number => "Setting up tool" + number + " (1." + number + ") ...\n"))),
            new PlayedHelper(LinuxPackageRepairChecks.Apt(root: true), Path.Combine(folder, "changes")), "repair", "packages.finish-installs");
        LinuxSample.Require(code == 0 && Enumerable.Range(1, 12).All(number => text.Split('\n').Any(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries) is [var name, var version] && name == "tool" + number && version.Trim() == "1." + number)), "All twelve are listed: " + code + text + error);
    }

    // The names of some services hold a backslash, which a shell takes away unless it is quoted.
    private static async Task PickAsync(string folder)
    {
        const string Service = @"nbd\x2d1.service", Restart = "systemctl restart --no-block -- " + Service;
        var person = LinuxServiceRepairChecks.OneFailed(new RecordedLinux(), Service);
        var root = LinuxServiceRepairChecks.OneFailed(new RecordedLinux { IsRoot = true, UserId = 0, Home = "/root" }, Service);
        root.Change(Restart, computer => computer.Answer(LinuxServiceRepairChecks.State(Service), LinuxServiceRepairChecks.Says("failed", "failed", result: "exit-code")));
        var helper = new PlayedHelper(root, Path.Combine(folder, "pick"));

        var (code, text, error) = await RunAsync(person, helper, "repair", "services.restart");
        LinuxSample.Require(code == 0 && text.Contains(Service, StringComparison.Ordinal) && text.Contains("About it", StringComparison.Ordinal) && text.Contains("killerbench-cli repair services.restart --option service=NAME", StringComparison.Ordinal), "What can be picked is listed, with the command for it: " + code + text + error);
        (code, text, _) = await RunAsync(person, helper, "repair", "services.restart", "--execute");
        LinuxSample.Require(code == 3 && helper.Asked.Count == 0 && text.Contains("Nothing was changed", StringComparison.Ordinal), "Without a choice nothing is done: " + code + text);
        (code, text, _) = await RunAsync(person, helper, "repair", "services.restart", "--option", "service=ssh.service", "--execute");
        LinuxSample.Require(code == 3 && helper.Asked.Count == 0 && text.Contains("'ssh.service' isn't on the list", StringComparison.Ordinal), "What isn't on the list isn't done: " + code + text);
        (code, text, _) = await RunAsync(person, helper, "repair", "services.restart", "--option", "service=" + Service);
        LinuxSample.Require(code == 0 && text.Contains("--option 'service=" + Service + "' --execute", StringComparison.Ordinal) && text.Contains("sudo systemctl stop '" + Service + "'", StringComparison.Ordinal), "The commands can be copied as they are: " + text);
        (code, text, _) = await RunAsync(person, helper, "repair", "services.restart", "--option", "service=" + Service, "--execute");
        LinuxSample.Require(code == 3 && text.Contains("failed again", StringComparison.Ordinal) && !text.Contains("Repaired", StringComparison.Ordinal), "A failed repair says so: " + code + text);
        (code, text, _) = await RunAsync(person, helper, "review");
        LinuxSample.Require(code == 3 && text.Contains("Restart a failed service: " + Service, StringComparison.Ordinal), "The review says which one it was: " + text);
    }

    // What is the person's own needs no password, neither for the repair nor for its record.
    private static async Task PersonalAsync(string folder)
    {
        var helper = new PlayedHelper(LinuxRepairChecks.Off(), Path.Combine(folder, "personal")) { End = HelperEnd.Dismissed };
        string[] repair = ["repair", LinuxPersonalRepairChecks.SignIn, "--option", "file=.Xauthority"];
        var (code, text, error) = await RunAsync(LinuxPersonalRepairChecks.Movable(), helper, repair);
        LinuxSample.Require(code == 0 && text.Contains("mv ~/.Xauthority.killerbench-old ~/.Xauthority", StringComparison.Ordinal) && text.Contains("needs no password", StringComparison.Ordinal), "The preview shows the way back: " + code + text + error);
        (code, text, error) = await RunAsync(LinuxPersonalRepairChecks.Movable(), helper, [.. repair, "--execute"]);
        LinuxSample.Require(code == 0 && helper.Asked.Count == 0 && text.Contains("Repaired. ", StringComparison.Ordinal), "It is repaired without asking for a password: " + code + text + error);

        (code, text, error) = await RunAsync(LinuxPersonalRepairChecks.Movable(moves: false), helper, [.. repair, "--execute"]);
        LinuxSample.Require(code == 3 && helper.Asked.Count == 0 && text.Contains("killerbench-cli review", StringComparison.Ordinal), "What isn't proven leads to the review: " + code + text + error);
        // The person's own record is shown even when they don't enter the password for the others.
        (code, text, error) = await RunAsync(LinuxPersonalRepairChecks.Movable(), helper, "review");
        LinuxSample.Require(code == 3 && helper.Asked.Count == 1 && text.Contains("Move a blocking sign-in file aside: .Xauthority", StringComparison.Ordinal) && error.Contains("only with the password", StringComparison.Ordinal), "The own record is listed first: " + code + text + error);
        string look = Words(text, "review ");
        (code, text, error) = await RunAsync(LinuxPersonalRepairChecks.Movable(), helper, look.Split(' '));
        LinuxSample.Require(code == 3 && helper.Asked.Count == 1, "Looking at it needs none: " + code + text + error);
        (code, text, error) = await RunAsync(LinuxPersonalRepairChecks.Movable(), helper, Words(text, "--close ").Split(' '));
        LinuxSample.Require(code == 0 && helper.Asked.Count == 1 && text.Contains("closed", StringComparison.Ordinal), "Nor does closing it: " + code + text + error);

        // Root has a home folder of its own, where everything is fine. Saying that would be true and wrong.
        (code, text, error) = await RunAsync(new RecordedLinux { IsRoot = true, UserId = 0, Home = "/root" }.File("/etc/os-release", LinuxRepairChecks.Trixie), helper, [.. repair, "--execute"]);
        LinuxSample.Require(code == 2 && error.Contains("without sudo", StringComparison.Ordinal) && text.Length == 0, "With sudo it is sent away: " + code + text + error);

        static string Words(string text, string part)
        {
            string line = text.Split('\n').Select(line => line.Trim()).Single(line => line.Contains("killerbench-cli ", StringComparison.Ordinal) && line.Contains(part, StringComparison.Ordinal));
            return line[(line.IndexOf("killerbench-cli ", StringComparison.Ordinal) + "killerbench-cli ".Length)..];
        }
    }

    private static async Task ReviewAsync(string folder)
    {
        string own = Path.Combine(folder, "b");
        var silent = LinuxRepairChecks.Off();
        silent.Change(LinuxRepairChecks.Switch, LinuxRepairChecks.SwitchedOn);
        var helper = new PlayedHelper(silent, own);
        var person = Person(LinuxRepairChecks.Off());
        var (code, text, _) = await RunAsync(person, helper, "review");
        LinuxSample.Require(code == 0 && text.Contains("No repair is open", StringComparison.Ordinal), "Without a record there is nothing to review: " + text);
        (code, text, _) = await RunAsync(person, helper, "repair", Clock, "--execute");
        LinuxSample.Require(code == 3 && text.Contains("no time server", StringComparison.Ordinal) && text.Contains("killerbench-cli review", StringComparison.Ordinal) && !text.Contains("Repaired", StringComparison.Ordinal), "What isn't proven leads to the review: " + code + text);
        (code, text, _) = await RunAsync(person, helper, "review");
        string look = text.Split('\n').Select(line => line.Trim()).Single(line => line.Contains("killerbench-cli review ", StringComparison.Ordinal));
        LinuxSample.Require(code == 3 && text.Contains("Turn on clock sync", StringComparison.Ordinal), "The open repair is listed: " + text);
        (code, text, _) = await RunAsync(person, helper, Words(look));
        string close = text.Split('\n').Select(line => line.Trim()).Single(line => line.Contains("--close ", StringComparison.Ordinal));
        LinuxSample.Require(code == 3, "Looking again leaves it open: " + text);
        (code, text, _) = await RunAsync(person, helper, Words(close));
        LinuxSample.Require(code == 0 && text.Contains("closed", StringComparison.OrdinalIgnoreCase), "The command that it shows closes it: " + code + text);
        (code, text, _) = await RunAsync(person, helper, "review");
        LinuxSample.Require(code == 0, "Then none is open: " + text);

        static string[] Words(string line) => line[(line.IndexOf("killerbench-cli ", StringComparison.Ordinal) + "killerbench-cli ".Length)..].Split(' ');
    }

    // What the person reads when the helper doesn't answer.
    private static async Task EndsAsync(string folder)
    {
        foreach (var (end, wanted, part) in new[] { (HelperEnd.Dismissed, 130, "nothing was changed"), (HelperEnd.NotAllowed, 1, "nothing was changed"), (HelperEnd.NotInstalled, 1, "isn't installed"), (HelperEnd.NoPasswordBox, 1, "sudo"), (HelperEnd.Lost, 3, "killerbench-cli review") })
        {
            var (code, text, error) = await RunAsync(Person(LinuxRepairChecks.Off()), new PlayedHelper(LinuxRepairChecks.Works(), folder) { End = end }, "repair", Clock, "--execute");
            LinuxSample.Require(code == wanted && error.Contains(part, StringComparison.OrdinalIgnoreCase) && !text.Contains("Repaired", StringComparison.Ordinal), end + " ends with " + wanted + ": " + code + text + error);
            LinuxSample.Require(end != HelperEnd.Lost || !(text + error).Contains("nothing was changed", StringComparison.OrdinalIgnoreCase), "A lost repair is never called no change: " + error);
        }
        // Ctrl+C before and after the start.
        foreach (bool started in new[] { false, true })
        {
            using var stop = new CancellationTokenSource();
            var helper = new PlayedHelper(LinuxRepairChecks.Works(), folder) { StopAfterStart = started, Stop = stop };
            var (code, text, error) = await RunAsync(Person(LinuxRepairChecks.Off()), helper, stop.Token, "repair", Clock, "--execute");
            LinuxSample.Require(code == 130 && error.Contains(started ? "goes on by itself" : "Nothing was changed", StringComparison.Ordinal) && error.Contains("Nothing was changed", StringComparison.Ordinal) != started, "Ctrl+C " + (started ? "after" : "before") + " the start says the truth: " + code + text + error);
        }
    }

    private static async Task DeeperAsync(string folder)
    {
        // As a person the log is closed. Root can read it.
        const string Snapshots = "storage.snapshots";
        var root = LinuxRepairChecks.Off();
        var person = Person(LinuxRepairChecks.Off()).File("/etc/snapper/configs/root", "").Fail("snapper --machine-readable csv --iso --config root list --columns number,date", "No permissions.");
        var helper = new PlayedHelper(root, folder);
        var (code, text, error) = await RunAsync(person, helper, "check", Snapshots, "--deeper");
        LinuxSample.Require(helper.Asked is ["look"] && code == 0 && text.Contains("Not here", StringComparison.Ordinal), "The answer of root counts: " + code + text + error);
        // Without the password there is still the person's own answer, and it is said that it isn't the full one.
        const string Way = "killerbench-cli check " + Snapshots + " --deeper";
        LinuxSample.Require(!text.Contains(Way, StringComparison.Ordinal), "After the answer of root, the password isn't offered again: " + text);
        (code, text, error) = await RunAsync(person, new PlayedHelper(root, folder) { End = HelperEnd.Dismissed, Said = "Error executing command as another user: Request dismissed" }, "check", Snapshots, "--deeper");
        LinuxSample.Require(code == 3 && text.Contains("Incomplete", StringComparison.Ordinal) && error == "No password was entered. These are the answers without it." + Environment.NewLine, "Cancel leaves the first answer and is no error: " + code + text + error);
        LinuxSample.Require(text.Contains(Way, StringComparison.Ordinal), "It says how to get the full answer: " + text);
        // A real refusal keeps what the system said.
        (_, _, error) = await RunAsync(person, new PlayedHelper(root, folder) { End = HelperEnd.NotAllowed, Said = "Not authorized." }, "check", Snapshots, "--deeper");
        LinuxSample.Require(error.Contains("The system said: Not authorized." + Environment.NewLine + "These are the answers without root.", StringComparison.Ordinal), "A refusal says why: " + error);
        (_, text, _) = await RunAsync(person, helper, "check", Snapshots);
        LinuxSample.Require(text.Contains(Way, StringComparison.Ordinal) && helper.Asked is ["look"], "Without --deeper it says that there is more to see, and asks for nothing: " + text);
        // Nothing here needs root, so nobody is asked for a password.
        (code, _, _) = await RunAsync(Person(LinuxRepairChecks.Off()), helper, "check", "network.clock", "--deeper");
        LinuxSample.Require(code == 3 && helper.Asked.Count == 1, "The password is asked for only when it helps.");
    }

    // What only root can see is looked at by the helper, so there is one question for the password before the list and one before the repair.
    private static async Task RootLooksAsync(string folder)
    {
        const string Id = "packages.reinstall", Pick = "package=libfoo1:amd64", Again = "apt-get install --reinstall --yes --no-remove --option Dpkg::Options::=--force-confold libfoo1:amd64=1.4-2";
        var root = LinuxPackageRepairChecks.Damaged(root: true).Change(Again, computer => computer.Answer(LinuxPackageRepairChecks.Verify + " libfoo1:amd64", ""));
        // Nothing is recorded for the person, so a look without root would end the test.
        var person = LinuxPackageRepairChecks.Apt(root: false);
        var helper = new PlayedHelper(root, Path.Combine(folder, "root-looks"));
        var (code, text, error) = await RunAsync(person, helper, "repair", Id);
        LinuxSample.Require(code == 0 && helper.Asked is ["look"] && text.Contains("cups-client", StringComparison.Ordinal) && text.Contains("--option package=NAME", StringComparison.Ordinal), "Root lists what can be picked: " + code + text + error);
        (code, text, error) = await RunAsync(person, helper, "repair", Id, "--option", Pick);
        LinuxSample.Require(code == 0 && helper.Asked is ["look", "look"] && text.Contains("1.4-2", StringComparison.Ordinal) && text.Contains("Nothing was changed", StringComparison.Ordinal), "It shows what comes back: " + code + text + error);
        (code, text, error) = await RunAsync(person, helper, "repair", Id, "--option", Pick, "--execute");
        LinuxSample.Require(code == 0 && helper.Asked is ["look", "look", "look", "repair"] && text.Contains("Repaired", StringComparison.Ordinal), "Then it is repaired: " + code + text + error);
        (code, text, error) = await RunAsync(person, new PlayedHelper(root, folder) { End = HelperEnd.Dismissed }, "repair", Id, "--option", Pick, "--execute");
        LinuxSample.Require(code == 130 && error.Contains("nothing was changed", StringComparison.Ordinal) && text.Length == 0, "Without the password there is nothing to show: " + code + text + error);
        // Where it isn't offered, nobody is asked for a password for nothing.
        helper = new PlayedHelper(root, folder);
        (code, text, _) = await RunAsync(new RecordedLinux().File("/etc/os-release", "ID=arch\n"), helper, "repair", Id);
        LinuxSample.Require(code != 130 && helper.Asked.Count == 0, "On another system nobody is asked: " + code + text);
        // zypper shows its plan only to root, and apt shows it to everyone. So the same repair asks for the password only on openSUSE.
        const string Fit = "packages.fix-dependencies";
        helper = new PlayedHelper(LinuxRpmRepairChecks.Missing(root: true), Path.Combine(folder, "leap"));
        (code, text, _) = await RunAsync(LinuxRpmRepairChecks.Missing(root: false), helper, "repair", Fit);
        LinuxSample.Require(code == 0 && helper.Asked is ["look"] && text.Contains("libreadline8", StringComparison.Ordinal), "On openSUSE root looks: " + code + text);
        var debian = LinuxPackageRepairChecks.Apt(root: false).Answer("apt-get -s install -f", "0 upgraded, 0 newly installed, 0 to remove and 0 not upgraded.\n");
        helper = new PlayedHelper(debian, folder);
        (code, text, _) = await RunAsync(debian, helper, "repair", Fit);
        LinuxSample.Require(code == 0 && helper.Asked.Count == 0 && text.Contains("nothing to repair", StringComparison.Ordinal), "On Debian nobody is asked: " + code + text);
        // The helper doesn't look for someone who can do it alone.
        var reply = (await new PlayedHelper(LinuxPackageRepairChecks.Apt(root: true), Path.Combine(folder, "debian")).AskAsync(new(HelperRequest.CurrentVersion, HelperTask.Preview) { Repair = Fit })).Reply;
        LinuxSample.Require(reply is { Kind: HelperReplyKind.Refused } && reply.Text?.Contains("without root", StringComparison.Ordinal) == true, "Nor does root look there: " + reply?.Kind + " " + reply?.Text);
    }

    private static RecordedLinux Person(RecordedLinux computer) { computer.IsRoot = false; computer.UserId = 1000; computer.Home = "/home/person"; return computer; }

    private static Task<(int Code, string Text, string Error)> RunAsync(RecordedLinux computer, PlayedHelper helper, params string[] arguments) => RunAsync(computer, helper, CancellationToken.None, arguments);

    private static async Task<(int Code, string Text, string Error)> RunAsync(RecordedLinux computer, PlayedHelper helper, CancellationToken token, params string[] arguments)
    {
        StringWriter output = new(), error = new();
        int code = await LinuxCommands.RunAsync(arguments, computer, new RepairHands(computer, helper, helper.Own), output, error, token);
        return (code, output.ToString(), error.ToString());
    }

    /// <summary>Runs both stages of the real helper here, on the recorded computer as root sees it.</summary>
    private sealed class PlayedHelper(RecordedLinux root, string folder) : IHelper
    {
        /// <summary>Where the person's own records are, apart from those of root.</summary>
        public string Own => Path.Combine(folder, "own");
        public List<string> Asked { get; } = [];
        public HelperEnd End { get; init; } = HelperEnd.Answered;
        /// <summary>The words of pkexec, when there is no answer.</summary>
        public string? Said { get; init; }
        public CancellationTokenSource? Stop { get; init; }
        public bool StopAfterStart { get; init; }

        public async Task<HelperAnswer> AskAsync(HelperRequest request, IProgress<HelperReply>? progress = null, CancellationToken token = default)
        {
            Asked.Add(HelperRequest.ModeOf(request.Task));
            if (StopAfterStart) progress?.Report(new(HelperReplyKind.Started));
            if (Stop is not null) { await Stop.CancelAsync(); if (StopAfterStart) return new(HelperEnd.GoesOn); token.ThrowIfCancellationRequested(); }
            if (End != HelperEnd.Answered) return new(End) { Said = Said };
            LinuxHelperChecks.Placed(root);
            var (code, replies) = await StageAsync(HelperRequest.ModeOf(request.Task));
            return HelperClient.Understand(replies, code);

            async Task<(int, HelperReply[])> StageAsync(string word)
            {
                var output = new StringWriter();
                int code = await HelperProgram.RunAsync([word], root, new MemoryStream(request.Write()), output, folder, async (_, said) =>
                {
                    var (_, job) = await StageAsync("job");
                    foreach (var reply in job[..^1]) said.Report(reply);
                    return job[^1];
                });
                return (code, [.. output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => HelperClient.Reply(line.TrimEnd('\r')) ?? throw new Exception("The window can't read this line: " + line))]);
            }
        }
    }
}
