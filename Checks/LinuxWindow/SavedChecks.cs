using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;
using KillerBench;
using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Linux;
using KillerBench.Services;
using KillerBench.Shell;
using static ScanChecks;

/// <summary>A finished run is still in History after KillerBench was closed, and it never passes for a new one.</summary>
internal static class SavedChecks
{
    internal static async Task RunAsync(RealWindow real)
    {
        string folder = Path.Combine(Path.GetTempPath(), "kb-reports-" + Guid.NewGuid().ToString("N"));
        var before = Desk.Current;
        try
        {
            var kept = new SavedReports(folder);
            Desk.Current = new KeepingDesk(kept) { Pace = TimeSpan.Zero };
            // From an earlier session: an area, a problem that was cut off, and a check that this version doesn't have.
            var then = new DateTimeOffset(2026, 12, 20, 9, 30, 0, TimeSpan.Zero);
            var full = new CheckResult("storage.space", "Storage", "Free space", CheckStatus.Problem, "These are almost full: /.") { Next = "Empty the trash.", Repairs = ["storage.leftovers"] };
            var closed = new CheckResult("storage.health", "Storage", "Drive health", CheckStatus.Incomplete, "Nobody could read it.");
            var problem = LinuxSymptoms.Catalog.Symptoms[0];
            kept.Save(new("area Storage", "Storage", new("Old Linux 1", then, TimeSpan.FromSeconds(2), [full, closed])) { Plan = ["storage.space", "storage.health"] });
            kept.Save(new("problem " + problem.Id, problem.Title, new("Old Linux 1", then.AddMinutes(1), TimeSpan.FromSeconds(2), [closed])) { Problem = problem.Id, Stopped = true });
            kept.Save(new("check gone.check", "A check from before", new("Old Linux 1", then.AddMinutes(2), TimeSpan.FromSeconds(2), [closed])) { Plan = ["gone.check"] });

            real.Click(real.Named<Button>("SidebarHistory"));
            await real.Until(() => Cards(real).Length >= 3, "the runs from before");
            string date = then.ToLocalTime().ToString("d");
            Same(3, Cards(real).Count(card => Name(card).Contains(date, StringComparison.Ordinal)), "runs from before with their day");
            Contains(Name(Cards(real)[0]), "A check from before", "the newest one stands first");
            Contains(Name(Cards(real)[2]), "Storage", "the oldest one stands last");
            real.Shoot("1-history");

            real.Click(Cards(real)[2]);
            await Report(real);
            string old = Texts(real);
            Contains(old, "These are almost full: /.", "what was found then");
            Contains(old, "This is a saved report. Nothing in it was checked again now.", "that it is an old one");
            Contains(old, date, "the day it ran");
            True(!old.Contains("can't fix this", StringComparison.Ordinal), "an old report doesn't say what can be repaired now: " + old);
            True(!old.Contains("Repairable",StringComparison.Ordinal), "an old report calls nothing repairable: " + old);
            var buttons = real.Named<StackPanel>("ReportContent").GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible).Select(button => button.Content as string).ToArray();
            Same("Check again", string.Join(",", buttons), "what an old report offers");
            var map = real.Named<ListBox>("SystemAreas");
            Same("NotChecked", (Row(map, "Storage").DataContext as ToolCategory)?.Tone, "Home after an old report was opened");
            real.Shoot("2-old-report");

            // Checking again makes a new report beside the old one, and that one is kept too.
            real.Click(real.Named<StackPanel>("ReportContent").GetVisualDescendants().OfType<Button>().Single(button => button.Content as string == "Check again"));
            await Report(real);
            await real.Until(() => kept.Read().Count == 4, "the new report on the disk");
            True(!Texts(real).Contains("This is a saved report", StringComparison.Ordinal), "the new report isn't an old one");
            Same("area Storage", kept.Read()[0].Key, "the newest file");
            real.Click(real.Named<Button>("SidebarHistory"));
            await real.Until(() => real.Named<ListBox>("SessionHistory").ItemCount == 1, "the new one in this session's list");
            Same(3, Cards(real).Length, "it doesn't stand under the old ones as well");

            // One that was cut off says so, and one whose check is gone can only be read.
            real.Click(Cards(real)[1]);
            await Report(real);
            Contains(Texts(real), "Nothing wrong found so far", "a run that was cut off");
            Contains(Texts(real), "Stopped before the end. What isn't listed here was not checked.", "what that means");
            real.Click(real.Named<Button>("SidebarHistory"));
            real.Settle();
            real.Click(Cards(real)[0]);
            await Report(real);
            True(!real.Named<StackPanel>("ReportContent").GetVisualDescendants().OfType<Button>().Any(button => button.IsEffectivelyVisible), "a check that is gone can't run again");

            // In another language the old report's own sentences follow.
            LocaleManager.Apply(Locale.De);
            real.Click(real.Named<Button>("SidebarHistory"));
            real.Settle();
            Contains(string.Join("\n", Cards(real).Select(Name)), "Speicher", "the area's name in German");
            LocaleManager.Apply(Locale.EnUS);

            // A folder that can't be written says so, and the report is still there to read.
            Desk.Current = new KeepingDesk(new(Path.Combine(Directory.GetFiles(folder)[0], "no"))) { Pace = TimeSpan.Zero };
            real.Click(real.Named<Button>("SidebarHome"));
            real.Click(Row(map, "Network"));
            await real.Until(() => (Row(map, "Network").DataContext as ToolCategory)?.Tone != "NotChecked", "a run that can't be kept");
        }
        finally
        {
            LocaleManager.Apply(Locale.EnUS);
            Desk.Current = before;
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    private static string Name(Control card) => AutomationProperties.GetName(card) ?? "";

    /// <summary>The cards of the first group in History.</summary>
    private static Button[] Cards(RealWindow real)
    {
        string first = KillerBench.Controls.LocalizedText.Get("Str_More_Saved"), next = KillerBench.Controls.LocalizedText.Get("Str_Guided_Title");
        var parts = real.Named<StackPanel>("HistoryMore").GetVisualDescendants().OfType<Control>().Where(part => part is TextBlock or Avalonia.Controls.Button).ToArray();
        int start = Array.FindIndex(parts, part => part is TextBlock text && text.Text == first);
        if (start < 0) return [];
        int end = Array.FindIndex(parts, start, part => part is TextBlock text && text.Text == next);
        return [.. parts[start..(end < 0 ? parts.Length : end)].OfType<Button>()];
    }

    private sealed class KeepingDesk(SavedReports kept) : DemoDesk
    {
        internal override SavedReports? Kept => kept;
    }
}
