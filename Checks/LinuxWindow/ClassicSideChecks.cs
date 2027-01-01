using Avalonia;
using Avalonia.Controls;
using KillerBench.Services;
using static ScanChecks;

/// <summary>In 98SE Home starts just below its page's top corner, wherever the page's own tabs are, and stays there when it opens. In the other
/// themes it stands at the top of its column. Checks/ClassicSideChecks.cs asks the same of the Windows window, and measures the pixels.</summary>
internal static class ClassicSideChecks
{
    internal static async Task RunAsync(RealWindow real)
    {
        var (theme, setting) = (ThemeManager.Current, ThemeManager.GetSetting);
        var home = real.Named<Button>("SidebarHome");
        var areas = real.Named<ListBox>("CategoryList");
        try
        {
            foreach (var one in new[] { Theme.SE98, Theme.Dark })
                foreach (bool title in new[] { true, false })
                    foreach (bool open in new[] { true, false })
                    {
                        ThemeManager.GetSetting = key => key == "TabsInTitleBar" ? title ? "1" : "0" : setting(key);
                        ThemeManager.Apply(one);
                        real.Settle();
                        real.Click(open ? home : areas.ContainerFromIndex(1)!);
                        await Task.Delay(400);
                        real.Settle();
                        string when = $"{one}, tabs {(title ? "in the title bar" : "in their own row")}, Home {(open ? "open" : "closed")}";
                        double top = home.TranslatePoint(default, real.Window)!.Value.Y;
                        double from = one == Theme.SE98 ? real.Named<Control>(open ? "OverviewPage" : "ToolCard").TranslatePoint(default, real.Window)!.Value.Y + (open && !title ? 29 : 4)
                            : real.Named<Control>("LeftPanel").TranslatePoint(default, real.Window)!.Value.Y;
                        real.Shoot($"side-{one}-{(title ? "title" : "row")}-{(open ? "open" : "closed")}");
                        True(Math.Abs(top - from) <= 1, $"{when}: Home starts at {from:0.#}. It starts at {top:0.#}");
                    }
        }
        finally { ThemeManager.GetSetting = setting; ThemeManager.Apply(theme); real.Settle(); }
    }
}
