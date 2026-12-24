using System.Text.RegularExpressions;
using KillerBench.Engine.Core.Checks;

/// <summary>The person who reads a problem's page has a broken PC, so its texts don't talk like the code behind them, and they still say what can go wrong.</summary>
internal static partial class PlainWordsChecks
{
    internal static void Run()
    {
        var texts = Texts().ToArray();
        var odd = texts.Where(text => CodeWords().IsMatch(text.Words)).Select(text => text.Where + ": " + CodeWords().Match(text.Words).Value + " in \"" + text.Words + "\"").ToArray();
        Require(odd.Length == 0, odd.Length + " texts talk like the code:" + Environment.NewLine + string.Join(Environment.NewLine, odd));
        var open = texts.Where(text => text.Sentence && !Regex.IsMatch(text.Words, @"([.?!]|\n(Command|Setting): .+)$")).Select(text => text.Where + ": " + text.Words).ToArray();
        Require(open.Length == 0, "Every text ends like a sentence, or with its command on a line of its own:" + Environment.NewLine + string.Join(Environment.NewLine, open));
        Consequences();
        Tools();
        Console.WriteLine("PASS: " + texts.Length + " texts on the problem and repair pages use everyday words, and the ones about a risk still name it.");
    }

    private static IEnumerable<(string Where, string Words, bool Sentence)> Texts()
    {
        foreach (var problem in WindowsSymptomCatalog.Build().Symptoms)
        {
            yield return (problem.Id + " description", problem.Description, true);
            yield return (problem.Id + " advice", WindowsProblems.Advice(problem), true);
        }
        foreach (var tool in WindowsBench.List.Areas.SelectMany(area => area.Tools))
        {
            yield return (tool.Id + " sentence", tool.About, true);
            foreach (var detail in tool.Looks.Concat(tool.Changes))
            {
                yield return (tool.Id + " detail", detail.Name, false);
                if (detail.About.Length > 0) yield return (tool.Id + " " + detail.Name, detail.About, true);
            }
        }
        foreach (var recipe in WindowsPacks.All().SelectMany(pack => pack.Recipes))
        {
            // It stands after "Verified: ", and the period comes from there.
            if (recipe.Action is not null) yield return (recipe.Id + " proof", recipe.VerificationScope, false);
            if (recipe.Limitations is { Length: > 0 } limits) yield return (recipe.Id + " limits", limits, true);
            if (recipe.Action?.Effects is { Length: > 0 } effects) yield return (recipe.Id + " effects", effects, true);
            foreach (var clause in new[] { recipe.Detect, recipe.Verify }.Concat(recipe.Preconditions).OfType<ProbeSpec>().SelectMany(probe => probe.Expect.Clauses))
                if (clause.Detail is { Length: > 0 } detail) yield return (recipe.Id + " finding", detail, true);
        }
        foreach (var kind in RecipeCatalog.All.Select(recipe => recipe.Action).Distinct()) yield return (kind + " plan", Repairs.Plan(kind).Effects, true);
        foreach (var (name, state, startup) in new (string, int, int?)[] { ("running", 4, 2), ("stopped", 1, 2), ("idle", 1, 3), ("disabled", 1, 4), ("starting", 2, 2) })
            yield return ("a service that is " + name, ServiceRecovery.Interpret(RepairKind.PrintSpooler, Service(state, 0), startup).Detail, true);
        foreach (int code in new[] { 2, 5, 193, 1053, 1058, 1059, 1064, 1066, 1068, 1069, 1072, 1075, 1077, 1079, 9999 })
            yield return ("a service that ended with " + code, ServiceRecovery.Interpret(RepairKind.PrintSpooler, Service(1, code), 2).Detail, true);
    }

    // Plain words must not cost a warning.
    private static void Consequences()
    {
        var recipes = WindowsPacks.All().SelectMany(pack => pack.Recipes).ToDictionary(recipe => recipe.Id, StringComparer.Ordinal);
        foreach (var (id, words) in new (string, string[])[]
        {
            ("network.winhttp-proxy-reset", ["can't connect anymore", "can't undo"]),
            ("network.mtu-set", ["can hang", "can't undo"]),
            ("network.wifi-power-saving", ["battery"]),
            ("printing.spool-clear", ["every document", "all printers", "printed again"]),
            ("shell.quick-access-reset", ["pinned again"]),
            ("shell.explorer-restart", ["close"]),
            ("apps.foxit-auto-update-off", ["security updates", "your account"]),
            ("security.fips-policy-enable", ["may stop working"]),
            ("security.tpm-initialize", ["never clears"]),
            ("devices.restart-device", ["Save your work", "screen goes dark"]),
            ("hardware.memory-diagnostic", ["next restart", "can't use the computer"])
        })
        {
            var recipe = recipes[id];
            string all = string.Join(" ", new[] { recipe.Action?.Effects, recipe.Limitations }.Concat(recipe.Detect.Expect.Clauses.Select(clause => clause.Detail)));
            foreach (string word in words) Require(all.Contains(word, StringComparison.Ordinal), id + " still says \"" + word + "\": " + all);
        }
    }

    // The button under the advice opens the check that the advice names. Where there is none, the advice names none.
    private static void Tools()
    {
        string[] none =
        [
            "printing.nothing-prints", "printing.printer-offline", "network.wifi-missing", "network.wired-auth", "network.shares-unreachable", "audio.no-sound",
            "signin.credential-prompts-repeat", "signin.group-policy-not-applying", "signin.domain-trust-broken", "signin.entra-join-broken", "perf.high-cpu", "hardware.memory-suspect",
            "backup.vss-writer-failed", "backup.shadow-storage-full", "apps.file-association-wrong", "apps.default-apps-reset", "apps.foxit-auto-updates", "network.wifi-drops",
            "shell.quick-access-broken", "network.mtu-black-hole", "devices.problem-code", "storage.usb-drive-not-mounting", "store.package-corrupt", "power.battery-drains",
            "shell.taskbar-unresponsive", "security.fips-required", "security.tpm-not-ready", "boot.fast-startup-corruption", "boot.safe-mode-stuck"
        ];
        using var bench = new FakeDesk();
        foreach (var problem in WindowsSymptomCatalog.Build().Symptoms)
        {
            string? tool = WindowsBench.ToolFor(problem, bench.Desk);
            Require(tool is null == none.Contains(problem.Id), problem.Id + (tool is null ? " lost its button." : " got a button for " + tool + "."));
            if (tool is null) continue;
            string title = WorkflowCatalog.Find(tool)?.Title ?? throw new InvalidOperationException(problem.Id + " opens no check: " + tool);
            Require(WindowsProblems.Advice(problem).Contains("the check " + title, StringComparison.OrdinalIgnoreCase), problem.Id + ": the advice names the check that its button opens, " + title + ": " + WindowsProblems.Advice(problem));
        }
    }

    private static ToolResult Service(int state, int code) => new(0, "SERVICE_NAME: Spooler\r\n        STATE              : " + state + "  " + (state switch { 1 => "STOPPED", 2 => "START_PENDING", _ => "RUNNING" }) + "\r\n       WIN32_EXIT_CODE    : " + code + "  (0x" + code.ToString("x") + ")\r\n", "", false);
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }

    [GeneratedRegex(@"fingerprinted|partition fingerprint|coordinator|recipe|workflow|explicit|journal|HRESULT|demand-start|No automatic|No repair selected|Preserve|Verification covers|untested|not evaluated|not proven|authoriz|dispatch|eligib|read-only|reconcil|provider-|bounded|hand-off|deferred|evidence|diagnosed|establish", RegexOptions.IgnoreCase)]
    private static partial Regex CodeWords();
}
