using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using KillerBench;
using KillerBench.Controls;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Primitives;
using KillerBench.Engine.Core.Recipes;
using KillerBench.Engine.Core.Texts;
using KillerBench.Engine.Linux;
using KillerBench.Services;
using KillerBench.Shell;
using static KillerBench.Engine.Core.Texts.Wording;
using static ScanChecks;

/// <summary>The whole window in a language that nobody speaks: every text of the window and every sentence of the engine is there in capitals. Whatever
/// still shows small letters would stay English in every language too. A saved report is in that language too. Then the languages that are there.</summary>
internal static partial class LanguageChecks
{
    // What stays as it is in every language: names, paths, commands, and what a tool said.
    private static readonly string[] Names =
    [
        "Steve the Killer", "KillerBench", "Killer", "Bench", "Linux", "Ubuntu", "sudo apt update && sudo apt full-upgrade", "sudo apt update", "systemctl status cups.service", "systemctl restart cups.service", "cups.service", "CUPS Scheduler", "Firefox", "ufw", "gimp", "enp3s0",
        "Built-in Audio", "/boot/grub/grub.cfg", "/boot", "/home", "lock is held", "sudo apt install killerbench", "sda1"
    ];

    [GeneratedRegex(@"\{[^{}]*\}")]
    private static partial Regex Place();
    [GeneratedRegex(@"\p{Ll}{2,}")]
    private static partial Regex Small();

    internal static async Task RunAsync(RealWindow real)
    {
        FollowsTheLanguage(real);
        await NothingStaysEnglishAsync(real);
        await FitsAsync(real);
    }

    /// <summary>Home in every language, and the kinds of pages in every language that has its sentences, at the size the window opens in. No text is cut off or ends in dots.</summary>
    private static async Task FitsAsync(RealWindow real)
    {
        var cut = new List<string>();
        bool closer = false;
        var before = Desk.Current;
        Desk.Current = new TalkingDesk();
        try
        {
            foreach (var locale in Enum.GetValues<Locale>())
            {
                LocaleManager.Apply(locale);
                real.Settle();
                // The footer still says how the look at the repair ended, and does it in this language.
                if (closer)
                {
                    Same(LocalizedText.Of("Restart a failed service") + ": " + LocalizedText.Get("Str_Recipe_RepairAvailable"), real.Named<TextBlock>("StatusLabel").Text, "the footer in " + locale);
                    Same(LocalizedText.Get("Str_Recipe_RepairAvailable"), AutomationProperties.GetName(real.Named<Border>("ScanLight")), "the footer's light in " + locale);
                }
                closer = false;
                real.Click(real.Named<Button>("SidebarHome"));
                Page("home");
                // The scan of the language before is still there, and its line follows.
                string coverage = "^" + Regex.Escape(LocalizedText.Get("Str_Overview_Coverage")).Replace("\\{0}", "\\d+", StringComparison.Ordinal).Replace("\\{1}", "\\d+", StringComparison.Ordinal) + "$";
                True(Regex.IsMatch(real.Named<TextBlock>("OverviewDetail").Text ?? "", coverage), "Home follows the language " + locale + ": " + real.Named<TextBlock>("OverviewDetail").Text);
                // In a right-to-left language the picture of the computer is turned around, and the parts to click lie on it.
                foreach (var picture in RealWindow.Shown<DrawnPanel>())
                    foreach (var piece in picture.GetVisualChildren())
                        True(Side(piece) != 0 && Side(piece) == Side(picture), "the picture on Home and its parts are turned the same way in " + locale + ", " + piece);
                int Side(Avalonia.Visual part) => Math.Sign(Avalonia.VisualExtensions.TransformToVisual(part, real.Window)?.M11 ?? 0);
                if (!EngineTexts.Has(locale)) continue;
                var updates = real.Named<ListBox>("CategoryList").Items.OfType<ToolCategory>().Single(area => area.Id == "Updates");
                OpenArea(real, updates);
                Page("area");
                Tile(LocalizedText.Of(updates.Tools[0].Title));
                Page("check");
                OpenArea(real, updates);
                Tile(LocalizedText.Of(LinuxSymptoms.Index.In(updates.Name)[0].Title));
                Page("problem");
                real.Click(real.Named<Button>("SidebarHome"));
                real.Click(real.Named<Button>("OverviewCheckButton"));
                await Report(real);
                Page("report");
                OpenArea(real, real.Named<ListBox>("CategoryList").Items.OfType<ToolCategory>().Single(area => area.Id == "Repair"));
                Tile(LocalizedText.Of("Restart a failed service"));
                Page("repair");
                real.Click(real.Named<Button>("MainGo"));
                await Report(real);
                Page("choice");
                real.Click(InReport(real, LocalizedText.Of("cups.service")));
                await real.Until(() => Find(real, LocalizedText.Get("Str_Results_Fix")) is not null, "the closer look in " + locale);
                Page("look");
                real.Click(InReport(real, LocalizedText.Get("Str_Results_Fix")));
                Page("confirm");
                closer = true;
                real.Click(real.Named<Button>("SidebarHistory"));
                Page("history");

                // One that lies further down can only be clicked after the page was scrolled to it.
                void Tile(string title)
                {
                    var tile = Button(real, title);
                    tile.BringIntoView();
                    real.Settle();
                    real.Click(tile);
                    True(real.Named<ListBox>("CheckTabs").SelectedIndex > 0, title + " opens in its own tab in " + locale);
                }

                void Page(string name)
                {
                    real.Settle();
                    // The help icon is one character that is taller than its line, and the demo's label is only there in the demo.
                    foreach (var text in RealWindow.Shown<TextBlock>().Where(text => text.Text is { Length: > 1 } words && words != LocalizedText.Get("Str_Mode_DemoDiagnosis")
                        && (text.TextLayout.TextLines.Any(line => line.HasCollapsed || line.HasOverflowed) || text.TextLayout.Height > text.Bounds.Height + 1)))
                        cut.Add(locale + ", " + name + ": " + text.Text);
                    real.Shoot("lang-" + LocaleManager.FileFor(locale) + "-" + name);
                }
            }
        }
        finally
        {
            Desk.Current = before;
            LocaleManager.Apply(Locale.EnUS);
            real.Settle();
        }
        if (cut.Count > 0) throw new Exception(cut.Count + " texts are cut off:\n" + string.Join("\n", cut.Distinct(StringComparer.Ordinal)));
    }

    // A book is read once, a language without one stays English, and going back to English needs none.
    private static void FollowsTheLanguage(RealWindow real)
    {
        const string Sentence = "No service has failed.";
        try
        {
            Same(Sentence, LocalizedText.Of(Sentence), "a sentence in English");
            foreach (var locale in Enum.GetValues<Locale>())
            {
                LocaleManager.Apply(locale);
                string said = LocalizedText.Of(Sentence);
                if (EngineTexts.Has(locale)) True(said != Sentence, "the sentence follows the language " + locale + ": " + said);
            }
        }
        finally { LocaleManager.Apply(Locale.EnUS); }
        Same(Sentence, LocalizedText.Of(Sentence), "the sentence after going back to English");
        real.Settle();
    }

    private static async Task NothingStaysEnglishAsync(RealWindow real)
    {
        var found = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var before = (Desk.Current, real.Window.Width, real.Window.Height);
        var loud = Loud(Resource("en-US.xaml"));
        var merged = (Avalonia.Application.Current ?? throw new Exception("There is no app.")).Resources.MergedDictionaries;
        merged.Add(loud);
        EngineTexts.Instead = LoudBook();
        Desk.Current = new TalkingDesk();
        (real.Window.Width, real.Window.Height) = (1600, 1000);
        try
        {
            LocaleManager.Apply(LocaleManager.Current);
            real.Settle();
            await PagesAsync(real, found);
            await RunsAsync(real, found);
            await RepairsAsync(real, found);
            await HistoryAsync(real, found);
            await SearchAsync(real, found);
            SavedInTheLanguage(real, found);
        }
        finally
        {
            EngineTexts.Instead = null;
            merged.Remove(loud);
            (Desk.Current, real.Window.Width, real.Window.Height) = before;
            LocaleManager.Apply(LocaleManager.Current);
            real.Settle();
        }
        if (found.Count > 0) throw new Exception(found.Count + " texts would stay English in every language:\n" + string.Join("\n", found.Select(text => text.Value + ": " + text.Key.ReplaceLineEndings(" / "))));
    }

    // ---- The pages before anything ran ----

    private static async Task PagesAsync(RealWindow real, SortedDictionary<string, string> found)
    {
        Look(real, found, "Home");
        var areas = real.Named<ListBox>("CategoryList");
        foreach (var area in areas.Items.OfType<ToolCategory>().ToArray())
        {
            var parts = real.Named<ListBox>("SystemAreas");
            real.Click(real.Named<Button>("SidebarHome"));
            parts.SelectedItem = null;
            parts.SelectedItem = area;
            real.Settle();
            Look(real, found, "From Home, " + area.Id);
            OpenArea(real, area);
            Look(real, found, "The area " + area.Id);
            foreach (var check in area.Tools)
            {
                OpenArea(real, area);
                real.Click(Button(real, LocalizedText.Of(check.Title)));
                Look(real, found, "The check " + check.Id);
            }
            foreach (var problem in LinuxSymptoms.Index.In(area.Name))
            {
                OpenArea(real, area);
                real.Click(Button(real, LocalizedText.Of(problem.Title)));
                Look(real, found, "The problem " + problem.Id);
            }
            foreach (var repair in area.Tools.SelectMany(check => Desk.Current.Repairs.Where(repair => repair.Check == check.Id)))
            {
                OpenArea(real, area);
                real.Click(Button(real, LocalizedText.Of(repair.Title)));
                Look(real, found, "The repair " + repair.Id);
            }
        }
        await Task.CompletedTask;
    }

    private static void OpenArea(RealWindow real, ToolCategory area)
    {
        var tabs = real.Named<ListBox>("CheckTabs");
        real.Click(Row(real.Named<ListBox>("CategoryList"), area.Id));
        tabs.SelectedIndex = 0;
        real.Settle();
    }

    // ---- Checks and problems, while they run and afterward ----

    private static async Task RunsAsync(RealWindow real, SortedDictionary<string, string> found)
    {
        var talking = Desk.Current;
        var held = new HeldDesk(after: 12);
        Desk.Current = held;
        try
        {
            real.Click(real.Named<Button>("SidebarHome"));
            real.Click(real.Named<Button>("OverviewCheckButton"));
            await real.Until(() => held.Waiting, "the scan that waits");
            Look(real, found, "While it runs", live: true);
            real.Press(Avalonia.Input.Key.Escape);
            await Report(real);
            Look(real, found, "A scan that was stopped");
        }
        finally { Desk.Current = talking; }

        real.Click(real.Named<Button>("SidebarHome"));
        real.Click(real.Named<Button>("OverviewCheckButton"));
        await Report(real);
        Look(real, found, "The full scan");
        foreach (var area in real.Named<ListBox>("CategoryList").Items.OfType<ToolCategory>().ToArray())
        {
            var parts = real.Named<ListBox>("SystemAreas");
            real.Click(real.Named<Button>("SidebarHome"));
            Look(real, found, "Home after a scan");
            parts.SelectedItem = null;
            parts.SelectedItem = area;
            real.Settle();
            Look(real, found, "From Home, " + area.Id + " after a scan");
        }
        foreach (string id in new[] { "sound.none", "internet.none" }.Where(id => LinuxSymptoms.Catalog.FindSymptom(id) is not null))
        {
            var problem = LinuxSymptoms.Catalog.FindSymptom(id) ?? throw new Exception("There is no problem " + id + ".");
            OpenArea(real, real.Named<ListBox>("CategoryList").Items.OfType<ToolCategory>().Single(area => area.Has(LinuxSymptoms.Checks(id)[0])));
            real.Click(Button(real, LocalizedText.Of(problem.Title)));
            real.Click(real.Named<Button>("MainGo"));
            await Report(real);
            Look(real, found, "The report of " + id);
        }
    }

    // ---- A repair with everything it can say ----

    private static async Task RepairsAsync(RealWindow real, SortedDictionary<string, string> found)
    {
        OpenArea(real, real.Named<ListBox>("CategoryList").Items.OfType<ToolCategory>().Single(area => area.Id == "Repair"));
        real.Click(Button(real, LocalizedText.Of("Restart a failed service")));
        real.Click(real.Named<Button>("MainGo"));
        await Report(real);
        Look(real, found, "What a repair found, with a choice");
        real.Click(InReport(real, "cups.service"));
        await real.Until(() => Find(real, LocalizedText.Get("Str_Results_Fix")) is not null, "the closer look");
        Look(real, found, "What a repair found");
        real.Click(InReport(real, LocalizedText.Get("Str_Results_Fix")));
        Look(real, found, "What a person confirms");
        real.Click(InReport(real, LocalizedText.Get("Str_Results_FixNow")));
        await Report(real);
        Look(real, found, "A repair that is done");

        // How asking for the password can end. Each time the repair is looked at again first.
        var talking = (TalkingDesk)Desk.Current;
        foreach (var end in Enum.GetValues<HelperEnd>().Where(end => end != HelperEnd.Answered))
        {
            talking.Ends = null;
            real.Click(InReport(real, LocalizedText.Get("Str_Results_CheckAgain")));
            await real.Until(() => real.Named<Button>("OverviewCheckButton").IsEnabled && Find(real, "cups.service") is not null, "the choice before " + end);
            real.Click(InReport(real, "cups.service"));
            await real.Until(() => Find(real, LocalizedText.Get("Str_Results_Fix")) is not null, "the closer look before " + end);
            talking.Ends = end;
            real.Click(InReport(real, LocalizedText.Get("Str_Results_Fix")));
            real.Click(InReport(real, LocalizedText.Get("Str_Results_FixNow")));
            await real.Until(() => real.Named<Button>("OverviewCheckButton").IsEnabled && Find(real, LocalizedText.Get("Str_Results_FixNow")) is null, "the end " + end);
            Look(real, found, "A repair that ended with " + end);
        }
        talking.Ends = null;
    }

    // ---- History: the reports, and the repairs that nothing has confirmed ----

    private static async Task HistoryAsync(RealWindow real, SortedDictionary<string, string> found)
    {
        var talking = (TalkingDesk)Desk.Current;
        real.Click(real.Named<Button>("SidebarHistory"));
        real.Settle();
        Look(real, found, "History");
        var history = real.Named<ListBox>("SessionHistory");
        for (int row = 0; row < history.ItemCount; row++)
        {
            history.ScrollIntoView(row);
            history.SelectedIndex = row;
            real.Settle();
            Look(real, found, "History, an open row");
        }
        history.SelectedItem = null;
        foreach (var end in new HelperEnd?[] { HelperEnd.Dismissed, HelperEnd.Lost, null })
        {
            talking.Ends = end;
            real.Click(real.Named<Button>("SidebarHome"));
            real.Click(real.Named<Button>("SidebarHistory"));
            real.Settle();
            real.Click(OpenRepair(real, "Str_Review_Show"));
            await real.Until(() => real.Named<ListBox>("WorkspaceNavigation").IsEnabled, "the list of the system's repairs");
            Look(real, found, "The repairs of the system, " + (end?.ToString() ?? "listed"));
        }
        real.Click(OpenRepair(real, "Str_Results_CheckAgain"));
        await real.Until(() => real.Named<ListBox>("WorkspaceNavigation").IsEnabled, "the second look at a record");
        Look(real, found, "A record that was looked at");
        real.Click(OpenRepair(real, "Str_Review_Close"));
        await real.Until(() => real.Named<ListBox>("WorkspaceNavigation").IsEnabled, "closing a record");
        Look(real, found, "A record that couldn't be closed");
    }

    private static Button OpenRepair(RealWindow real, string key)
    {
        var part = real.Named<StackPanel>("OpenRepairs");
        var button = part.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => button.IsEffectivelyVisible && button.IsEffectivelyEnabled && (AutomationProperties.GetName(button) ?? "").StartsWith(LocalizedText.Get(key), StringComparison.Ordinal))
            ?? throw new Exception("There is no button " + key + ": " + string.Join(" / ", part.GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text)));
        button.BringIntoView();
        real.Settle();
        return button;
    }

    // ---- The search, in both languages ----

    private static async Task SearchAsync(RealWindow real, SortedDictionary<string, string> found)
    {
        var list = Part<ListBox>(real, "TitleSearchResults");
        var box = real.Named<TextBox>("TitleSearchBox");
        foreach (string words in new[] { "sound", "SOUND", "startup files", "restart", "KERNEL" })
        {
            box.Focus();
            box.Text = "";
            real.Settle();
            box.Text = words;
            await real.Until(() => Part<Popup>(real, "TitleSearchPopup").IsOpen && list.ItemsSource is not null, "the answer to " + words);
            real.Settle();
            True(list.Items.OfType<SearchDestination>().Any(row => !row.IsHeading), "\"" + words + "\" finds something");
            Look(real, found, "The search for " + words);
        }
        real.Press(Avalonia.Input.Key.Escape);
        box.Text = "";
        real.Settle();
    }

    // The raw output is English everywhere. What is saved is in the window's language, and its commands are copied, so it has no mark that can't be seen.
    private static void SavedInTheLanguage(RealWindow real, SortedDictionary<string, string> found)
    {
        var scan = Part<ListBox>(real, "SessionHistory").Items.OfType<SessionReport>().Select(row => row.Report).OfType<PageReport>().Last(report => report.Key.StartsWith("problem ", StringComparison.Ordinal));
        string title = LinuxSymptoms.Catalog.FindSymptom("sound.none")?.Title ?? "";
        Contains(scan.Raw, title, "the title in the raw output");
        string page = scan.Saved(html: true), text = scan.Saved(html: false);
        Contains(text, title.ToUpperInvariant(), "the title in a saved text");
        foreach (string saved in new[] { scan.Raw, page, text })
            True(!saved.Contains('\u200E', StringComparison.Ordinal) && !saved.Contains('\u200F', StringComparison.Ordinal), "a saved report has no marks for the direction");
        foreach (string line in text.Split('\n')) Ask(found, line, "A saved text");
        foreach (string words in Tag().Split(Unseen().Replace(page, ""))) Ask(found, System.Net.WebUtility.HtmlDecode(words), "A saved page");
    }

    [GeneratedRegex("<(style|script)>.*?</\\1>", RegexOptions.Singleline)]
    private static partial Regex Unseen();
    [GeneratedRegex("<[^>]*>|\\r?\\n")]
    private static partial Regex Tag();

    // ---- Looking ----

    private static void Look(RealWindow real, SortedDictionary<string, string> found, string where, bool live = false)
    {
        real.Settle();
        foreach (var text in RealWindow.Shown<TextBlock>()) Ask(text.Text ?? string.Concat((text.Inlines ?? []).OfType<Avalonia.Controls.Documents.Run>().Select(run => run.Text)), "");
        // The raw output stays English. While something runs, it is what the person sees. The activity keeps what it said before the language changed.
        foreach (var box in RealWindow.Shown<TextBox>())
        {
            if (live && box.Name == "EvidenceBox") Ask(box.Text, " (output)");
            Ask(box.PlaceholderText, " (hint in " + box.Name + ")");
        }
        foreach (var control in RealWindow.Shown<Control>())
        {
            // Without the keys behind the marker: "Ctrl+W" is the same in every language.
            Ask((ToolTip.GetTip(control) as string)?.Split(KillerFamily.Layout.ShortcutHints.HintMarker)[0], " (tooltip)");
            Ask(AutomationProperties.GetName(control), " (screen reader)");
            Ask(AutomationProperties.GetHelpText(control), " (screen reader)");
        }

        void Ask(string? text, string what) => LanguageChecks.Ask(found, text, where + what);
    }

    private static void Ask(SortedDictionary<string, string> found, string? text, string where)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        string rest = Names.Aggregate(text, (left, name) => left.Replace(name, "", StringComparison.Ordinal));
        if (Small().IsMatch(rest)) found.TryAdd(text, where);
    }

    private static Button? Find(RealWindow real, string name) => real.Named<StackPanel>("ReportContent").GetVisualDescendants().OfType<Button>()
        .FirstOrDefault(button => button.IsEffectivelyVisible && (AutomationProperties.GetName(button) == name || button.Content as string == name));
    private static Button InReport(RealWindow real, string name)
    {
        var button = Find(real, name) ?? throw new Exception("The report has no button " + name + ": " + Texts(real));
        button.BringIntoView();
        real.Settle();
        return button;
    }

    // ---- The language ----

    private static string Shout(string english)
    {
        var said = new StringBuilder();
        int at = 0;
        foreach (Match place in Place().Matches(english))
        {
            said.Append(english[at..place.Index].ToUpperInvariant()).Append(place.Value);
            at = place.Index + place.Length;
        }
        return said.Append(english[at..].ToUpperInvariant()).ToString();
    }

    private static Avalonia.Controls.ResourceDictionary Loud(Stream strings)
    {
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        var loud = new Avalonia.Controls.ResourceDictionary();
        using (strings)
            foreach (var text in XDocument.Load(strings).Root?.Elements() ?? [])
                if ((string?)text.Attribute(x + "Key") is { } key) loud[key] = Shout(text.Value);
        return loud;
    }

    /// <summary>The engine's sentences from the English lists, as a translation of them would be read.</summary>
    private static PhraseBook LoudBook()
    {
        var files = new[] { "Core.json", "Linux.json" }.Select(name =>
        {
            using var list = JsonDocument.Parse(Resource(name));
            var said = new Dictionary<string, object>();
            foreach (var entry in list.RootElement.EnumerateObject())
                said[entry.Name] = entry.Value.ValueKind == JsonValueKind.Object ? entry.Value.EnumerateObject().ToDictionary(form => form.Name, form => Shout(form.Value.GetString() ?? "")) : Shout(entry.Value.GetString() ?? "");
            return (Stream)new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(said));
        }).ToArray();
        return PhraseBook.Read("en-US", files);
    }

    private static Stream Resource(string name) => typeof(LanguageChecks).Assembly.GetManifestResourceStream(name) ?? throw new Exception("The checks don't have " + name + ".");

    /// <summary>The demo's computer, whose repairs offer a choice, list what changes, and end in every way they can. It has records of repairs that nothing confirmed.</summary>
    private sealed class TalkingDesk : DemoDesk
    {
        /// <summary>How the next question for the password ends. Null when it is answered.</summary>
        internal HelperEnd? Ends { get; set; }

        internal override async Task<RepairRun> LookAsync(LinuxRepair repair, IReadOnlyDictionary<string, string> options, CancellationToken token)
        {
            await Task.Yield();
            string service = (Phrase)$"These didn't start or ended with an error: {Exact("cups.service")}.";
            string by = (Phrase)$"Or do it yourself with: {Exact("systemctl restart cups.service")}";
            ProbeChoice[] services = [new("cups.service", "cups.service") { Detail = (Phrase)$"Switched off by a setting: {Exact("sda1")}." }, new("ufw", "ufw")];
            var preview = options.Count == 0 ? new RepairPreview(RecipeRunOutcome.RepairAvailable, service) { Choices = services, Next = by }
                : new RepairPreview(RecipeRunOutcome.RepairAvailable, service) { Confirmation = "yes", Changes = services, Next = by };
            return new(repair, options) { Answer = new(HelperEnd.Answered) { Reply = new(HelperReplyKind.Preview) { Preview = preview } }, Preview = preview, Undo = options.Count == 0 ? null : "systemctl restart cups.service" };
        }

        internal override async Task<HelperAnswer> AskAsync(HelperRequest request, IProgress<HelperReply> progress, CancellationToken token)
        {
            await Task.Yield();
            if (Ends is { } end) return new(end) { Said = "lock is held", Install = "sudo apt install killerbench" };
            return request.Task switch
            {
                HelperTask.Records => new(HelperEnd.Answered) { Reply = new(HelperReplyKind.Records) { Records = [Record("two")] } },
                HelperTask.Review => new(HelperEnd.Answered) { Reply = new(HelperReplyKind.Review) { Text = (Phrase)$"No service has failed.", Status = CheckStatus.Incomplete, Records = [Record(request.Record ?? "")] } },
                HelperTask.Close => new(HelperEnd.Answered) { Reply = HelperReply.Refused($"This record isn't open anymore.") },
                _ => await base.AskAsync(request, progress, token)
            };
        }

        internal override Task<(IReadOnlyList<RecordAnswer> Own, bool System)> OpenRepairsAsync() => Task.FromResult<(IReadOnlyList<RecordAnswer>, bool)>(([Record("one")], true));

        private static RecordAnswer Record(string id) => new(id, OpenRepairState.NotConfirmed, "f", false) { Repair = "services.restart", Target = "cups.service", StartedUtc = DateTimeOffset.UtcNow };
    }
}
