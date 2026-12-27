using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using KillerBench.Engine.Workflows;
using KillerBench.Services;
using KillerBench.Shell;

/// <summary>Builds the top of a report in the real window on the isolated desktop: the verdict, the buttons under it, and one row for each check, in the order in which a person needs them.</summary>
internal static class ResultsTableChecks
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly DateTimeOffset When = new(2026, 12, 23, 9, 30, 0, TimeSpan.Zero);
    private static readonly List<string> Failures = [];

    /// <summary>Every word of a report that is open while Windows' high contrast comes on can be read, in a light and in a dark contrast theme.</summary>
    private static void Contrast(MainWindow window)
    {
        var report = new StackPanel();
        typeof(MainWindow).GetMethod("BuildResultsVerdict", Any)?.Invoke(window, [report, Result(
        [
            new("Alpha service", CheckState.Repairable, "It is stopped.", RepairKind.PrintSpooler), new("Gamma service", CheckState.Attention, "Look at it."), new("Delta service", CheckState.Unknown, "It didn't answer."),
            new("Zeta service", CheckState.Clear, "It runs."), new("Epsilon note", CheckState.Information, "Only a note.")
        ]), "Printing", false]);
        // Only what is in the window follows its colors.
        var page = (Panel)window.FindName("ReportContent");
        page.Children.Add(report);
        foreach (var theme in Enum.GetValues<Theme>())
            foreach (var (name, behind, text) in new[] { ("light", Brushes.White, Brushes.Black), ("dark", Brushes.Black, Brushes.White) })
            {
                ThemeManager.Apply(theme);
                KillerFamily.Accessibility.HighContrastResources.Refresh(true, behind, text, Brushes.Navy, Brushes.White);
                try
                {
                    var words = report.Children.OfType<TextBlock>().Concat(report.Children.OfType<Grid>().Single(grid => grid.Tag is "ResultsTable").Children.OfType<TextBlock>()).ToArray();
                    Expect(words.Length > 15, "The report has its words.");
                    var lost = words.Where(word => word.Foreground is not SolidColorBrush ink || ColorContrast.Contrast(ink.Color, behind.Color) < 4.5).Select(word => word.Text + " in " + word.Foreground).ToArray();
                    Expect(lost.Length == 0, $"{theme} under a {name} contrast theme: " + string.Join(", ", lost));
                }
                finally { KillerFamily.Accessibility.HighContrastResources.Refresh(false, behind, text, Brushes.Navy, Brushes.White); }
            }
        page.Children.Remove(report);
        ThemeManager.Apply(Theme.Dark);
    }

    internal static int Run()
    {
        IsolatedDesktop.Verify();
        var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(application.Dispatcher));
        foreach (string resource in new[] { "Themes/Black.xaml", "Controls/Controls.xaml", "Themes/Instrument.xaml", "Strings/en-US.xaml" })
            application.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/KillerBench;component/" + resource, UriKind.Relative) });
        ThemeManager.Initialize();
        ThemeManager.SetSetting = (_, _) => { };
        ThemeManager.Apply(Theme.Dark);
        var window = new MainWindow { ShowActivated = false, ShowInTaskbar = false };
        try
        {
            Shows(window, "every state at once", Result(
                [
                    new("Zeta service", CheckState.Clear, "It runs."), new("Epsilon note", CheckState.Information, "Only a note."), new("Beta service", CheckState.Repairable, "It is stopped, and nobody says which repair fits."),
                    new("Gamma service", CheckState.Attention, "Look at <this> & that."), new("Delta service", CheckState.Unknown, "It didn't answer."), new("Alpha service", CheckState.Repairable, "It is stopped.", RepairKind.PrintSpooler),
                    // A tool that failed can't prove that anything is fine.
                    new("Eta service", CheckState.Clear, "Says that it is fine.", Evidence: new ToolResult(5, "", "Access is denied.", false))
                ]),
                "3 problems found", "KillerBench can fix 1 of them. The rest need a look from you.", "Fix it, Check again",
                "Status | Check | Result | Next step",
                "Can fix | Alpha service | It is stopped. | " + Repairs.Plan(RepairKind.PrintSpooler).Title,
                "Can fix | Beta service | It is stopped, and nobody says which repair fits.",
                "Needs a look | Gamma service | Look at <this> & that.",
                "Couldn't check | Delta service | It didn't answer.",
                "Couldn't check | Eta service | Says that it is fine.",
                "Clear | Zeta service | It runs.",
                "Information | Epsilon note | Only a note.");
            Contrast(window);

            Shows(window, "one problem that nothing here can fix", Result([new("Gamma service", CheckState.Attention, "Look at it."), new("Zeta service", CheckState.Clear, "It runs.")]),
                "1 problem found", "KillerBench can't fix this on its own.", "Check again",
                "Status | Check | Result", "Needs a look | Gamma service | Look at it.", "Clear | Zeta service | It runs.");

            Shows(window, "one problem that KillerBench can fix", Result([new("Alpha service", CheckState.Repairable, "It is stopped.", RepairKind.PrintSpooler)]),
                "1 problem found", "KillerBench can fix this for you.", "Fix it, Check again",
                "Status | Check | Result | Next step", "Can fix | Alpha service | It is stopped. | " + Repairs.Plan(RepairKind.PrintSpooler).Title);

            Shows(window, "two checks without an answer", Result([new("Delta service", CheckState.Unknown, "It didn't answer."), new("Alpha service", CheckState.Unknown, "Neither did this."), new("Zeta service", CheckState.Clear, "It runs.")]),
                "Nothing wrong found so far", "2 checks couldn't finish, so this isn't a clean bill of health yet.", "Check again",
                "Status | Check | Result", "Couldn't check | Alpha service | Neither did this.", "Couldn't check | Delta service | It didn't answer.", "Clear | Zeta service | It runs.");

            Shows(window, "nothing wrong", Result([new("Zeta service", CheckState.Clear, "It runs."), new("Epsilon note", CheckState.Information, "Only a note.")]),
                "Everything checked out", "Checks that passed: 1. Nothing needs fixing.", "Check again",
                "Status | Check | Result", "Clear | Zeta service | It runs.", "Information | Epsilon note | Only a note.");

            // A check that only tells something hasn't passed anything, so there is nothing to count.
            Shows(window, "only information", Result([new("Epsilon note", CheckState.Information, "Only a note.")]),
                "Everything checked out", "Nothing needs fixing.", "Check again", "Status | Check | Result", "Information | Epsilon note | Only a note.");
            foreach (var language in Enum.GetValues<Locale>())
            {
                LocaleManager.Apply(language);
                string counted = KillerBench.Controls.LocalizedText.Get("Str_Results_AllGoodDetail"), plain = KillerBench.Controls.LocalizedText.Get("Str_Results_AllGoodNoCount");
                Expect(plain.Length > 5 && !plain.Contains('{') && counted.EndsWith(plain, StringComparison.Ordinal), "Without a count it is the same sentence, in " + LocaleManager.LanguageTag + ": " + plain);
            }
            LocaleManager.Apply(Locale.EnUS);

            // What was read before Stop says nothing about the rest.
            Shows(window, "a run that was stopped", Result([new("Zeta service", CheckState.Clear, "It runs.")]) with { Status = "Stopped; checks or verification may be incomplete" },
                "Nothing wrong found so far", "Printing: stopped or timed out. Review retained output before retrying.", "Check again", "Status | Check | Result", "Clear | Zeta service | It runs.");

            Shows(window, "a run that was stopped after it had found something", Result([new("Alpha service", CheckState.Attention, "It is stopped.")]) with { Status = "Stopped; checks or verification may be incomplete" },
                "1 problem found", KillerBench.Controls.LocalizedText.Get("Str_Results_CantFix") + " Stopped before the end. What isn't listed here was not checked.", "Check again", "Status | Check | Result", "Needs a look | Alpha service | It is stopped.");

            // Only a repair that ran and was proven makes it "Fixed".
            var plan = Repairs.Plan(RepairKind.PrintSpooler);
            var proven = new RepairResult("KB-PIN", RepairKind.PrintSpooler, When, "Completed", @"C:\repair.json",
                [.. plan.Steps.Select(step => new RepairStepResult(step, new ToolResult(0, "SERVICE_NAME: Spooler\nSTATE : 4 RUNNING", "", false)))]);
            Expect(Repairs.IsVerified(proven), "The repair of this example counts as proven.");
            Shows(window, "a repair that worked", Result([new("Alpha service", CheckState.Clear, "It runs.")]) with { Repairs = [proven] },
                "Fixed", "The fix ran, and the check came back clean afterward.", "Check again", "Status | Check | Result", "Clear | Alpha service | It runs.");

            WholeWords(window, 718);
            WholeWords(window, 620);
            // With a large font in a small window there is no room for it. Then what was found counts more.
            Expect(Columns(window, 385) is [_, var name, var found, var next] && found > name && found > next, "What was found has the widest column, also in a narrow table.");

            // The clock on the wall, not the one of Greenwich. The line at the top of the report says it the same way.
            var technical = new StackPanel();
            typeof(MainWindow).GetMethod("BuildTechnicalReport", Any)?.Invoke(window, [technical, Result([new("Zeta service", CheckState.Clear, "It runs.")]), null, "Printing", false]);
            Same("when the check ran", "Needs attention | " + When.ToLocalTime().ToString("g"), technical.Children.OfType<TextBlock>().ElementAtOrDefault(1)?.Text);

            // What a check of Windows answers is only there in English. In a window that speaks another language, a line above the table says so.
            SaysEnglish(window, false);
            foreach (var other in new[] { Locale.De, Locale.Ar, Locale.HeIL, Locale.FaIR, Locale.UrPK, Locale.JaJP })
            {
                LocaleManager.Apply(other);
                SaysEnglish(window, true);
            }
        }
        finally { LocaleManager.Apply(Locale.EnUS); window.Close(); application.Shutdown(); }
        if (Failures.Count > 0) throw new InvalidOperationException("FAILED:" + Environment.NewLine + string.Join(Environment.NewLine, Failures));
        Console.WriteLine("PASS: the results table has the right verdict, buttons, words and order for every state of a check.");
        return 0;
    }

    private static WorkflowResult Result(WorkflowCheck[] checks) => new(WorkflowKind.Printing, "KB-PIN", When, "Needs attention", checks, [], @"C:\journal.json");

    private static void Shows(MainWindow window, string what, WorkflowResult result, string headline, string explanation, string buttons, params string[] rows)
    {
        var host = new StackPanel();
        typeof(MainWindow).GetMethod("BuildResultsVerdict", Any)?.Invoke(window, [host, result, "Printing", false]);
        var lines = host.Children.OfType<TextBlock>().Select(text => text.Text).ToArray();
        Same(what + ", headline", headline, lines.ElementAtOrDefault(0));
        Same(what + ", explanation", explanation, lines.ElementAtOrDefault(1));
        Same(what + ", buttons", buttons, string.Join(", ", host.Children.OfType<WrapPanel>().SelectMany(panel => panel.Children.OfType<Button>()).Select(button => button.Content)));
        var table = host.Children.OfType<Grid>().Single(grid => grid.Tag is "ResultsTable");
        string[] shown = [.. table.Children.OfType<TextBlock>().GroupBy(Grid.GetRow).OrderBy(row => row.Key).Select(row => string.Join(" | ", row.OrderBy(Grid.GetColumn).Select(cell => cell.Text)))];
        Same(what + ", rows", string.Join(Environment.NewLine, rows), string.Join(Environment.NewLine, shown));
        // Pointing at a repair says what it would change.
        string[] effects = [.. result.Checks.Where(check => check.Repair is not null).Select(check => Repairs.Plan(check.Repair.GetValueOrDefault()).Effects)];
        Same(what + ", what the repair changes", string.Join(Environment.NewLine, effects), string.Join(Environment.NewLine, table.Children.OfType<TextBlock>().Select(cell => cell.ToolTip).OfType<string>()));
    }

    // Names are one long word in some languages. One that is broken in the middle looks like a mistake.
    private static void WholeWords(MainWindow window, double width)
    {
        var table = Laid(window, width);
        // A report is measured before it is in the window. Only there it gets the window's font, and letters that are whole pixels wide.
        System.Windows.Documents.TextElement.SetFontFamily(table, new System.Windows.Media.FontFamily("Verdana"));
        System.Windows.Media.TextOptions.SetTextFormattingMode(table, System.Windows.Media.TextFormattingMode.Display);
        table.UpdateLayout();
        foreach (var cell in table.Children.OfType<TextBlock>().Where(cell => Grid.GetColumn(cell) is 1 or 3))
            foreach (string word in cell.Text.Split(' '))
            {
                var alone = new TextBlock { Text = word, FontFamily = cell.FontFamily, FontSize = cell.FontSize, FontWeight = cell.FontWeight };
                System.Windows.Media.TextOptions.SetTextFormattingMode(alone, System.Windows.Media.TextFormattingMode.Display);
                alone.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Expect(alone.DesiredSize.Width <= cell.ActualWidth + 0.5, "\"" + word + "\" is broken in a table that is " + width + " wide: it needs " + alone.DesiredSize.Width + " and has " + cell.ActualWidth + ".");
            }
    }

    private static double[] Columns(MainWindow window, double width) => [.. Laid(window, width).ColumnDefinitions.Select(column => column.ActualWidth)];

    private static Grid Laid(MainWindow window, double width)
    {
        var host = new StackPanel();
        typeof(MainWindow).GetMethod("BuildResultsVerdict", Any)?.Invoke(window, [host, Result(
            [
                new("Netzwerklistendienst", CheckState.Repairable, "Der Dienst wird nicht ausgeführt, obwohl er laufen sollte. KillerBench kann ihn starten, ohne eine Einstellung zu ändern.", RepairKind.PrintSpooler),
                new("Druckwarteschlange", CheckState.Clear, "Der Dienst wird ausgeführt."), new("DNS-Client", CheckState.Clear, "Der Dienst wird ausgeführt.")
            ]), "Printing", false]);
        host.Measure(new Size(width, double.PositiveInfinity));
        host.Arrange(new Rect(0, 0, width, host.DesiredSize.Height));
        host.UpdateLayout();
        return host.Children.OfType<Grid>().Single(grid => grid.Tag is "ResultsTable");
    }

    private static void SaysEnglish(MainWindow window, bool expected)
    {
        var host = new StackPanel();
        typeof(MainWindow).GetMethod("BuildResultsVerdict", Any)?.Invoke(window, [host, Result([new("Zeta service", CheckState.Clear, "It runs.")]), "Printing", false]);
        int table = host.Children.IndexOf(host.Children.OfType<Grid>().Single(grid => grid.Tag is "ResultsTable"));
        string line = Application.Current.TryFindResource("Str_Results_InEnglish") as string ?? "";
        Expect(line.Length > 0, "There are words that say in which language the results are.");
        Expect((host.Children[table - 1] is TextBlock above && above.Text == line) == expected, "The line about English results stands above the table: " + expected + ", in " + LocaleManager.LanguageTag + ".");
        Expect(host.Children.OfType<TextBlock>().Count(text => text.Text == line) == (expected ? 1 : 0), "The line about English results stands there once at most, in " + LocaleManager.LanguageTag + ".");
    }

    private static void Same(string what, string expected, string? actual) =>
        Expect(expected == actual, what + Environment.NewLine + "  expected: " + expected + Environment.NewLine + "  shown:    " + actual);

    private static void Expect(bool condition, string message) { if (!condition) Failures.Add(message); }
}
