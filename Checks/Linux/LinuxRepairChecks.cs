using System.IO;
using KillerBench.Engine.Core.Primitives;
using KillerBench.Engine.Core.Recipes;
using KillerBench.Engine.Linux;

/// <summary>The Linux repairs on a recorded computer: offered only where they were tried, done once, and called repaired only when the computer itself says so.</summary>
internal static class LinuxRepairChecks
{
    internal const string Clock = "network.clock-sync", Switch = "timedatectl --no-ask-password set-ntp true";
    private const string Ask = "timedatectl show", Others = "systemctl show chrony.service chronyd.service ntpsec.service ntpd.service ntp.service ntpd-rs.service openntpd.service phc2sys.service --property=Id,ActiveState";
    private const string Service = "systemctl show systemd-timesyncd.service chrony.service chronyd.service --property=Id,ActiveState";
    internal const string Trixie = "ID=debian\nVERSION_ID=\"13\"\nPRETTY_NAME=\"Debian GNU/Linux 13 (trixie)\"\n";

    internal static async Task RunAsync()
    {
        TestedSystemsAreExact();
        var library = LinuxRepairs.Library(new RecordedLinux());
        foreach (string about in new[] { Trixie, "ID=arch\n" })
        {
            var valid = RecipePackValidation.Validate(LinuxRepairs.Pack(new RecordedLinux().File("/etc/os-release", about)), library);
            LinuxSample.Require(valid.IsValid, "The repairs are valid recipes: " + string.Join(" ", valid.Issues.Select(issue => issue.ToString())));
        }
        LinuxSample.Require(LinuxRepairs.All.All(repair => LinuxChecks.Find(repair.Check) is not null), "Every repair belongs to a check.");
        await ClockAsync();
        Console.WriteLine("PASS: the Linux repair is offered only where it was tried, runs once, and is called repaired only after a time server answered; recorded computer only.");
    }

    private static void TestedSystemsAreExact()
    {
        foreach (var (about, wanted) in new[]
        {
            (Trixie, TestedSystems.Debian13), ("ID=ubuntu\nVERSION_ID=\"26.04\"\n", TestedSystems.Ubuntu2604), ("ID=ubuntu\nVERSION_ID=\"24.04\"\n", TestedSystems.Ubuntu2404),
            ("ID=linuxmint\nVERSION_ID=\"22.2\"\nID_LIKE=\"ubuntu debian\"\n", TestedSystems.Ubuntu2404), ("ID=fedora\nVERSION_ID=44\n", TestedSystems.Fedora44), ("ID=\"opensuse-leap\"\nVERSION_ID=\"16.1\"\n", TestedSystems.Leap16),
            ("ID=debian\nVERSION_ID=\"12\"\n", TestedSystems.None), ("ID=fedora\nVERSION_ID=45\n", TestedSystems.None), ("ID=pop\nVERSION_ID=\"24.04\"\nID_LIKE=\"ubuntu debian\"\n", TestedSystems.None),
            ("ID=debian\nPRETTY_NAME=\"Debian GNU/Linux forky/sid\"\n", TestedSystems.None), ("ID=linuxmint\nVERSION_ID=\"220\"\n", TestedSystems.None)
        })
            LinuxSample.Require(LinuxHost.Tested(new RecordedLinux().File("/etc/os-release", about)) == wanted, "'" + about.Replace('\n', ' ') + "' should be " + wanted + ".");
        LinuxSample.Require(LinuxHost.Tested(new RecordedLinux().File("/etc/os-release", Trixie).File("/proc/sys/kernel/osrelease", "6.18.4.1-microsoft-standard-WSL2\n")) == TestedSystems.None, "Nothing is ever repaired in WSL.");
        // Silverblue and its relatives call themselves Fedora 44 too. Their system comes as one image, and packages can't be changed in it.
        LinuxSample.Require(LinuxHost.Tested(new RecordedLinux().File("/etc/os-release", LinuxRpmRepairChecks.Fedora + "VARIANT_ID=silverblue\n").File("/run/ostree-booted", "")) == TestedSystems.None, "A Fedora that comes as an image is another system.");
    }

    private static async Task ClockAsync()
    {
        // Looking offers the repair and changes nothing.
        var off = Off();
        var offer = await RunAsync(off, authorize: false);
        Ends(offer, RecipeRunOutcome.RepairAvailable, uncertain: false);
        LinuxSample.Require(!off.Asked.Contains(Switch), "Looking changes nothing.");
        // The scan calls the same thing a problem and names the repair.
        var scan = await LinuxSample.CheckAsync(Off(), "network.clock");
        LinuxSample.Require(scan.Status == KillerBench.Engine.Core.Checks.CheckStatus.Problem && scan.Repairs is [Clock], "The scan names the repair.");
        LinuxSample.Require((await LinuxSample.CheckAsync(Off("ID=fedora\nVERSION_ID=44\n"), "network.clock")).Repairs.Count == 0, "Where it wasn't tried, the scan shows only the command.");

        // The time server answers at the third look.
        var works = Off();
        works.Change(Switch, computer => { SwitchedOn(computer); computer.AfterWaiting(2, later => later.File("/run/systemd/timesync/synchronized", "")); });
        Ends(await RunAsync(works), RecipeRunOutcome.Repaired, uncertain: false);
        LinuxSample.Require(works.Asked.Count(command => command == Switch) == 1 && works.Waited == TimeSpan.FromSeconds(4), "It is done once, and waiting ends with the answer.");

        // The kernel still says "right" from before. That is no proof.
        var silent = Off(right: "yes");
        silent.Change(Switch, SwitchedOn);
        var unproven = await RunAsync(silent);
        Ends(unproven, RecipeRunOutcome.NeedsAttention, uncertain: true);
        LinuxSample.Require(silent.Waited == TimeSpan.FromMinutes(2) && unproven.Detail.Contains("no time server", StringComparison.Ordinal), "It waits two minutes and says why: " + unproven.Detail);

        var chrony = Off();
        chrony.Change(Switch, computer => { computer.Answer(Ask, Says("yes", "yes")).Answer(Service, Active("chrony")).Answer("chronyc -c tracking", "C0000201,192.0.2.1,3,1798018918.1,0.0,0.0,0.0,0.1,0.1,0.1,0.1,0.1,64.0,Normal\n"); });
        Ends(await RunAsync(chrony), RecipeRunOutcome.Repaired, uncertain: false);
        var asking = Off();
        // Recorded on Ubuntu 26.04, before a server answered.
        asking.Change(Switch, computer => { computer.Answer(Ask, Says("yes", "yes")).Answer(Service, Active("chrony")).Answer("chronyc -c tracking", "00000000,,0,0.000000000,0.000000000,0.000000000,0.000000000,0.000,0.000,0.000,1.000000000,1.000000000,0.0,Not synchronised\n"); });
        Ends(await RunAsync(asking), RecipeRunOutcome.NeedsAttention, uncertain: true);

        // What can go wrong with the command itself.
        var refused = Off();
        refused.Change(Switch, _ => { }, 1, "Failed to set ntp: Access denied");
        var failed = await RunAsync(refused);
        Ends(failed, RecipeRunOutcome.Unknown, uncertain: true);
        LinuxSample.Require(failed.Detail.Contains("Access denied", StringComparison.Ordinal), "The tool's own words are shown: " + failed.Detail);
        var absent = Off();
        absent.Stop(Switch, IncompleteException.NotStarted("timedatectl didn't start: No such file or directory"));
        Ends(await RunAsync(absent), RecipeRunOutcome.Blocked, uncertain: false);

        // Not from a normal account, not where it wasn't tried, and not when there is nothing to repair.
        var person = Off();
        Ends(await RunAsync(person, elevated: false), RecipeRunOutcome.Blocked, uncertain: false);
        var untested = Off("ID=fedora\nVERSION_ID=44\n");
        Ends(await RunAsync(untested), RecipeRunOutcome.NeedsAttention, uncertain: false);
        var fine = Off();
        SwitchedOn(fine);
        Ends(await RunAsync(fine), RecipeRunOutcome.Clear, uncertain: false);
        LinuxSample.Require(new[] { person, untested, fine }.All(computer => !computer.Asked.Contains(Switch)), "None of these changed anything.");
        // What was confirmed isn't there any more.
        var changed = Off();
        Ends(await RunAsync(changed, confirmed: _ => false), RecipeRunOutcome.Blocked, uncertain: false);
        LinuxSample.Require(!changed.Asked.Contains(Switch), "Something else than what was confirmed is never done.");
    }

    private static string Says(string on, string right) => $"Timezone=UTC\nLocalRTC=no\nCanNTP=yes\nNTP={on}\nNTPSynchronized={right}\n";
    private static string Active(string? name) => string.Join("\n", new[] { "systemd-timesyncd", "chrony", "chronyd" }.Select(service => $"Id={service}.service\nActiveState={(service == name ? "active" : "inactive")}\n"));

    internal static RecordedLinux Off(string about = Trixie, string right = "no") => new RecordedLinux { IsRoot = true, UserId = 0, Home = "/root" }.File("/etc/os-release", about).File("/proc/uptime", "9000 1\n")
        .Answer(Ask, Says("no", right)).Answer(Others, string.Concat(Enumerable.Repeat("Id=x.service\nActiveState=inactive\n\n", 8)));

    internal static void SwitchedOn(RecordedLinux computer) => computer.Answer(Ask, Says("yes", "yes")).Answer(Service, Active("systemd-timesyncd"));

    /// <summary>A computer on which the repair does what it should.</summary>
    internal static RecordedLinux Works(string about = Trixie) => Off(about).Change(Switch, computer => { SwitchedOn(computer); computer.File("/run/systemd/timesync/synchronized", ""); });

    private static async Task<RecipeRunResult> RunAsync(RecordedLinux computer, bool authorize = true, bool elevated = true, Func<PrimitiveResult, bool>? confirmed = null)
    {
        var recipe = LinuxRepairs.Pack(computer).Recipes.Single(recipe => recipe.Id == Clock);
        return await new RecipeRunner(LinuxRepairs.Library(computer), new MemoryRecipeJournal(), new MemoryRecipeOperationStore())
            .RunAsync(recipe, new() { AuthorizeRepair = authorize, Elevated = elevated, StillConfirmed = confirmed });
    }

    private static void Ends(RecipeRunResult result, RecipeRunOutcome outcome, bool uncertain) =>
        LinuxSample.Require(result.Outcome == outcome && result.ExecutionUncertain == uncertain, "It should end with " + outcome + (uncertain ? ", uncertain," : "") + " and ends with " + result.Outcome + (result.ExecutionUncertain ? ", uncertain" : "") + ": " + result.Detail);
}
