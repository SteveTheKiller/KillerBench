using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using KillerBench;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Core.Symptoms;
using KillerBench.Engine.Linux;
using KillerBench.Services;
using KillerBench.Shell;
using static ScanChecks;

/// <summary>A problem is found by a person's words, opens in its own tab, only looks, and says what to try next. The search also finds areas, checks and reports.</summary>
internal static class SearchChecks
{
    internal static async Task RunAsync(RealWindow real)
    {
        // The list is in a window of its own, so it is reached by its name and not through the main window.
        var list = Part<ListBox>(real, "TitleSearchResults");
        real.Click(real.Named<Button>("SidebarHome"));
        string tones = Tones(real);

        // Headings stand between the rows, and neither the arrow keys nor Enter ever land on one.
        await Search(real, list, "sound");
        // Reports of the checks that ran before in this window come last.
        Same("Diagnostic areas,Devices,Tools,Sound,Restart sound,Problems,No sound", string.Join(",", Rows(list).TakeWhile(row => row.Title != "Results").Select(row => row.Title)), "what \"sound\" finds");
        var box = real.Named<TextBox>("TitleSearchBox");
        var card = Part<Border>(real, "TitleSearchCard");
        True(Math.Abs(At(card, real).Y - At(box, real).Y - box.Bounds.Height) <= 1, "the list starts right under the box: " + At(card, real) + ", " + At(box, real));
        double typed = At(box.GetVisualDescendants().OfType<TextPresenter>().First(), real).X, hint = At(real.Named<TextBlock>("TitleSearchHint"), real).X;
        True(Math.Abs(typed - hint) <= 2, "typed words start where the hint does, beside the magnifier: " + typed + ", " + hint);
        real.Shoot("20-search");
        // 98SE draws its box itself. Changing the theme closes nothing, so the word is still there.
        var theme = KillerBench.Services.ThemeManager.Current;
        foreach (var other in new[] { KillerBench.Services.Theme.SE98, KillerBench.Services.Theme.TrashPolka, theme })
        {
            KillerBench.Services.ThemeManager.Apply(other);
            real.Settle();
            typed = At(box.GetVisualDescendants().OfType<TextPresenter>().First(), real).X;
            hint = At(real.Named<TextBlock>("TitleSearchHint"), real).X;
            True(Math.Abs(typed - hint) <= 2, $"typed words start where the hint does in {other}: {typed}, {hint}");
            // A y hangs a fifth of the font's size below its line, and it ends above the box's own edge.
            foreach (double scaling in new[] { 1.5, 1.25, 1.0 })
            {
                real.Window.SetRenderScaling(scaling);
                real.Settle();
                var words = box.GetVisualDescendants().OfType<TextPresenter>().First();
                var room = box.GetVisualDescendants().OfType<ScrollViewer>().First();
                double line = Math.Round(scaling, MidpointRounding.AwayFromZero) / scaling, edge = other == KillerBench.Services.Theme.SE98 ? 2 * line : line;
                double end = At(words, real).Y + words.TextLayout.Baseline + 0.21 * box.FontSize, top = At(words, real).Y + words.TextLayout.Baseline - 0.74 * box.FontSize;
                double low = Math.Min(At(room, real).Y + room.Bounds.Height, At(box, real).Y + box.Bounds.Height - edge), high = Math.Max(At(room, real).Y, At(box, real).Y + edge);
                real.Shoot($"20-search-{other}-{scaling * 100:0}");
                True(end <= low + 0.34 && top >= high - 0.34, $"typed words are whole in {other} at {scaling:P0}. They go from {top:0.##} to {end:0.##}, and the room from {high:0.##} to {low:0.##}");
            }
        }
        real.Press(Key.Down);
        Same("Devices", Chosen(list), "the first row");
        real.Press(Key.Down);
        Same("Sound", Chosen(list), "the next one, past the heading");
        real.Press(Key.Down);
        Same("Restart sound", Chosen(list), "a repair that fits");
        real.Press(Key.Down);
        Same("No sound", Chosen(list), "the one after that, past the next heading");
        real.Shoot("21-search-row", list);
        real.Press(Key.Enter);

        // The problem has a tab, is the heading of its page, and stands in the area of its first check.
        Same("No sound", Tab(real).Title, "the open tab");
        Same("No sound, Devices", real.Named<TextBlock>("CategoryTitle").Text + ", " + real.Named<TextBlock>("CategoryDescription").Text, "the heading and the area under it");
        Contains(Page(real), "Nothing plays, or the sound settings show no device.", "the problem's sentence");
        Contains(Page(real), "\nSound\nChecks where the sound goes and whether it is muted.", "the checks it looks at, each with its sentence");
        real.Shoot("22-problem");
        real.Click(real.Named<Button>("MainGo"));
        await Report(real);
        Contains(Texts(real), "1 problem found", "the headline");
        Contains(Texts(real), "Choose the right output in the sound settings, and check the volume on the speaker itself.", "what to try next");
        real.Shoot("23-problem-report");

        // Nothing found is no cause found. Someone who has the problem doesn't hear that all is well.
        await Open(real, list, "wrong time", "The time is wrong");
        real.Click(real.Named<Button>("MainGo"));
        await Report(real);
        Contains(Texts(real), "No cause found", "the headline when everything is fine");
        True(!Texts(real).Contains("Everything checked out", StringComparison.OrdinalIgnoreCase), "nobody is told that all is well: " + Texts(real));
        real.Shoot("24-no-cause");

        // A look that is stopped keeps what it read and finds nobody innocent. Nothing can be searched meanwhile.
        var held = new HeldDesk();
        var before = Desk.Current;
        Desk.Current = held;
        try
        {
            real.Click(real.Named<StackPanel>("ReportContent").GetVisualDescendants().OfType<Button>().First(button => button.Content is "Check again"));
            await real.Until(() => held.Waiting, "the second check of the problem");
            True(!real.Named<TextBox>("TitleSearchBox").IsEnabled && Tab(real).IsRunning, "the search waits, and the tab says that it runs");
            var tabs = real.Named<ListBox>("CheckTabs");
            var icon = (tabs.ContainerFromIndex(tabs.SelectedIndex) ?? throw new Exception("The open tab isn't drawn.")).GetVisualDescendants().OfType<KillerFamily.Controls.CutIcon>().Single(one => one.Name == "TabPicture");
            var themeBefore = ThemeManager.Current;
            foreach (var look in new[] { Theme.Light, Theme.Dark })
            {
                ThemeManager.Apply(look);
                real.Settle();
                True(ReferenceEquals(icon.Body, real.Window.FindResource("PageHeadingBrush")), $"the icon of a tab whose check runs has the color of the tab's name in {look}");
                real.Shoot("25-tab-runs-" + look);
            }
            ThemeManager.Apply(themeBefore);
            real.Settle();
            real.Press(Key.Escape);
            await Report(real);
            True(icon.Body is null, "the icon has its own color again after the check");
            True(!Texts(real).Contains("No cause found", StringComparison.Ordinal), "a stopped look doesn't say that there is no cause: " + Texts(real));
            Contains(Texts(real), "Clock", "what was read before the stop");
            real.Shoot("25-stopped-look");
            // The same in what is saved, in the raw output and in History.
            var kept = Newest(real);
            var stopped = kept.Report ?? throw new Exception("The newest row has no report.");
            Contains(stopped.Raw, "Stopped before the end.", "the text of a stopped look");
            Contains(ScanHtml.Write(stopped.Scan, "2.0.0", stopped.Subject),"Stopped before the end.", "the page of a stopped look");
            True(kept.Summary != "No cause found", "History doesn't say that there is no cause: " + kept.Summary);
        }
        finally { Desk.Current = before; }

        // Check again on a report that was opened from History looks into the same problem, under its own tab.
        int looks = Part<ListBox>(real, "SessionHistory").ItemCount;
        real.Click(real.Named<Button>("SidebarHistory"));
        var history = real.Named<ListBox>("SessionHistory");
        int sound = history.Items.OfType<SessionReport>().ToList().FindIndex(row => row.Report?.Problem?.Id == "sound.none");
        history.ScrollIntoView(sound);
        real.Settle();
        real.Click(RowAt(history, sound));
        real.Click(RowAt(history, sound).GetVisualDescendants().OfType<Button>().First(button => button.Name == "HistoryFullReport"));
        real.Click(real.Named<StackPanel>("ReportContent").GetVisualDescendants().OfType<Button>().First(button => button.Content is "Check again"));
        await Report(real);
        Same("No sound", Tab(real).Title, "the tab of the look that was started from History");
        Same(looks + 1, real.Named<ListBox>("SessionHistory").ItemCount, "looks in History");
        Same("sound.none", Newest(real).Report?.Problem?.Id, "what the newest one is about");

        // Its checks are judged for the problem, so no area of the computer is scored by them.
        Same(tones, Tones(real), "the colors of the areas");

        // An area, a check, and a report of this session.
        await Open(real, list, "memory, crashes", "Diagnostics");
        True(real.Named<TextBlock>("AreaTitle") is { IsEffectivelyVisible: true, Text: "Diagnostics" }, "an area opens its summary");
        await Open(real, list, "drive health", "Drive health");
        Same("Drive health", Tab(real).Title, "a check opens its tab");
        Same("Drive health, Storage", real.Named<TextBlock>("CategoryTitle").Text + ", " + real.Named<TextBlock>("CategoryDescription").Text, "its heading and the area under it");
        // A repair opens its page and does nothing yet. The list of its area leads there too.
        await Open(real, list, "restart a failed", "Restart a failed service");
        Same("Restart a failed service", Tab(real).Title, "a repair opens its tab");
        Contains(Page(real), "How it goes", "the page says how it goes before anything runs");
        real.Named<ListBox>("CheckTabs").SelectedIndex = 0;
        real.Settle();
        string listed = string.Join("\n", real.Named<StackPanel>("AreaMore").GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text));
        int repairs = listed.IndexOf("\nRepairs\n", StringComparison.Ordinal);
        True(repairs > listed.IndexOf("Timers", StringComparison.Ordinal) && repairs < listed.IndexOf("Restart a failed service", StringComparison.Ordinal), "the area lists its repairs after its checks: " + listed);
        real.Shoot("24-area-repairs");
        real.Click(Button(real, "Restart a failed service"));
        Same("Restart a failed service", Tab(real).Title, "the area's list opens it too");
        // The report is found by the advice in it.
        await Open(real, list, "check the volume", "No sound");
        Contains(real.Named<TextBox>("EvidenceBox").Text ?? "", "check the volume", "the line of the report");
        True(!(real.Named<TextBox>("EvidenceBox").Text ?? "").Contains("Drivers", StringComparison.Ordinal), "only lines with the word are shown");

        // Nonsense finds nothing and says so. Esc closes the list.
        await Search(real, list, "quantum");
        Same("No matches", Part<TextBlock>(real, "TitleSearchStatus").Text, "nothing found");
        real.Press(Key.Escape);
        await StaysClosed(real, "after Esc in the box");
        await Search(real, list, "sound");
        real.Press(Key.Down);
        real.Press(Key.Escape);
        await StaysClosed(real, "after Esc in the list");
        True(box.IsFocused, "Esc in the list goes back to the box");
        box.Text = "";
        real.Named<TextBox>("SearchBox").Text = "";
        real.Settle();
    }

    private static async Task Search(RealWindow real, ListBox list, string words)
    {
        var box = real.Named<TextBox>("TitleSearchBox");
        box.Focus();
        box.Text = "";
        real.Settle();
        box.Text = words;
        await real.Until(() => Part<Popup>(real, "TitleSearchPopup").IsOpen && list.ItemsSource is not null, "the answer to \"" + words + "\"");
        real.Settle();
    }

    internal static async Task Open(RealWindow real, ListBox list, string words, string title)
    {
        await Search(real, list, words);
        int at = Rows(list).ToList().FindIndex(row => row.Title == title && row.ArtId.Length > 0);
        if (at >= 0) list.ScrollIntoView(at);
        real.Settle();
        real.Click(list.ContainerFromIndex(at) ?? throw new Exception("\"" + words + "\" doesn't find " + title + ": " + string.Join(", ", Rows(list).Select(row => row.Title))));
        await StaysClosed(real, "after a row was chosen");
    }

    /// <summary>Longer than the search waits after the last key. A list that closes gives the box its focus back, and that must not start a new search.</summary>
    private static async Task StaysClosed(RealWindow real, string when)
    {
        for (int i = 0; i < 20; i++) { real.Settle(); await Task.Delay(20); }
        True(!Part<Popup>(real, "TitleSearchPopup").IsOpen, "the list stays closed " + when);
    }

    private static Point At(Visual part, RealWindow real) => part.TranslatePoint(default, real.Window) ?? throw new Exception("It has no place in the window.");

    // The list knows its rows before anyone has opened History.
    private static SessionReport Newest(RealWindow real) => Part<ListBox>(real, "SessionHistory").Items.OfType<SessionReport>().Last();
    private static IEnumerable<SearchDestination> Rows(ListBox list) => list.Items.OfType<SearchDestination>();
    private static string? Chosen(ListBox list) => (list.SelectedItem as SearchDestination)?.Title;
    private static CheckTab Tab(RealWindow real) => real.Named<ListBox>("CheckTabs").SelectedItem as CheckTab ?? throw new Exception("No tab is open.");
    private static string Page(RealWindow real) => string.Join("\n", real.Named<StackPanel>("PageBody").GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text));
    private static string Tones(RealWindow real) => string.Join(",", real.Named<ListBox>("SystemAreas").Items.OfType<ToolCategory>().Select(area => area.Id + " " + area.Tone));

    /// <summary>Answers the first check of a problem and then waits until it is stopped, as the engine does.</summary>
    private sealed class HeldDesk : DemoDesk
    {
        internal bool Waiting { get; private set; }
        internal override async Task<SymptomResult> LookAsync(Symptom problem, IProgress<string> progress, CancellationToken token)
        {
            var started = DateTimeOffset.UtcNow;
            var first = Result(LinuxSymptoms.Checks(problem.Id)[0]);
            Waiting = true;
            try { await Task.Delay(Timeout.Infinite, token); }
            catch (OperationCanceledException) { }
            return new(new(problem.Id, problem.Title, GoalOutcome.Canceled, "", []), new(SystemName, started, DateTimeOffset.UtcNow - started, [first]));
        }
    }
}
