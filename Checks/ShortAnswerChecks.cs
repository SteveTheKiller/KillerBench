using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using KillerBench.Cli;
using KillerBench.Engine;

/// <summary>What programs and agents get from the command line stays small unless they ask for everything.</summary>
internal static class ShortAnswerChecks
{
    internal static async Task RunAsync()
    {
        ServicingLogs();
        Devices("input", 36, 96_000);
        Devices("bluetooth", 20, 96_000);
        Attention();
        ApplicationEventsAnswer();
        AppPackages();
        Tasks();
        RepairCapabilities();
        Ceiling();
        LeftWhole();
        await CatalogsAsync();
        await SavedAsync();
        await SwitchAsync();
        Console.WriteLine("PASS: answers of the command line are short by default, say what they leave out, and are whole with " + ShortAnswer.Switch + ", for changes to this PC and for a saved application list.");
    }

    private static void ServicingLogs()
    {
        string timeline = string.Join(",", Enumerable.Range(1, 9000).Select(line => "{\"lineNumber\":" + line + ",\"text\":\"Fixture servicing line with ordinary content and a component name\"}"));
        string excerpts = string.Join(",", Enumerable.Range(1, 8).Select(line => "{\"source\":\"C:\\\\Fixture\\\\setuperr.log\",\"lineNumber\":" + line + ",\"excerpt\":\"Fixture error " + line + " Result = 0x80072EE7\"}"));
        string log = "{\"timeline\":[" + timeline + "],\"findings\":[{\"ruleId\":\"KB-SETUP-001\",\"title\":\"Windows Setup error entries recorded\",\"nextStep\":\"Review these lines.\",\"occurrences\":52,\"evidence\":[" + excerpts + "]}]}";
        Require(log.Length > 700_000, "The fixture is as large as a real log");
        WorkflowCheck[] checks =
        [
            new("CBS servicing log", CheckState.Information, "The newest portion was inspected.", Evidence: new(0, log, "", false)),
            new("Windows Setup activity log", CheckState.Information, "The newest portion was inspected.", Evidence: new(0, log, "", false)),
            new("Windows Setup error log", CheckState.Attention, "1 finding group was recorded.", Evidence: new(0, log, "", false)),
            new("Newest compressed CBS archive", CheckState.Unknown, "The log could not be inspected.", Evidence: new(5, "", "Access is denied.", false)),
        ];
        var answer = Shorten(["servicing-logs"], checks, 16_000).AsArray();
        Require(answer.Count == 5 && States(answer).SequenceEqual(["Information", "Information", "Attention", "Unknown", "Information"]), "Every log keeps its result and state");
        var evidence = answer[2]!["evidence"]!;
        Require(evidence["output"] is null && evidence["outputCharactersLeftOut"]!.GetValue<int>() == log.Length && evidence["exitCode"]!.GetValue<int>() == 0 &&
            !evidence["truncated"]!.GetValue<bool>(), "Evidence says how much was left out and does not claim that the collection was cut");
        var finding = evidence["findings"]!.AsArray().Single()!;
        Require(finding["title"]!.GetValue<string>() == "Windows Setup error entries recorded" && finding["occurrences"]!.GetValue<int>() == 52 &&
            finding["lines"]!.AsArray().Count == 5 && finding["lines"]![4]!.GetValue<string>().Contains("Fixture error 8", StringComparison.Ordinal),
            "A log that needs a look shows its newest lines");
        Require(answer[3]!["evidence"]!["error"]!.GetValue<string>() == "Access is denied." && answer[3]!["evidence"]!["exitCode"]!.GetValue<int>() == 5, "The reason of a failed log stays");
        Notice(answer[4]!, "evidence");
    }

    private static void Devices(string category, int devices, int bound)
    {
        var evidence = new ToolResult(0, new string('d', 20_000), "", false);
        var checks = Enumerable.Range(1, devices).SelectMany(device => new[]
        {
            new WorkflowCheck("Device: fixture " + device, CheckState.Clear, new string('a', 240), Evidence: evidence),
            new WorkflowCheck("Hardware: fixture " + device, CheckState.Information, new string('b', 240), Evidence: evidence),
            new WorkflowCheck("Driver: fixture " + device, CheckState.Information, new string('c', 240), Evidence: evidence),
        }).ToArray();
        var answer = Shorten(["device-check", category], checks, bound).AsArray();
        Require(answer.Count == ShortAnswer.OtherResults + 1, "A long device list keeps its first results and the note");
        var left = answer[^1]!["leftOut"]!;
        Require(left["results"]!["Clear"]!.GetValue<int>() + left["results"]!["Information"]!.GetValue<int>() == checks.Length - ShortAnswer.OtherResults &&
            left["resultNames"]!.AsArray().Count == checks.Length - ShortAnswer.OtherResults, "The note counts the results that were left out by state and names them");
        Notice(answer[^1]!, "results");
    }

    private static void Attention()
    {
        // The state says Clear, but its evidence was cut off, so nobody knows. It has to stay.
        var checks = Enumerable.Range(1, 200).Select(index => new WorkflowCheck("Fixture " + index, CheckState.Clear, "Fine.", Evidence: new(0, "ok", "", index == 180)))
            .Append(new("Failed service", CheckState.Attention, "It is not running."))
            .Append(new("Repair", CheckState.Repairable, "It can be repaired.")).ToArray();
        var answer = Shorten(["service-check", "--all"], checks, 64_000).AsArray();
        var names = answer.Select(item => item!["name"]!.GetValue<string>()).ToArray();
        Require(names.Contains("Fixture 180") && names.Contains("Failed service") && names.Contains("Repair") && !names.Contains("Fixture 179"),
            "What needs a look is never dropped for what is fine");
        var many = Enumerable.Range(1, 500).Select(index => new WorkflowCheck("Failed " + index, CheckState.Attention, new string('x', 300))).ToArray();
        answer = Shorten(["service-check", "--all"], many, 96_000).AsArray();
        Require(answer.Count == ShortAnswer.AttentionResults + 1 && answer[^1]!["state"]!.GetValue<string>() == "Attention" &&
            answer[^1]!["leftOut"]!["results"]!["Attention"]!.GetValue<int>() == 500 - ShortAnswer.AttentionResults,
            "A note that stands for problems says so in its own state");
        var nested = Shorten(["workflow", "network", "--json"], new { status = "Completed", journalPath = "fixture.json", checks }, 64_000);
        Require(nested["checks"]!.AsArray().Count == ShortAnswer.OtherResults + 3 && nested["leftOut"]!["results"]!["Clear"]!.GetValue<int>() == 199 - ShortAnswer.OtherResults,
            "A workflow's list of checks is cut the same way, with the note next to it");
        Notice(nested, "results");
    }

    private static void ApplicationEventsAnswer()
    {
        var check = new WorkflowCheck("Recent application errors", CheckState.Information, new string('e', 3_300), Evidence: new(0, new string('x', 250_000), "", true));
        var answer = Shorten(["application-events"], check, 8_000);
        Require(answer["effectiveState"]!.GetValue<string>() == "Unknown" && answer["detail"]!.GetValue<string>().Length == 3_300 && answer["evidence"]!["truncated"]!.GetValue<bool>(),
            "One result keeps its text, its state and that its collection was cut");
        Notice(answer, "evidence");
    }

    private static void AppPackages()
    {
        var packages = Enumerable.Range(1, 163).Select(index => new AppPackage("Fixture.Package." + index, "Fixture.Package." + index + "_1.0.0.0_x64__8wekyb3d8bbwe", "Fixture.Package." + index + "_8wekyb3d8bbwe", index == 2, false)
            { Status = index == 3 ? "Modified" : "Ok", Dependencies = ["Fixture.Framework_1.0.0.0_x64__8wekyb3d8bbwe"] }).ToArray();
        var answer = Shorten(["app-packages"], new { scope = "CurrentAccount", complete = true, packages, evidence = new ToolResult(0, new string('p', 50_000), "", false), note = "Inventory only.", requiresElevation = true }, 48_000);
        var rows = answer["packages"]!.AsArray();
        Require(rows.Count == 163 && rows[1]!["framework"]!.GetValue<bool>() && rows[0]!["framework"] is null && rows[2]!["status"]!.GetValue<string>() == "Modified" &&
            rows[0]!["fullName"]!.GetValue<string>().EndsWith("8wekyb3d8bbwe", StringComparison.Ordinal), "Every package stays in the list with its name and status");
        Require(answer["complete"]!.GetValue<bool>() && answer["requiresElevation"]!.GetValue<bool>() && answer["note"]!.GetValue<string>() == "Inventory only.", "The list keeps whether it is complete and why not");
        Notice(answer, "fields");
    }

    private static void Tasks()
    {
        var tasks = Enumerable.Range(1, 208).Select(index => new { identity = new { path = "\\", name = "Task " + index, fullName = "\\Task " + index }, state = "Ready", userId = "fixture", groupId = (string?)null,
            actionCount = 1, actionTypes = new[] { "MSFT_TaskExecAction" }, triggerTypes = new[] { "MSFT_TaskDailyTrigger" }, lastTaskResult = 5, missedRuns = 0, runtimeAvailable = true,
            lastRunLocalTime = "2026-01-01T00:00:00", runtimeError = (string?)null }).ToArray();
        var answer = Shorten(["task-inventory"], new { tasks, complete = true, evidence = new ToolResult(0, new string('t', 80_000), "", false) }, 64_000);
        Require(answer["tasks"]!.AsArray().Count == 208 && answer["tasks"]![7]!["name"]!.GetValue<string>() == "\\Task 8" && answer["tasks"]![7]!["lastTaskResult"]!.GetValue<int>() == 5,
            "Every scheduled task stays in the list with its result");
        Notice(answer, "fields");
    }

    private static void Ceiling()
    {
        // A command that nobody thought of still can't bring megabytes back.
        var rows = Enumerable.Range(1, 20_000).Select(index => new { index, text = new string('r', 100) }).ToArray();
        var answer = Shorten(["a-later-command"], new { rows, complete = true }, ShortAnswer.Ceiling);
        int kept = answer["rows"]!.AsArray().Count;
        Require(kept > 100 && answer["complete"]!.GetValue<bool>() && answer["leftOut"]!["entries"]!["rows"]!.GetValue<int>() == 20_000 - kept, "The note says which list was cut and by how many entries");
        Notice(answer, "entries");
        answer = Shorten(["a-later-command"], new { text = new string('q', 900_000) }, ShortAnswer.Ceiling);
        Require(answer["text"]!.GetValue<string>().Length > 1_000 && answer["leftOut"]!["characters"]!["text"]!.GetValue<int>() > 700_000, "A long text is cut and counted as well");
        Notice(answer, "characters");
        Shorten(["a-later-command"], rows, ShortAnswer.Ceiling);
        // Few entries that are large each.
        var large = Enumerable.Range(1, 9).Select(index => new { index, parts = Enumerable.Range(1, 15).Select(part => new { part, text = new string('l', 400), more = new string('m', 400), rest = new string('n', 400) }).ToArray() }).ToArray();
        Shorten(["a-later-command"], new { large, larger = large, largest = large }, ShortAnswer.Ceiling);
    }

    private static void RepairCapabilities()
    {
        // A workflow's answer names the test status of its repairs. The test scenarios behind it are the validation plan's.
        var nativeCapabilities = WindowsRepairCapabilities.All.Take(9).ToArray();
        var answer = Shorten(["workflow", "network", "--json"], new { status = "Completed", nativeCapabilities }, 8_000);
        var first = answer["nativeCapabilities"]![0]!;
        Require(answer["nativeCapabilities"]!.AsArray().Count == 9 && first["id"]!.GetValue<string>() == nativeCapabilities[0].Id && first["label"]!.GetValue<string>() == nativeCapabilities[0].Label &&
            first["scenarios"]!.GetValue<int>() > 0, "Every repair keeps its label and the number of its test scenarios");
        Notice(answer, "fields");
        string symptom = JsonSerializer.Serialize(new { SymptomId = "fixture", NativeCapabilities = nativeCapabilities }, RecipePackJson.Options);
        Require(Encoding.UTF8.GetByteCount(ShortAnswer.Shorten(["symptom", "run", "fixture", "--json"], symptom)) < 8_000, "The same goes for a symptom, whose fields are written in capitals");
    }

    private static void LeftWhole()
    {
        string text = JsonSerializer.Serialize(new WorkflowCheck("Fixture", CheckState.Attention, "Detail", Evidence: new(1, new string('z', 900_000), "Failed", false)), Capture.JsonOptions);
        foreach (string[] arguments in new[]
        {
            new[] { "msi-repair", "{11111111-2222-3333-4444-555555555555}", "--execute" }, ["workflow", "network", "--auto-repair", "--json"], ["symptom", "run", "fixture", "--repair", "--json"],
            ["dns-cache-recover"], ["privacy-setting-undo", "fixture"], ["knowledge-activate", "fixture"], ["installed-apps"], ["installed-apps", "--current-user"], ["capabilities"],
        })
            Require(ReferenceEquals(ShortAnswer.Shorten(arguments, text), text), "Left whole: " + string.Join(' ', arguments));
        foreach (string plain in new[] { "", "Current settings", "{ not JSON", "[brackets] in a sentence", "12", "{\"complete\":true}" })
            Require(ReferenceEquals(ShortAnswer.Shorten(["servicing-logs"], plain), plain), "Anything that has nothing to cut is printed as it is");
        string line = JsonSerializer.Serialize(new { report = new ToolResult(0, new string('l', 5_000), "", false) });
        Require(!ShortAnswer.Shorten(["investigate-batch", "fixture"], line).Contains('\n'), "One answer per line stays one line");
        // A repair preview keeps every field it had.
        string preview = JsonSerializer.Serialize(new { previewOnly = true, plan = new { steps = new[] { "one", "two" }, effects = "Restarts a service." } }, Capture.JsonOptions);
        Require(ReferenceEquals(ShortAnswer.Shorten(["bits-retry", "fixture"], preview), preview), "A preview is printed as it is");
    }

    private static async Task CatalogsAsync()
    {
        var recipes = JsonNode.Parse((await InvokeAsync("recipes")).Output)!.AsArray();
        Bound("recipes", recipes, 64_000);
        Require(recipes.Count == RecipeCatalog.All.Count + 1 && recipes[0]!["id"]!.GetValue<string>() == RecipeCatalog.All[0].Id && recipes[0]!["title"] is not null && recipes[0]!["area"] is not null &&
            recipes[0]!["label"]!.GetValue<string>().Length > 0 && recipes[0]!["nativeCapability"] is null, "The recipe list names every recipe with its label");
        Notice(recipes[^1]!, "fields");
        foreach (var workflow in WorkflowCatalog.All)
        {
            string output = (await InvokeAsync("recipes", workflow.Key)).Output;
            Require(Encoding.UTF8.GetByteCount(output) < 96_000, "recipes " + workflow.Key + " is short");
            var list = JsonNode.Parse(output)!.AsArray();
            Require(list.Count == 0 || list[0]!["effects"]!.GetValue<string>().Length > 0, "The recipes of one workflow say what they do");
        }
        var plan = JsonNode.Parse((await InvokeAsync("validation-plan")).Output)!;
        Bound("validation-plan", plan, 64_000);
        Require(plan["schemaVersion"]!.GetValue<int>() == 2 && plan["limitations"] is not null && plan["recipes"]!.AsArray().Count == WindowsRepairCapabilities.All.Count &&
            plan["recipes"]![0]!["scenarios"]!.GetValue<int>() > 0 && plan["recipes"]![0]!["status"] is not null, "The validation plan names every recipe and counts its scenarios");
        Notice(plan, "fields");
        string one = (await InvokeAsync("validation-plan", "--recipe", WindowsRepairCapabilities.All[0].Id)).Output;
        Require(one == (await InvokeAsync("validation-plan", "--recipe", WindowsRepairCapabilities.All[0].Id, ShortAnswer.Switch)).Output && one.Contains("expectedOutcome", StringComparison.Ordinal),
            "The plan of one recipe is given in full");
    }

    private static async Task SavedAsync()
    {
        // A short answer that someone saved must not pass for the whole run later.
        string path = Path.Combine(Path.GetTempPath(), "KillerBench-short-answer-" + Guid.NewGuid().ToString("N") + ".json");
        var run = new { kind = "Network", machine = "Fixture", startedUtc = DateTimeOffset.UnixEpoch, status = "Completed", journalPath = "fixture.json", repairs = Array.Empty<object>(),
            checks = new[] { new WorkflowCheck("Fixture", CheckState.Attention, "Detail", Evidence: new(0, new string('w', 5_000), "", false)) } };
        string whole = JsonSerializer.Serialize(run, Capture.JsonOptions), brief = ShortAnswer.Shorten(["workflow", "network", "--json"], whole);
        try
        {
            File.WriteAllText(path, whole);
            Require((await WorkflowJournalReview.ReadAsync(path)).CheckCount == 1, "A whole saved answer is read");
            string review = (await InvokeAsync("workflow-journal", path)).Output;
            foreach (string cut in new[] { brief, "{\"record\":" + brief + "}", review })
            {
                File.WriteAllText(path, cut);
                try { await WorkflowJournalReview.ReadAsync(path); throw new Exception("FAIL: A short answer was read as a whole run"); }
                catch (InvalidDataException refused) { Require(refused.Message.Contains(ShortAnswer.Switch, StringComparison.Ordinal), "A refused short answer says how to save the whole one: " + refused.Message); }
            }
        }
        finally { File.Delete(path); }
    }

    private static async Task SwitchAsync()
    {
        foreach (string[] arguments in new[] { new[] { "recipes" }, ["validation-plan"] })
        {
            var brief = await InvokeAsync(arguments);
            var whole = await InvokeAsync([.. arguments, ShortAnswer.Switch]);
            Require(brief.Exit == whole.Exit && whole.Output.Length > 10 * brief.Output.Length && whole.Output.Contains("requiredArtifacts", StringComparison.Ordinal) &&
                !whole.Output.Contains("leftOut", StringComparison.Ordinal), arguments[0] + " gives everything with the switch and ends the same");
        }
        var bad = await InvokeAsync("recipes", ShortAnswer.Switch, ShortAnswer.Switch);
        Require(bad.Exit == 2 && bad.Output.Length == 0, "The switch counts once");
        var capabilities = JsonNode.Parse((await InvokeAsync("capabilities")).Output)!;
        Require(capabilities["fullAnswerSwitch"]!.GetValue<string>() == ShortAnswer.Switch && capabilities["schemaVersion"]!.GetValue<int>() == 1, "A program can find out that the switch is there");
        Require((await InvokeAsync("help")).Output.Contains(ShortAnswer.Switch, StringComparison.Ordinal), "The help names the switch");
    }

    private static JsonNode Shorten<T>(string[] arguments, T answer, int bound)
    {
        string text = JsonSerializer.Serialize(answer, Capture.JsonOptions);
        string brief = ShortAnswer.Shorten(arguments, text);
        int size = Encoding.UTF8.GetByteCount(brief);
        Require(size <= bound, string.Join(' ', arguments) + " takes " + size + " bytes of at most " + bound);
        return JsonNode.Parse(brief)!;
    }

    private static void Bound(string command, JsonNode answer, int bound)
    {
        int size = Encoding.UTF8.GetByteCount(answer.ToJsonString(Capture.JsonOptions));
        Require(size <= bound, command + " takes " + size + " bytes of at most " + bound);
    }

    private static void Notice(JsonNode node, string part)
    {
        var left = node["leftOut"];
        Require(left?["note"]?.GetValue<string>().Contains(ShortAnswer.Switch, StringComparison.Ordinal) == true && left[part] is not null, "A short answer says what is missing (" + part + ") and how to get it");
    }

    private static IEnumerable<string> States(JsonArray answer) => answer.Select(item => item!["state"]!.GetValue<string>());

    private static async Task<(int Exit, string Output)> InvokeAsync(params string[] arguments)
    {
        var savedOutput = Console.Out; var savedError = Console.Error;
        using var output = new StringWriter(); using var error = new StringWriter();
        try
        {
            Console.SetOut(output); Console.SetError(error);
            var before = Console.Out;
            int exit = await CommandEngine.RunAsync(arguments);
            if (!ReferenceEquals(before, Console.Out)) throw new Exception("The command line left its own writer behind.");
            return (exit, output.ToString());
        }
        finally { Console.SetOut(savedOutput); Console.SetError(savedError); }
    }

    private static void Require(bool condition, string what) { if (!condition) throw new Exception("FAIL: " + what); }
}
