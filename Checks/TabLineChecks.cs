using System.IO;
using System.Windows;
using System.Windows.Controls;
using KillerBench.Engine.Workflows;
using KillerBench.Services;
using KillerBench.Shell;
using static BenchWindow;

/// <summary>In the title bar a tab's icon, name and X stand as high as the app's name does, in the bar that has room over and under that name.
/// In a row of their own, and in 98SE, a tab keeps its padding. With TITLE_TABS_OUT set, a picture of each one goes there.</summary>
internal static class TabLineChecks
{
    internal static int Run()
    {
        using var desk = new FakeDesk { Elevated = true };
        return BenchWindow.Run(desk, window =>
        {
            Named<ListBox>(window, "WorkspaceNavigation").SelectedIndex = 1;
            foreach (var kind in new[] { WorkflowKind.WindowsUpdate, WorkflowKind.Network }) { Invoke(window, "OpenCheck", kind); Pump(150); }
            var setting = ThemeManager.GetSetting;
            try
            {
                foreach (var (theme, title) in new[] { (Theme.Dark, true), (Theme.Light, true), (Theme.SE98, true), (Theme.SE98, false), (Theme.Dark, false) })
                {
                    ThemeManager.Apply(theme);
                    ThemeManager.GetSetting = key => key == "TabsInTitleBar" ? title ? "1" : "0" : setting(key);
                    Invoke(window, "FitTitleTabs");
                    Pump(400);
                    string name = $"{theme}, tabs {(title ? "in the title bar" : "in their own row")}";
                    var content = Find<DockPanel>(Named<ListBox>(window, "CheckTabs")).First(panel => panel.IsVisible && Find<TextBlock>(panel).Any(text => text.Name == "TabTitle"));
                    var names = Find<TextBlock>(Named<ListBox>(window, "CheckTabs")).Where(text => text.Name == "TabTitle").Select(text => text.TranslatePoint(new Point(0, text.BaselineOffset), window).Y.ToString("0.##")).Distinct();
                    Expect(names.Count() == 1, $"{name}: the names of all tabs stand on one line. They stand on {string.Join(" and ", names)}.");
                    bool room = title && theme != Theme.SE98;
                    Same(name + ": the room under what is in a tab", room ? "3" : "1", content.Margin.Bottom.ToString());
                    // 98SE: larger symbols in the bar, the name to match, and the icon fills the 27 with 2 over and under it.
                    Same(name + ": the symbol on a tab", title && theme == Theme.SE98 ? "18" : "14", Find<TextBlock>(content).First(one => one.Name == "TabIcon").FontSize.ToString());
                    if (theme == Theme.SE98)
                    {
                        Same(name + ": the app's name", "14", Find<TextBlock>(Named<StackPanel>(window, "LogoBar")).Single(one => one.Text == "KillerBench").FontSize.ToString());
                        Same(name + ": the app's icon", "23", Named<FrameworkElement>(window, "TitlebarIcon").ActualHeight.ToString());
                    }
                    if (room)
                    {
                        var text = Find<TextBlock>(content).First(one => one.Name == "TabTitle");
                        var mark = Named<KillerBench.Controls.AppMark>(window, "TitleMark");
                        double tab = text.TranslatePoint(new Point(0, text.BaselineOffset), window).Y;
                        double app = Middle(window, mark) + KillerBench.Controls.AppMark.Art!.Baseline - KillerBench.Controls.AppMark.Art.Middle;
                        Expect(Math.Abs(tab - app) <= 0.5, $"{name}: a tab's name stands as high as the app's name. Its letters stand on {tab:0.##}, the app's on {app:0.##}.");
                    }
                    if (Environment.GetEnvironmentVariable("TITLE_TABS_OUT") is { Length: > 0 } folder) TitleTabsChecks.Save(window, Path.Combine(folder, $"line-{theme}-{title}.png"));
                }
            }
            finally { ThemeManager.GetSetting = setting; ThemeManager.Apply(Theme.Dark); }
        }, "In the title bar a tab's name stands as high as the app's name.");
    }

    private static double Middle(MainWindow window, FrameworkElement part) => part.TranslatePoint(new Point(0, part.ActualHeight / 2), window).Y;
}
