using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace KillerBench.Cli;

/// <summary>
/// Shortens the JSON that commands print. Raw evidence can run to megabytes, which is more than a script or an agent can use,
/// so it is only printed with the switch. A short answer always has a "leftOut" note that says what is missing.
/// </summary>
public static class ShortAnswer
{
    /// <summary>Asks a command for everything.</summary>
    public const string Switch = "--full";
    /// <summary>No short answer is longer than this many characters, whatever a command prints.</summary>
    public const int Ceiling = 128 * 1024;
    /// <summary>How many results that need a look a list keeps.</summary>
    public const int AttentionResults = 60;
    /// <summary>How many of the other results a list keeps.</summary>
    public const int OtherResults = 40;

    private const int WholeOutput = 200, ErrorLength = 500, DetailLength = 4_000, LineLength = 300, FindingLines = 5, Findings = 5, NamedResults = 200;
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true }, OneLine = new();

    /// <summary>
    /// Commands whose answer is never cut. A run that changes this PC can't be repeated just to read the rest, and a saved
    /// application list is what installed-apps-compare reads.
    /// </summary>
    internal static bool IsWhole(IReadOnlyList<string> arguments) => arguments.Count == 0 ||
        arguments.Any(argument => argument is "--execute" or "--auto-repair" or "--repair") ||
        arguments[0].EndsWith("-recover", StringComparison.Ordinal) || arguments[0].EndsWith("-undo", StringComparison.Ordinal) ||
        arguments[0] is "installed-apps" or "capabilities" or "knowledge-activate" or "knowledge-update" or "validate-native";

    public static string Shorten(IReadOnlyList<string> arguments, string text)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(text);
        if (IsWhole(arguments) || text.AsSpan().TrimStart() is not ['{' or '[', ..]) return text;
        try
        {
            if (JsonNode.Parse(text) is not { } answer) return text;
            var options = text.AsSpan().TrimEnd().Contains('\n') ? Indented : OneLine;
            var left = new LeftOut();
            KeepFields(arguments, answer, left);
            // The plan of one recipe is what a tester asks for by name, so its scenarios stay.
            Visit(answer, left, arguments[0] == "validation-plan" && arguments.Contains("--recipe"));
            CutToCeiling(answer, left, options);
            if (left.IsEmpty) return text;
            AddNote(answer, left, arguments);
            return answer.ToJsonString(options);
        }
        // Text that only looks like JSON, or that holds a name twice, is printed as it is.
        catch (Exception error) when (error is JsonException or ArgumentException or InvalidOperationException) { return text; }
    }

    /// <summary>Long lists of definitions and registrations keep every entry, with the fields that tell them apart.</summary>
    private static void KeepFields(IReadOnlyList<string> arguments, JsonNode answer, LeftOut left)
    {
        switch (arguments[0])
        {
            case "recipes" when answer is JsonArray recipes:
                Each(recipes, recipe =>
                {
                    var kept = Pick(recipe, "id", "title", "area", "action", "diagnosticOnly");
                    if (arguments.Count > 1) kept["effects"] = recipe["effects"]?.DeepClone();
                    if (recipe["nativeCapability"]?["label"] is { } label) kept["label"] = label.DeepClone();
                    return kept;
                });
                break;
            case "app-packages" when answer["packages"] is JsonArray packages:
                Each(packages, package =>
                {
                    var kept = Pick(package, "name", "fullName", "status");
                    foreach (string flag in new[] { "framework", "nonRemovable", "developmentMode" })
                        if (package[flag] is JsonValue value && value.TryGetValue(out bool set) && set) kept[flag] = true;
                    return kept;
                });
                break;
            case "task-inventory" or "task-check" when answer["tasks"] is JsonArray tasks:
                Each(tasks, task =>
                {
                    var kept = new JsonObject { ["name"] = task["identity"]?["fullName"]?.DeepClone() };
                    foreach (string field in new[] { "state", "lastTaskResult", "lastRunLocalTime", "missedRuns", "runtimeError" })
                        if (task[field] is { } value) kept[field] = value.DeepClone();
                    return kept;
                });
                break;
        }

        void Each(JsonArray list, Func<JsonObject, JsonObject> keep)
        {
            for (int index = 0; index < list.Count; index++)
            {
                if (list[index] is not JsonObject entry) continue;
                var kept = keep(entry);
                foreach (var field in entry)
                    if (field.Value is not null && !JsonNode.DeepEquals(field.Value, kept[field.Key]) && !left.Fields.Contains(field.Key)) left.Fields.Add(field.Key);
                list[index] = kept;
            }
        }

        static JsonObject Pick(JsonObject entry, params string[] names)
        {
            var kept = new JsonObject();
            foreach (string name in names) if (entry.ContainsKey(name)) kept[name] = entry[name]?.DeepClone();
            return kept;
        }
    }

    private static void Visit(JsonNode? node, LeftOut left, bool keepScenarios)
    {
        if (node is JsonArray list)
        {
            foreach (var item in list) Visit(item, left, keepScenarios);
            if (IsResultList(list)) CutResults(list, left);
        }
        else if (node is JsonObject item)
        {
            if (!keepScenarios) CountScenarios(item, left);
            bool result = IsResult(item);
            foreach (string name in item.Select(field => field.Key).ToArray())
            {
                if (item[name] is JsonObject evidence && IsEvidence(evidence)) CutEvidence(evidence, result && NeedsLook(item), left);
                else if (result && name.Equals("detail", StringComparison.OrdinalIgnoreCase) && Text(item[name]) is { Length: > DetailLength } detail)
                    item[name] = Cut(detail, DetailLength, name, left);
                else Visit(item[name], left, keepScenarios);
            }
        }
    }

    /// <summary>A repair's test status names every implementation and scenario behind it. A short answer counts them.</summary>
    private static void CountScenarios(JsonObject item, LeftOut left)
    {
        if (Key(item, "label") is null || Key(item, "implementations") is not { } name || item[name] is not JsonArray implementations) return;
        int scenarios = implementations.OfType<JsonObject>().Sum(implementation => Key(implementation, "scenarios") is { } key && implementation[key] is JsonArray list ? list.Count : 0);
        item[name] = implementations.Count;
        item[char.IsUpper(name[0]) ? "Scenarios" : "scenarios"] = scenarios;
        if (!left.Fields.Contains(name)) left.Fields.Add(name);
    }

    private static void CutEvidence(JsonObject evidence, bool needsLook, LeftOut left)
    {
        string outputName = Key(evidence, "output")!, errorName = Key(evidence, "error")!;
        if (Text(evidence[errorName]) is { Length: > ErrorLength } error) evidence[errorName] = Cut(error, ErrorLength, errorName, left);
        if (Text(evidence[outputName]) is not { Length: > WholeOutput } output) return;
        evidence.Remove(outputName);
        evidence["outputCharactersLeftOut"] = output.Length;
        left.EvidenceCount++;
        left.EvidenceCharacters += output.Length;
        if (needsLook && LogFindings(output) is { Count: > 0 } findings) evidence["findings"] = findings;
    }

    /// <summary>What an analyzed log recorded, with its newest lines. The result itself only counts them.</summary>
    private static JsonArray LogFindings(string output)
    {
        var found = new JsonArray();
        try
        {
            if (!output.AsSpan().TrimStart().StartsWith("{") || JsonNode.Parse(output) is not JsonObject report || report["findings"] is not JsonArray findings) return found;
            foreach (var finding in findings.OfType<JsonObject>().Where(finding => finding["evidence"] is JsonArray).Take(Findings))
                found.Add(new JsonObject
                {
                    ["title"] = finding["title"]?.DeepClone(), ["occurrences"] = finding["occurrences"]?.DeepClone(), ["nextStep"] = finding["nextStep"]?.DeepClone(),
                    ["lines"] = new JsonArray([.. finding["evidence"]!.AsArray().TakeLast(FindingLines).Select(line => Text(line?["excerpt"])).OfType<string>()
                        .Select(line => (JsonNode)(line.Length > LineLength ? line[..LineLength] : line))]),
                });
        }
        catch (Exception error) when (error is JsonException or ArgumentException or InvalidOperationException) { }
        return found;
    }

    private static void CutResults(JsonArray list, LeftOut left)
    {
        int attention = 0, others = 0;
        var kept = new List<JsonNode?>();
        foreach (var item in list.Cast<JsonObject>())
        {
            bool needsLook = NeedsLook(item);
            if (needsLook ? ++attention <= AttentionResults : ++others <= OtherResults) { kept.Add(item); continue; }
            string state = State(item);
            left.Results[state] = left.Results.GetValueOrDefault(state) + 1;
            left.NeedsLook |= needsLook;
            if (left.ResultNames.Count < NamedResults && Text(item[Key(item, "name")!]) is { } name) left.ResultNames.Add(name.Length > 80 ? name[..80] : name);
        }
        if (kept.Count == list.Count) return;
        list.Clear();
        foreach (var item in kept) list.Add(item);
    }

    /// <summary>The limit for everything the rules above don't know: the largest lists lose their last entries, then the longest texts their end.</summary>
    private static void CutToCeiling(JsonNode answer, LeftOut left, JsonSerializerOptions options)
    {
        const int target = Ceiling * 9 / 10;
        int fewestEntries = 20, shortestText = 500;
        for (int round = 0; round < 500; round++)
        {
            int length = answer.ToJsonString(options).Length;
            if (length <= target) return;
            // Indentation depends on where a part sits, so parts are measured without it.
            int whole = answer.ToJsonString(OneLine).Length, over = Math.Max(1, whole - (int)((long)whole * target / length));
            (JsonNode Node, string Name, int Size)? largest = null;
            Find(answer, "answer");
            if (largest is not { } cut)
            {
                if (fewestEntries == 1) return;
                (fewestEntries, shortestText) = (1, 100);
                continue;
            }
            if (cut.Node is JsonArray list)
            {
                int keep = Math.Clamp((int)((long)list.Count * Math.Max(0, cut.Size - over) / cut.Size), fewestEntries, list.Count - 1);
                left.Entries[cut.Name] = left.Entries.GetValueOrDefault(cut.Name) + list.Count - keep;
                list.RemoveRange(keep, list.Count - keep);
            }
            else
            {
                string text = Text(cut.Node)!;
                cut.Node.ReplaceWith(Cut(text, Math.Clamp(text.Length - over, shortestText, text.Length - 1), cut.Name, left));
            }

            void Find(JsonNode? node, string name)
            {
                if (node is JsonArray entries)
                {
                    if (entries.Count > fewestEntries && !IsResultList(entries)) Consider(node, name);
                    foreach (var entry in entries) Find(entry, name);
                }
                else if (node is JsonObject item) foreach (var field in item) Find(field.Value, field.Key);
                else if (Text(node) is { } text && text.Length > shortestText) Consider(node!, name);
            }

            void Consider(JsonNode node, string name)
            {
                int size = node.ToJsonString(OneLine).Length;
                if (largest is null || size > largest.Value.Size) largest = (node, name, size);
            }
        }
    }

    private static void AddNote(JsonNode answer, LeftOut left, IReadOnlyList<string> arguments)
    {
        var parts = new List<string>();
        var node = new JsonObject { ["note"] = "" };
        if (left.EvidenceCount > 0)
        {
            parts.Add("raw evidence (" + Number(left.EvidenceCharacters) + " characters)");
            node["evidence"] = new JsonObject { ["results"] = left.EvidenceCount, ["characters"] = left.EvidenceCharacters };
        }
        if (left.Results.Count > 0)
        {
            parts.Add(Number(left.Results.Values.Sum()) + " results (" + string.Join(", ", left.Results.Select(state => Number(state.Value) + " " + state.Key)) + ")");
            node["results"] = Counts(left.Results);
            node["resultNames"] = new JsonArray([.. left.ResultNames.Select(name => (JsonNode)name)]);
        }
        if (left.Fields.Count > 0)
        {
            parts.Add("some fields of each entry");
            node["fields"] = new JsonArray([.. left.Fields.Select(name => (JsonNode)name)]);
        }
        if (left.Entries.Count > 0)
        {
            parts.Add(string.Join(", ", left.Entries.Select(list => Number(list.Value) + " entries of " + list.Key)));
            node["entries"] = Counts(left.Entries);
        }
        if (left.Characters.Count > 0)
        {
            parts.Add("the end of long texts");
            node["characters"] = Counts(left.Characters);
        }
        // A capture can't be saved twice under one name, and a saved run doesn't have to be repeated.
        string how = arguments[0] == "scan" ? "Open the saved capture with open FILE --json " + Switch + " to get everything."
            : (answer as JsonObject)?["journalPath"] is not null ? "Add " + Switch + " to the same command to get everything, or read the saved run with workflow-journal FILE " + Switch + "."
            : "Add " + Switch + " to the same command to get everything.";
        string note = "This is the short answer. Left out: " + string.Join("; ", parts) + ". " + how;
        node["note"] = note;
        if (answer is JsonObject item) { item["leftOut"] = node; return; }
        var list = answer.AsArray();
        // A list stays a list, so its note is one more entry, in the shape of the others.
        string state = left.NeedsLook ? nameof(CheckState.Attention) : nameof(CheckState.Information);
        list.Add(IsResultList(list)
            ? new JsonObject { ["name"] = "Short answer", ["state"] = state, ["detail"] = note, ["repair"] = null, ["evidence"] = null, ["effectiveState"] = state, ["leftOut"] = node }
            : new JsonObject { ["id"] = "short-answer", ["title"] = "Short answer", ["leftOut"] = node });
    }

    private static JsonObject Counts(Dictionary<string, int> counts)
    {
        var node = new JsonObject();
        foreach (var count in counts) node[count.Key] = count.Value;
        return node;
    }

    private static string Cut(string text, int length, string name, LeftOut left)
    {
        if (char.IsHighSurrogate(text[length - 1])) length--;
        left.Characters[name] = left.Characters.GetValueOrDefault(name) + text.Length - length;
        return text[..length];
    }

    private static bool IsResultList(JsonArray list) => list.Count > 0 && list.All(item => item is JsonObject result && IsResult(result));
    private static bool IsResult(JsonObject item) => Key(item, "name") is not null && Key(item, "detail") is not null && Key(item, "state") is not null && Key(item, "effectiveState") is not null;
    private static bool IsEvidence(JsonObject item) => Key(item, "exitCode") is not null && Key(item, "output") is not null && Key(item, "error") is not null && Key(item, "truncated") is not null;
    // The effective state is Unknown when the evidence of a good result was cut off or failed.
    private static string State(JsonObject item) => Text(item[Key(item, "effectiveState")!]) ?? nameof(CheckState.Unknown);
    private static bool NeedsLook(JsonObject item) => State(item) is not (nameof(CheckState.Clear) or nameof(CheckState.Information));
    private static string? Key(JsonObject item, string name) => item.ContainsKey(name) ? name : item.Select(field => field.Key).FirstOrDefault(key => key.Equals(name, StringComparison.OrdinalIgnoreCase));
    private static string? Text(JsonNode? node) => node is JsonValue value && value.TryGetValue(out string? text) ? text : null;
    private static string Number(int value) => value.ToString("N0", CultureInfo.InvariantCulture);

    private sealed class LeftOut
    {
        public int EvidenceCount, EvidenceCharacters;
        public bool NeedsLook;
        public Dictionary<string, int> Results { get; } = [];
        public List<string> ResultNames { get; } = [];
        public List<string> Fields { get; } = [];
        public Dictionary<string, int> Entries { get; } = [];
        public Dictionary<string, int> Characters { get; } = [];
        public bool IsEmpty => EvidenceCount == 0 && Results.Count == 0 && Fields.Count == 0 && Entries.Count == 0 && Characters.Count == 0;
    }
}

/// <summary>Every command prints its JSON with one WriteLine, so that is where a short answer is made. Everything else passes through.</summary>
internal sealed class ShortAnswerWriter(TextWriter output, IReadOnlyList<string> arguments) : TextWriter(CultureInfo.InvariantCulture)
{
    public override Encoding Encoding => output.Encoding;
    public override void Write(char value) => output.Write(value);
    public override void Write(string? value) => output.Write(value);
    public override void Write(char[] buffer, int index, int count) => output.Write(buffer, index, count);
    public override void WriteLine() => output.WriteLine();
    public override void WriteLine(string? value) => output.WriteLine(value is null ? null : ShortAnswer.Shorten(arguments, value));
    public override void Flush() => output.Flush();
}
