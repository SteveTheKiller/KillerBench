using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using KillerBench.Controls;
using KillerBench.Services;
using KillerBench.Shell;
using static ScanChecks;

/// <summary>A tab in the title bar that would stand over the sidebar leans, so its foot is on the page, scrolled or not, and it keeps its slot in the
/// row. Checks/LeaningTabsChecks.cs asks the same of the Windows window.</summary>
internal static class LeaningTabsChecks
{
    private const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;

    internal static async Task RunAsync(RealWindow real)
    {
        var (theme, size, width, rail) = (ThemeManager.Current, new Size(real.Window.Width, real.Window.Height), real.Window.Width, RailSizes.Current);
        var open = typeof(MainWindow).GetMethod("OpenCheck", Any) ?? throw new Exception("The window opens no checks.");
        var tools = real.Named<ListBox>("CategoryList").Items.OfType<ToolCategory>().SelectMany(area => area.Tools).Take(7).ToArray();
        try
        {
            RailSizes.Choose(RailSize.Large);
            real.Window.Width = 905;
            real.Click(real.Named<ListBox>("CategoryList").ContainerFromIndex(1)!);
            real.Settle();
            foreach (var tool in tools) { open.Invoke(real.Window, [tool]); real.Settle(); }
            var tabs = real.Named<ListBox>("CheckTabs");
            var row = tabs.GetVisualDescendants().OfType<ScrollViewer>().First(part => part.Name == "CheckTabScroll");
            foreach (var one in new[] { Theme.Dark, Theme.Light })
            {
                ThemeManager.Apply(one);
                tabs.SelectedIndex = 1;
                real.Settle();
                double whole = row.Extent.Width, most = whole - row.Viewport.Width;
                True(most > 150, $"{one}: eight tabs scroll. There are {most:0} to scroll");
                foreach (double to in Enumerable.Range(0, (int)(most / 9)).Select(step => step * 9.0).Append(most).Append(70).Append(0))
                {
                    row.Offset = new Vector(to, 0);
                    real.Settle();
                    string when = $"{one}, scrolled by {to:0}";
                    Same(Math.Round(to), Math.Round(row.Offset.X), when + ": the row's place");
                    Same(Math.Round(whole), Math.Round(row.Extent.Width), when + ": the row's length");
                    Stands(real, tabs, when);
                    if (to is 0 or 70) real.Shoot($"lean-{one}-{to:0}");
                }
            }
            ThemeManager.Apply(Theme.SE98);
            real.Settle();
            True(Each(tabs).All(tab => CutTab.GetLean(tab) is null && tab.Margin.Left == 0 && Shows(tab)), "98SE: every tab stands upright in its own place");
            ThemeManager.Apply(Theme.Dark);
            real.Window.Width = 890;
            real.Settle();
            True(Each(tabs).All(tab => CutTab.GetLean(tab) is null && tab.Margin.Left == 0), "The sidebar with icons only: every tab stands upright in its own place");
        }
        finally { RailSizes.Choose(rail); ThemeManager.Apply(theme); real.Window.Width = width; real.Settle(); }
        await Task.CompletedTask;
    }

    private static bool Shows(ListBoxItem tab) => tab.GetVisualDescendants().OfType<Grid>().First(part => part.Name == "TabSpot").IsEffectivelyVisible;
    private static ListBoxItem[] Each(ListBox tabs) => [.. Enumerable.Range(0, tabs.ItemCount).Select(index => (ListBoxItem)tabs.ContainerFromIndex(index)!)];

    private static void Stands(RealWindow real, ListBox tabs, string when)
    {
        double edge = real.Named<Control>("PageEdge").TranslatePoint(default, tabs)!.Value.X;
        var each = Each(tabs);
        for (int i = 0; i < each.Length; i++)
        {
            var tab = each[i];
            double left = tab.TranslatePoint(default, tabs)!.Value.X, slot = left - tab.Margin.Left;
            string one = $"{when}: tab {i + 1}";
            if (slot >= edge - 0.01) { True(CutTab.GetLean(tab) is null && tab.Margin.Left == 0 && Shows(tab), one + " is over the page and upright"); continue; }
            if (left + tab.Bounds.Width <= edge + 0.01) { True(!Shows(tab), $"{one} is all the way over the sidebar and hidden"); continue; }
            var lean = CutTab.GetLean(tab) ?? throw new Exception($"{one} starts at {slot:0.0} over the sidebar and doesn't lean. The page starts at {edge:0.0}.");
            double foot = left + lean.Start[0].X - lean.Left;
            True(Shows(tab) && Math.Abs(foot - edge) <= 1.01, $"{one} has its foot on the page's edge, {edge:0.0}. It is at {foot:0.0}");
            if (i + 1 < each.Length) True(Math.Abs(left + tab.Bounds.Width - (each[i + 1].TranslatePoint(default, tabs)!.Value.X - each[i + 1].Margin.Left)) <= 1.01, one + " ends where the next one begins");
            if (tab.IsSelected && tab.GetVisualDescendants().OfType<TabSurfaceBorder>().First() is IOpenTab { Face: { } face })
                True(Math.Abs(face.Start.X - (lean.Start[0].X - lean.Left)) < 0.1, $"{one} is drawn for its lean. Its foot starts at {face.Start.X:0.0}");
        }
    }
}
