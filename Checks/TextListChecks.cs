using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Symptoms;
using KillerBench.Engine.Core.Texts;
using KillerBench.Engine.Linux;

/// <summary>
/// The engines' sentences and their translations in Texts. en-US.json has every English sentence behind its key and is only for people who translate.
/// The other files hold the same keys and are built into the windows. A sentence that is new or was changed shows here as missing, and an old one as left over.
/// With KILLERBENCH_WRITE_TEXTS=1 the English lists are written again. With KILLERBENCH_TEXT_NOTES set to a folder, a list with notes for translators goes there.
/// With KILLERBENCH_TAKE_TEXTS set to a folder, what the translators wrote in its folders, one for each language, goes into the languages' files.
/// </summary>
internal static partial class TextListChecks
{
    /// <param name="Note">Where a sentence comes from, and what goes into its places.</param>
    private sealed record Text(string English, string? One, string Note)
    {
        /// <summary>The places that take a number.</summary>
        public IReadOnlyList<int> Numbers { get; init; } = [];
        public string Key => PhraseBook.Key(English);
    }

    private static readonly JsonSerializerOptions Readable = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, NewLine = "\n" };

    internal static void Run()
    {
        FindsEverySentence();
        string root = Path.Combine(FindRoot(), "Texts");
        if (Environment.GetEnvironmentVariable("KILLERBENCH_TAKE_TEXTS") is { Length: > 0 } from)
        {
            TakeStrings(from, Path.Combine(FindRoot(), "Strings"));
            TakeSystem(from);
        }
        var problems = new List<string>();
        var known = new Dictionary<string, Text>(StringComparer.Ordinal);
        Text[] core = [];
        foreach (var (part, texts) in new[] { ("Core", Core()), ("Linux", Linux()), ("Windows", Windows()) })
        {
            // Every window has the first part and one of the others, so what stands in the first one isn't needed again.
            var own = texts.Where(text => Phrase.HasWords(text.English)).DistinctBy(text => text.English).ExceptBy(core.Select(text => text.English), text => text.English).ToArray();
            if (core.Length == 0) core = own;
            foreach (var text in own)
            {
                if (!known.TryAdd(text.Key, text) && known[text.Key].English != text.English) problems.Add("Two sentences have the key " + text.Key + ": \"" + known[text.Key].English + "\" and \"" + text.English + "\"");
                // What is odd in English gets odd in every language, so it is put right before anybody translates it.
                if (CodeWord().Match(WindowsName().Replace(text.English, "")) is { Success: true } word) problems.Add("\"" + word.Value + "\" is a word of the code: " + text.English);
                if (OddEnglish().IsMatch(text.English)) problems.Add("Not written right: " + text.English);
            }
            Compare(Path.Combine(root, part), own, problems);
        }
        CompareSystem(problems);
        if (problems.Count > 0) throw new InvalidOperationException(problems.Count + " things are wrong with the engines' sentences:" + Environment.NewLine + string.Join(Environment.NewLine, problems.OrderBy(problem => problem.Contains(" doesn't have ", StringComparison.Ordinal)).Take(60)));
        Console.WriteLine("PASS: " + known.Count + " sentences of the engines have a key of their own, and every translation has all of them with the right places and plurals.");
    }

    // A value right behind a colon, two things that "is" something, a sentence that begins with a command's name and never ends, and words that nobody puts like this in English.
    [System.Text.RegularExpressions.GeneratedRegex(@"[a-z]:\{|\{\d\} and \{\d\} is |^[a-z]+ wouldn't .*[^.:]$(?<!: \{\d\})|\b[Ll]ooks? (?:whether|which|how|what|where|when)\b|\bin the network\b(?! settings)")]
    private static partial System.Text.RegularExpressions.Regex OddEnglish();

    [System.Text.RegularExpressions.GeneratedRegex(@"\bprobe\b|primitive|\bthrew\b|validation|allowed pattern|control characters|\brecipe|explicit|No automatic|No repair selected|workflow|dispatch|eligib|coordinator|evidence|diagnostic", System.Text.RegularExpressions.RegexOptions.IgnoreCase)]
    private static partial System.Text.RegularExpressions.Regex CodeWord();

    // What Windows itself calls a service, a program or a setting, and what a person types who is looking for it.
    [System.Text.RegularExpressions.GeneratedRegex("Diagnostic Policy Service|Memory Diagnostic|MemoryDiagnostics-Results|App diagnostics", System.Text.RegularExpressions.RegexOptions.IgnoreCase)]
    private static partial System.Text.RegularExpressions.Regex WindowsName();

    /// <summary>What a translation needs besides sentences: how a list, a decimal number and two sentences are put together.</summary>
    private static IEnumerable<Text> Core() =>
    [
        new("1.5", null, "How a decimal number is written, always three characters"),
        new("{0}, {1}", null, "Two things in a list, with what stands between them"),
        new("{0} {1}", null, "Two sentences, one after the other, with what stands between them"),
        new(Wording.NoWayBack, null, "Alone or as the last sentence of what a repair or a removal does"),
        .. Enum.GetValues<CheckStatus>().Select(status => Fixed(ScanText.Name(status), "One or two words for how a check ended, in front of the check's name" + (status == CheckStatus.NotPresent ?". This computer doesn't have what the check looks at, such as a battery" : ""))),
        .. Read(typeof(Phrase).Assembly)
    ];

    private static IEnumerable<Text> Linux()
    {
        foreach (string area in LinuxChecks.Areas)
        {
            yield return Fixed(area, "Name of a part of the computer, a heading in a saved report");
            yield return Fixed(LinuxChecks.AboutArea(area), "What a part of the computer is about, under its name");
        }
        foreach (var check in LinuxChecks.All)
        {
            yield return Fixed(check.Title, "Name of the check " + check.Id);
            yield return Fixed(check.About, "What this check does");
            foreach (var look in check.Looks)
            {
                yield return Fixed(look.Name, "A thing that the check \"" + check.Title + "\" looks at");
                if (look.About.Length > 0) yield return Fixed(look.About, "About \"" + look.Name + "\"");
            }
        }
        foreach (var problem in LinuxSymptoms.Catalog.Symptoms)
        {
            yield return Fixed(problem.Title, "Name of a problem that a person has");
            yield return Fixed(problem.Description, "About \"" + problem.Title + "\"");
            if (problem.Guidance.Length > 0) yield return Fixed(problem.Guidance, "What else to try for \"" + problem.Title + "\"");
            yield return Fixed(SymptomCatalog.SearchWords(problem), "What a person types into the search for \"" + problem.Title + "\". Not a translation word by word: what people really type in your language, 4 to 9 of them, lower case, with a comma and a space between them");
        }
        foreach (var repair in LinuxRepairs.All)
        {
            yield return Fixed(repair.Title, "Name of the repair " + repair.Id + ", on a button and as a heading");
            yield return Fixed(repair.Effects, "What the repair \"" + repair.Title + "\" does and what can go wrong");
            yield return Fixed(repair.Scope, "What is proven after the repair \"" + repair.Title + "\". It stands in the middle of a sentence");
        }
        foreach (var text in Read(typeof(LinuxChecks).Assembly)) yield return text;
    }

    /// <summary>The pages of checks, problems and repairs, what is answered on them, and how things ended. What the 101 checks answer isn't here and stays English.</summary>
    private static IEnumerable<Text> Windows()
    {
        // A text that has values is a phrase, and those are read from the code below.
        return All().Where(text => !Phrase.From(text.English).Varies).Select(text => Fixed(text.English, text.Note))
            .Concat(Read(typeof(ServiceRecovery).Assembly)).Concat(Read(typeof(WindowsBench).Assembly)).Concat(Read(typeof(KillerBench.Shell.MainWindow).Assembly));

        static IEnumerable<(string English, string Note)> All()
        {
            foreach (var tool in WindowsBench.List.Areas.SelectMany(area => area.Tools))
            {
                string name = tool.Title;
                yield return (tool.About, "What \"" + name + "\" does");
                foreach (var look in tool.Looks)
                {
                    // The names of the privacy settings are in the window's own texts.
                    if (KillerBench.Controls.PrivacyTextConverter.NameOf(look.Name) is null) yield return (look.Name, "A thing that the check \"" + name + "\" looks at");
                    yield return (look.About, "About \"" + look.Name + "\"");
                }
                foreach (var change in tool.Changes)
                {
                    yield return (change.Name, "A thing that can be changed in \"" + name + "\"");
                    yield return (change.About, "About \"" + change.Name + "\"");
                }
            }
            yield return ("Windows volume", "A choice in a list of drives: the drive that Windows is on. The others are called C:, D: and so on");
            yield return (Investigation.UnknownFormat, "The kind of an opened log file when KillerBench doesn't know it");
            yield return (Investigation.Limitation, "Under what was found in an opened log file. \"Findings\" are the entries that KillerBench points out");
            var desk = RecipeDesk.ForThisComputer();
            foreach (var problem in desk.Problems.Symptoms)
            {
                yield return (problem.Title, "Name of a problem that a person has");
                yield return (problem.Description, "About \"" + problem.Title + "\"");
                yield return (WindowsProblems.Advice(problem), "What else to try for \"" + problem.Title + "\"");
                yield return (SymptomCatalog.SearchWords(problem), "What a person types into the search for \"" + problem.Title + "\". Not a translation word by word: what people really type in your language, 4 to 9 of them, lower case, with a comma and a space between them");
            }
            var pages = desk.Problems.Symptoms.SelectMany(problem => WindowsProblems.Steps(problem, desk)).Select(step => step.Id).Concat(WindowsRepairs.All).ToHashSet(StringComparer.Ordinal);
            foreach (var recipe in WindowsPacks.All().SelectMany(pack => pack.Recipes))
            {
                // History names every repair that was cut off, also one that only the command line has.
                yield return (recipe.Title, "Name of the " + (recipe.DiagnosticOnly ? "check " : "repair ") + recipe.Id + ", as a heading and on buttons");
                if (!pages.Contains(recipe.Id)) continue;
                yield return (WindowsProblems.About(recipe), "What \"" + recipe.Title + "\" looks at");
                yield return (recipe.Limitations, "What \"" + recipe.Title + "\" can't do or tell");
                yield return (recipe.Action?.Effects ?? "", "What the repair \"" + recipe.Title + "\" does and what can go wrong");
                if (recipe.Action is not null) yield return (recipe.VerificationScope, "What is proven after the repair \"" + recipe.Title + "\". It stands in the middle of a sentence");
                foreach (var probe in recipe.Preconditions.Append(recipe.Detect).Append(recipe.Verify).Append(recipe.RestartVerify).OfType<KillerBench.Engine.Core.Recipes.ProbeSpec>())
                    foreach (var clause in probe.Expect.Clauses) yield return (clause.Detail ?? "", "What \"" + recipe.Title + "\" found");
            }
            foreach (var kind in Enum.GetValues<RepairKind>())
            {
                var plan = Repairs.Plan(kind);
                yield return (Repairs.ServiceName(kind) ?? "", "Name of a Windows service, as Windows shows it in your language");
                yield return (plan.Title, "Name of the repair " + kind + ", as a heading and on buttons");
                foreach (string piece in RepairEffects.Pieces(kind)) yield return (piece, "From what the repair \"" + plan.Title + "\" does and what can go wrong. The whole text: " + plan.Effects);
                if (Repairs.InShort(kind) is not { } brief) continue;
                yield return (brief.Title, "Name of the repair " + kind + ", in a list of what can be fixed");
                yield return (brief.About, "What \"" + brief.Title + "\" is good for");
            }
            foreach (var area in CommonDiagnosticCatalog.All.Concat(CommonDiagnosticCatalog.SummaryAreas)) yield return (area.Description, "What the full scan looks at in its area " + area.Scope);
        }
    }

    /// <summary>A sentence from a list, which has no values.</summary>
    private static Text Fixed(string english, string note) => new(Phrase.From(english).Pattern, null, note);

    private static IEnumerable<Text> Read(System.Reflection.Assembly assembly)
    {
        var read = PhrasePatterns.In(assembly);
        if (read.Lost.Count > 0) throw new InvalidOperationException("Here a phrase becomes plain text at once, and nothing can translate it: " + string.Join(", ", read.Lost));
        // One sentence can stand in several places. If one of them counts, its form for one is needed.
        return read.Patterns.GroupBy(pattern => pattern.English, StringComparer.Ordinal).Select(same => new Text(same.Key, same.Select(pattern => pattern.One).FirstOrDefault(one => one is not null),
            string.Join("; ", same.First().Holes.Select((kind, place) => "{" + place + "} is a " + kind).Append("in " + string.Join(", ", same.Select(pattern => pattern.Where).Distinct(StringComparer.Ordinal)))))
        { Numbers = [.. same.First().Holes.Select((kind, place) => (kind, place)).Where(hole => hole.kind == "number").Select(hole => hole.place)] });
    }

    private static void Compare(string folder, Text[] texts, List<string> problems)
    {
        string list = Path.Combine(folder, "en-US.json"), written = Write(texts);
        if (Environment.GetEnvironmentVariable("KILLERBENCH_WRITE_TEXTS") == "1") { Directory.CreateDirectory(folder); Put(list, written); }
        if (Environment.GetEnvironmentVariable("KILLERBENCH_TEXT_NOTES") is { Length: > 0 } notes)
            File.WriteAllLines(Path.Combine(notes, Path.GetFileName(folder) + ".tsv"), texts.Select(text => string.Join('\t', text.Key, text.English.Replace("\n", "\\n", StringComparison.Ordinal), text.One ?? "", text.Note)));
        if (!File.Exists(list) || File.ReadAllText(list).ReplaceLineEndings("\n") != written) problems.Add("The list " + list + " is older than the code. Write it again with KILLERBENCH_WRITE_TEXTS=1.");

        foreach (var locale in Enum.GetValues<KillerBench.Services.Locale>())
        {
            if (KillerBench.Services.LocaleManager.FileFor(locale) is not { } language) continue;
            string file = Path.Combine(folder, language + ".json"), name = Path.GetFileName(folder) + "/" + language;
            if (Environment.GetEnvironmentVariable("KILLERBENCH_TAKE_TEXTS") is { Length: > 0 } from && Directory.Exists(Path.Combine(from, language))) Take(Path.Combine(from, language), file, texts);
            if (!File.Exists(file)) { problems.Add(name + " isn't there."); continue; }
            using var json = JsonDocument.Parse(File.ReadAllBytes(file));
            var entries = json.RootElement.EnumerateObject().ToArray();
            foreach (var twice in entries.GroupBy(entry => entry.Name).Where(same => same.Count() > 1)) problems.Add(name + " has " + twice.Key + " twice.");
            var translated = entries.DistinctBy(entry => entry.Name).ToDictionary(entry => entry.Name, entry => entry.Value, StringComparer.Ordinal);
            foreach (var text in texts)
                if (!translated.TryGetValue(text.Key, out var value)) problems.Add(name + " doesn't have " + text.Key + ": " + text.English);
                else problems.AddRange(Wrong(language, text, value).Select(what => name + " " + text.Key + " " + what + ": " + value.GetRawText()));
            foreach (string old in translated.Keys.Except(texts.Select(text => text.Key), StringComparer.Ordinal)) problems.Add(name + " still has " + old + ", which no sentence uses: " + translated[old].GetRawText());
        }
    }

    /// <summary>Puts what a translator wrote into a language's file, in the order of the English list. What the translator doesn't have stays, and what no sentence uses goes.</summary>
    private static void Take(string from, string file, Text[] texts)
    {
        var said = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (string part in new[] { file }.Where(File.Exists).Concat(Directory.EnumerateFiles(from, "*.json").Order(StringComparer.Ordinal)))
        {
            using var json = JsonDocument.Parse(File.ReadAllBytes(part));
            foreach (var entry in json.RootElement.EnumerateObject()) said[entry.Name] = entry.Value.Clone();
        }
        var list = new Dictionary<string, JsonElement>();
        foreach (var text in texts) if (said.TryGetValue(text.Key, out var value)) list[text.Key] = value;
        if (list.Count > 0) Put(file, JsonSerializer.Serialize(list, Readable) + "\n");
    }

    /// <summary>Git maps a file for a moment while it compares it, and nobody can write to it until then.</summary>
    private static void Put(string file, string text)
    {
        for (int left = 40; ; left--)
        {
            try { File.WriteAllText(file, text); return; }
            catch (IOException) when (left > 0) { Thread.Sleep(250); }
        }
    }

    private static string Write(Text[] texts)
    {
        var list = new Dictionary<string, object>();
        foreach (var text in texts) list[text.Key] = text.One is null ? text.English : new Dictionary<string, string> { [PluralForm.One] = text.One, [PluralForm.Other] = text.English };
        return JsonSerializer.Serialize(list, Readable) + "\n";
    }

    private static IEnumerable<string> Wrong(string language, Text text, JsonElement value)
    {
        var needed = PluralForm.All(language);
        var forms = value.ValueKind == JsonValueKind.Object ? value.EnumerateObject().ToDictionary(form => form.Name, form => form.Value.GetString() ?? "") : new() { [PluralForm.Other] = value.GetString() ?? "" };
        if (value.ValueKind == JsonValueKind.Object)
        {
            if (!needed.SequenceEqual(forms.Keys)) yield return "needs the forms " + string.Join(", ", needed);
        }
        else if (text.One is not null && needed.Count > 1) yield return "counts, so it needs the forms " + string.Join(", ", needed);

        int[] places = [.. (Phrase.Places(text.English) ?? []).Order()];
        foreach (var (form, words) in forms)
        {
            if (string.IsNullOrWhiteSpace(words)) { yield return "is empty"; continue; }
            if (words != words.Trim()) yield return "begins or ends with a space";
            if (words.Contains('\u2013', StringComparison.Ordinal) || words.Contains('\u2014', StringComparison.Ordinal)) yield return "has a dash";
            if (words.Count(letter => letter == '\n') != text.English.Count(letter => letter == '\n')) yield return "has other line breaks";
            if (Phrase.Places(words)?.Order().ToArray() is not { } there) yield return "has a brace that belongs to no place";
            else if (!there.SequenceEqual(places) && !text.Numbers.Any(number => there.SequenceEqual(places.Where(place => place != number)) && MayLeaveOut(form, number)))
                yield return "has the places " + string.Join(", ", there) + " and not " + string.Join(", ", places);
        }

        // "One file" and "tomorrow" don't have to name their number, but only where no other number has that form: in Russian 21 is a "one" too.
        // In French 0 is one, so there the English has to leave the number out as well.
        bool MayLeaveOut(string form, int number)
        {
            int[] same = [.. Enumerable.Range(0, 1000).Where(count => PluralForm.Of(language, count) == form)];
            return same is [_] || same is [0, _] && text.One is { } one && Phrase.Places(one)?.Contains(number) == false;
        }
    }

    // The reader below knows the shapes that the engines use.
    private static void FindsEverySentence()
    {
        var read = PhrasePatterns.In(typeof(PhraseSamples).Assembly);
        string found = string.Join('\n', read.Patterns.Where(pattern => pattern.Where.StartsWith(nameof(PhraseSamples), StringComparison.Ordinal)).Select(pattern => pattern.English + "|" + pattern.One + "|" + string.Join(",", pattern.Holes)).Order(StringComparer.Ordinal));
        string expected = string.Join('\n', new[]
        {
            "First {0} {{x}} {1} end {2}.||name,sentence,number", "nothing||", "inner {0} of {1}||number,name", "folder {0}||name", "folder {0}||name", "{0} files in {1}.|One file in {0}.|number,sentence",
            "It waited for {0} and {1}.||name,sentence", "then {0}||name", "Hello {0}.||name", "Bye.||"
        }.Order(StringComparer.Ordinal));
        if (found != expected) throw new InvalidOperationException("The sentences in the samples are read as they are written. Found:" + Environment.NewLine + found);
        if (read.Lost.Count(where => where.StartsWith(nameof(PhraseSamples), StringComparison.Ordinal)) != 1) throw new InvalidOperationException("A phrase that becomes plain text at once is found.");
    }

    internal static string FindRoot()
    {
        foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            for (var directory = new DirectoryInfo(start); directory is not null; directory = directory.Parent)
                if (File.Exists(Path.Combine(directory.FullName, "KillerBench.csproj"))) return directory.FullName;
        throw new DirectoryNotFoundException("Run the text checks from the KillerBench checkout or its build output.");
    }
}
