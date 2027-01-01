using Avalonia.Controls;
using Avalonia.Headless;
using KillerBench.Services;
using static ScanChecks;

/// <summary>The site's picture of the Linux window: Home after a full scan. Checks/DemoScreenshotChecks.cs takes the Windows ones.</summary>
internal static class SitePicture
{
    internal static async Task RunAsync(RealWindow real)
    {
        var (theme, accent, size) = (ThemeManager.Current, ThemeManager.AccentChoiceFor(Theme.Dark), (real.Window.Width, real.Window.Height));
        try
        {
            ThemeManager.ApplyAccent(Theme.Dark, Accent.Teal);
            ThemeManager.Apply(Theme.Dark);
            (real.Window.Width, real.Window.Height) = (940, 793);
            real.Window.SetRenderScaling(2);
            real.Settle();
            real.Click(real.Named<Button>("SidebarHome"));
            real.Click(real.Named<Button>("OverviewCheckButton"));
            await Report(real);
            real.Click(real.Named<Button>("SidebarHome"));
            await Task.Delay(500);
            real.Settle();
            True(real.Named<Control>("OverviewPage").IsEffectivelyVisible, "Home shows the finished scan");
            real.Shoot("17");
        }
        finally
        {
            real.Window.SetRenderScaling(1);
            (real.Window.Width, real.Window.Height) = size;
            ThemeManager.ApplyAccent(Theme.Dark, accent);
            ThemeManager.Apply(theme);
            real.Settle();
        }
    }
}
