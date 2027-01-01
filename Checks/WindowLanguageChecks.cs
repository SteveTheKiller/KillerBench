using System.ComponentModel;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Xml.Linq;
using KillerBench.Controls;
using KillerBench.Engine.Core.Texts;
using KillerBench.Engine.Workflows;
using KillerBench.Services;
using KillerBench.Shell;
using static BenchWindow;

/// <summary>
/// The pages of checks, problems and repairs in a language that nobody speaks: every text of the window and every sentence of the engine is there in
/// capitals. Whatever still shows small letters would stay English in every language too. What the checks answer is English in every language, and isn't
/// looked at here.
/// </summary>
internal static partial class WindowLanguageChecks
{
    // What stays as it is in every language: the names of programs and people.
    private static readonly string[] Names = ["Steve the Killer", "KillerBench", "killerbench.net", "Killer","Bench", "Windows", "Office / Microsoft 365", "Microsoft 365", "Microsoft Project", "Microsoft Teams", "Teams",
        "Acrobat Reader", "7-Zip", "Zoom", "Chrome", "Edge", "OneDrive", "Outlook", "exFAT", "Ctrl"];

    // What the pretend computer answers here is no sentence of the engine, and a repair's short name is the same everywhere, also with its values.
    [GeneratedRegex(@"This test doesn't answer that\.|^\S.*(?:is stopped|is disabled by policy|starts when it is needed|Client runs)\.$|^[a-z]+\.[a-z-]+(?=: )|(?<=: )[a-z]+\.[a-z-]+ \([a-z]+=.*\)$", RegexOptions.Multiline)]
    private static partial Regex Exact();

    [GeneratedRegex(@"\{\d[^{}]*\}")]
    private static partial Regex Place();
    [GeneratedRegex(@"\p{Ll}{2,}")]
    private static partial Regex Small();

    internal static int Run()
    {
        using var desk = WindowsProblemChecks.NoInternet();
        desk.Elevated = true;
        return BenchWindow.Run(desk, window =>
        {
            var found = new SortedDictionary<string, string>(StringComparer.Ordinal);
            var loud = Loud(Path.Combine(TextListChecks.FindRoot(), "Strings", "en-US.xaml"));
            Application.Current.Resources.MergedDictionaries.Add(loud);
            EngineTexts.Instead = LoudBook();
            (window.Width, window.Height) = (1600, 1000);
            // The line at the bottom changes while a check runs, so everything it ever says is asked.
            var bottom = Named<TextBlock>(window, "StatusLabel");
            var line = DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock));
            void Said(object? sender, EventArgs e) => Ask(found, bottom.Text, "The line at the bottom");
            try
            {
                Invoke(window, "RefreshLanguage");
                Pump(200);
                line.AddValueChanged(bottom, Said);
                Working(window, bottom);
                Pages(window, desk, found);
                Searches(window, found);
                Reports(window, desk, found);
                Results(window, found);
                Chooser(window, found);
                Mistakes(window, found);
                History(window, desk, found);
            }
            finally
            {
                line.RemoveValueChanged(bottom, Said);
                EngineTexts.Instead = null;
                Application.Current.Resources.MergedDictionaries.Remove(loud);
            }
            Expect(found.Count == 0, found.Count + " texts would stay English in every language:" + Environment.NewLine + string.Join(Environment.NewLine, found.Select(text => text.Value + ": " + text.Key.ReplaceLineEndings(" / "))));
        }, "the pages of checks, problems and repairs say everything in the chosen language.");
    }

    private static void Pages(MainWindow window, FakeDesk desk, SortedDictionary<string, string> found)
    {
        var problems = WindowsBench.Problems(desk.Desk);
        foreach (var area in WindowsBench.List.Areas)
        {
            Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 1;
            var areas = Named<ListBox>(window, "CategoryList");
            areas.SelectedItem = areas.Items.Cast<object>().Single(one => Text(one, "Id") == area.Id);
            Invoke(window, "SelectAreaTab");
            Look(window, found, "The area " + area.Id);
            foreach (var check in WindowsBench.Workflows(area))
            {
                Invoke(window, "OpenCheck", check.Kind);
                Look(window, found, "The check " + check.Key);
            }
            foreach (string repair in WindowsBench.Repairs(area.Id))
            {
                Invoke(window, "OpenRepair", WindowsBench.List.Find(repair) ?? throw new InvalidOperationException("There is no repair " + repair + "."));
                Look(window, found, "The repair " + repair);
            }
            foreach (var problem in problems.In(area.Id))
            {
                Invoke(window, "OpenProblem", problem);
                Look(window, found, "The problem " + problem.Id);
            }
        }
    }

    // Something of every kind is found: areas, checks, repairs and problems.
    private static void Searches(MainWindow window, SortedDictionary<string, string> found)
    {
        foreach (string words in new[] { "PRINT", "DRIVE LETTER", "SOUND" })
        {
            Search(window, words);
            var results = Named<ListBox>(window, "TitleSearchResults").Items.Cast<object>().ToArray();
            Expect(results.Length > 0, "The search finds something in the chosen language for " + words + ".");
            foreach (string text in results.SelectMany(row => new[] { "Group", "Title", "Detail" }.Select(part => Text(row, part))).Append(Named<TextBlock>(window, "TitleSearchStatus").Text)) Ask(found, text, "The search");
        }
        Named<TextBox>(window, "TitleSearchBox").Text = "";
        Pump(50);
    }

    /// <summary>What the engine says while it works is for the raw output and stays English there. The line at the bottom names the check instead.</summary>
    private static void Working(MainWindow window, TextBlock bottom)
    {
        Invoke(window, "BeginWorkflowOutput", WorkflowKind.SystemFiles, false);
        Invoke(window, "AppendWorkflowOutput", "Reading bounded service history...");
        Expect(Named<TextBox>(window, "EvidenceBox").Text.Contains("Reading bounded service history...", StringComparison.Ordinal), "The raw output keeps what the engine says.");
        Same("The line at the bottom names the check that runs.", LocalizedText.Workflow(WorkflowKind.SystemFiles) + ": " + LocalizedText.Get("Str_Status_Running"), bottom.Text);
        Invoke(window, "EndPageRun");
        Invoke(window, "ShowHome");
        Pump(60);
    }

    private static void Reports(MainWindow window, FakeDesk desk, SortedDictionary<string, string> found)
    {
        var problem = WindowsBench.Problems(desk.Desk).In("Network").Single(one => one.Id == "network.no-internet");
        Invoke(window, "OpenProblem", problem);
        Run("The report of a problem");

        desk.Answer = (probe, _) => probe switch
        {
            "volume.unlettered" => FakeDesk.Says("2", "2|1|931.5|NTFS|0A1B2C3D4E5F\n3|2|14.9|exFAT|AABBCCDDEEFF"),
            "list.free-letters" => FakeDesk.Says("2", "G\nH"),
            "volume.partition-letter" => FakeDesk.Says(desk.Changed.Count > 0 ? "G" : "none", ""),
            _ => null
        };
        desk.Change = (_, _) => new(true, true, "");
        Repair("storage.assign-letter");
        Run("The report of a repair");
        ClickReport(window, "FIX IT");
        Look(window, found, "What a person confirms");
        ClickReport(window, "FIX NOW");
        Finish(window);
        Look(window, found, "The end of a repair");

        desk.Answer = (_, _) => null;
        Repair("network.adapter-enable");
        Run("A repair that can't be looked at");
        desk.Elevated = false;
        desk.Answer = (_, _) => FakeDesk.Says("1", "HiberbootEnabled 1");
        Repair("power.fast-startup-disable");
        Run("A repair without the rights");
        desk.Elevated = true;

        void Repair(string id) => Invoke(window, "OpenRepair", WindowsBench.List.Find(id) ?? throw new InvalidOperationException("There is no repair " + id + "."));
        void Run(string what)
        {
            Pump(150);
            Click(Named<Button>(window, "MainGo"));
            Finish(window);
            Expect(Named<UIElement>(window, "TerminalPanel").IsVisible, what + " is there.");
            Look(window, found, what);
        }
    }

    private static void History(MainWindow window, FakeDesk desk, SortedDictionary<string, string> found)
    {
        OpenRepairChecks.CutOff(desk, "printing.spool-clear");
        desk.Answer = (probe, _) => probe == "service.running" ? FakeDesk.Says("Running", "") : FakeDesk.Says("3", "");
        Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 0;
        Look(window, found, "Home");
        Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 2;
        Pump(200);
        Expect(Named<Panel>(window, "OpenRepairs").IsVisible, "The unfinished repair is there.");
        Look(window, found, "History");
        Click(Find<Button>(Named<Panel>(window, "OpenRepairs")).First(button => button.IsVisible));
        Finish(window);
        Look(window, found, "An unfinished repair");
    }

    // ---- Looking ----

    private static void Look(MainWindow window, SortedDictionary<string, string> found, string where)
    {
        Pump(60);
        foreach (var text in Find<TextBlock>(window).Where(text => text.IsVisible)) Ask(found, text.Text, where);
        foreach (var part in Find<FrameworkElement>(window).Where(part => part.IsVisible))
        {
            Ask(found, part.ToolTip as string, where + " (tooltip)");
            Ask(found, AutomationProperties.GetName(part), where + " (screen reader, " + part.GetType().Name + " " + part.Name + ")");
            Ask(found, AutomationProperties.GetHelpText(part), where + " (screen reader)");
        }
    }

    private static void Ask(SortedDictionary<string, string> found, string? text, string where)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        // A tooltip's keys, such as Alt+Shift+K, are the same in every language.
        int keys = text.IndexOf(KillerFamily.Layout.ShortcutHints.HintMarker);
        if (keys >= 0) text = text[..keys];
        string rest = Names.Aggregate(Exact().Replace(text, ""), (left, name) => left.Replace(name, "", StringComparison.Ordinal));
        if (Small().IsMatch(rest)) found.TryAdd(text, where);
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

    private static ResourceDictionary Loud(string strings)
    {
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        var loud = new ResourceDictionary();
        foreach (var text in XDocument.Load(strings).Root?.Elements() ?? [])
            if ((string?)text.Attribute(x + "Key") is { } key) loud[key] = Shout(text.Value);
        return loud;
    }

    /// <summary>The engine's sentences from the English lists, as a translation of them would be read.</summary>
    private static PhraseBook LoudBook()
    {
        string texts = Path.Combine(TextListChecks.FindRoot(), "Texts");
        return PhraseBook.Read("en-US", [.. new[] { "Core", "Windows" }.Select(part => Path.Combine(texts, part, "en-US.json")).Where(File.Exists).Select(file =>
        {
            using var list = JsonDocument.Parse(File.ReadAllBytes(file));
            var said = new Dictionary<string, object>();
            foreach (var entry in list.RootElement.EnumerateObject())
                said[entry.Name] = entry.Value.ValueKind == JsonValueKind.Object ? entry.Value.EnumerateObject().ToDictionary(form => form.Name, form => Shout(form.Value.GetString() ?? "")) : Shout(entry.Value.GetString() ?? "");
            return (Stream)new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(said));
        })]);
    }
}
