using System.Net;
using System.Reflection;
using System.Text;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.VisualTree;
using KillerBench;
using KillerBench.Controls;
using KillerBench.Features.About;
using KillerBench.Services;
using KillerBench.Shell;
using static ScanChecks;

/// <summary>A newer version arrives the way this copy was installed. GitHub and the package manager are played, and no link is ever
/// followed here, because that would open a browser.</summary>
internal static class UpdateChecks
{
    private const string Tag = "v9.9.9";
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;

    internal static async Task RunAsync(RealWindow real)
    {
        var (ask, exists, image, start, handler) = (LinuxUpdate.Ask, LinuxUpdate.Exists, LinuxUpdate.AppImage, LinuxUpdate.Start, UpdateService.Handler);
        string folder = Directory.CreateTempSubdirectory("kb-update-").FullName;
        using var github = new PlayedGitHub();
        try
        {
            UpdateService.Handler = github;
            LinuxUpdate.Exists = _ => false;
            LinuxUpdate.Start = _ => throw new Exception("Nothing may be started here.");
            await PackagesAsync(real);
            await LooseAsync(real);
            await StartupAsync(real);
            OtherWindowUpdated();
            await AppImageAsync(real, github, folder);
            await HeldRunsAsync(real);
        }
        finally
        {
            (LinuxUpdate.Ask, LinuxUpdate.Exists, LinuxUpdate.AppImage, LinuxUpdate.Start, UpdateService.Handler) = (ask, exists, image, start, handler);
            Directory.Delete(folder, true);
        }
    }

    // ---- The ways ----

    // What a package put there belongs to the package manager, so the card gives its command and downloads nothing.
    private static async Task PackagesAsync(RealWindow real)
    {
        foreach (var (kind, manager) in new[] { (LinuxInstall.Deb, "sudo apt install --only-upgrade killerbench"), (LinuxInstall.Rpm, "sudo dnf upgrade --refresh killerbench") })
        {
            Installed(kind);
            await OfferedAsync(real, async dialog =>
            {
                string said = Said(dialog);
                Contains(said, Tag, "which version it is");
                Contains(said, "To update, run this in a terminal:", "what to do");
                Contains(said, manager, "the command for a " + kind);
                real.Shoot("u1-" + kind, dialog);
                Press(real, dialog, "Copy command");
                await Task.CompletedTask;
            });
            string copied = "";
            await real.Until(() => (copied = Clipboard(real)).Length > 0, "the command on the clipboard");
            Contains(copied, manager, "what was copied");
            True(!copied.Contains('\n'), "it is one line: " + copied);
        }
    }

    // An unpacked folder can't replace itself, and nobody knows where it came from, so it leads to the page with the downloads.
    private static async Task LooseAsync(RealWindow real)
    {
        Installed(LinuxInstall.Tarball);
        await OfferedAsync(real, async dialog =>
        {
            Contains(Said(dialog), "Download the new version from its release page.", "what to do");
            True(Buttons(dialog).Contains("Open page"), "the way there: " + string.Join(", ", Buttons(dialog)));
            real.Shoot("u2-loose", dialog);
            Press(real, dialog, "Cancel");
            await Task.CompletedTask;
        });
    }

    // Once after the start, when somebody didn't switch it off. The checks run as the demo, where nothing asks GitHub, so this window isn't one.
    private static async Task StartupAsync(RealWindow real)
    {
        Installed(LinuxInstall.Deb);
        var demo = typeof(App).GetProperty(nameof(App.DemoMode)) ?? throw new Exception("There is no DemoMode.");
        var asked = typeof(AboutController).GetField("_startupCheckStarted", Hidden) ?? throw new Exception("There is no _startupCheckStarted.");
        string? before = ThemeManager.GetSetting(AboutController.StartupCheckSetting);
        try
        {
            demo.SetValue(null, false);
            foreach (bool on in new[] { true, false })
            {
                asked.SetValue(null, false);
                var second = new MainWindow();
                try
                {
                    if (!on)
                    {
                        second.Show();
                        for (int i = 0; i < 25; i++) { real.Settle(); await Task.Delay(20); }
                        Same(0, second.OwnedWindows.Count, "questions after the start when the check is off");
                        continue;
                    }
                    await ShellChecks.InDialog(real, second.Show, async dialog =>
                    {
                        Contains(Said(dialog), "sudo apt install --only-upgrade killerbench", "the offer after the start");
                        var box = dialog.GetVisualDescendants().OfType<CheckBox>().Single(box => box.IsEffectivelyVisible);
                        real.Shoot("u3-startup", dialog);
                        real.Click(box);
                        Press(real, dialog, "Not now");
                        await Task.CompletedTask;
                    }, second);
                    Same("0", ThemeManager.GetSetting(AboutController.StartupCheckSetting), "the startup check after it was switched off in the question");
                }
                finally { second.Close(); }
            }
        }
        finally
        {
            demo.SetValue(null, true);
            ThemeManager.SetSetting(AboutController.StartupCheckSetting, before ?? "1");
        }
    }

    // With two windows open, the one that didn't install the update knows that it is there.
    private static void OtherWindowUpdated()
    {
        LinuxUpdate.AppImage = () => RealApp.StartImage;
        True(!LinuxUpdate.IsReplaced(), "the AppImage that the app was started from is still in place");
        File.WriteAllText(RealApp.StartImage, "the new one, which another window put there");
        True(LinuxUpdate.IsReplaced(), "the app knows that another window has updated its AppImage");
    }

    // An AppImage replaces itself, but only with what the Killer Tools key signed. This list has no such signature.
    private static async Task AppImageAsync(RealWindow real, PlayedGitHub github, string folder)
    {
        Installed(LinuxInstall.AppImage);
        Same("KillerBench-x86_64.AppImage", LinuxUpdate.AppImageAsset, "the name of the download");
        string image = Path.Combine(folder, "KillerBench.AppImage");
        await File.WriteAllTextAsync(image, "the old one");
        LinuxUpdate.AppImage = () => image;
        LinuxUpdate.RememberImage();

        // A repair that is running isn't cut off by an update.
        var running = typeof(MainWindow).GetField("repairRunning", Hidden) ?? throw new Exception("There is no repairRunning.");
        github.Asked.Clear();
        running.SetValue(real.Window, true);
        try
        {
            await OfferedAsync(real, async dialog => { Press(real, dialog, "Update"); await Task.CompletedTask; });
            await real.Until(() => Footer(real) == LocalizedText.Get("Str_Ui_UpdateWaits"), "the update to wait for the repair. The footer says: " + Footer(real));
        }
        finally { running.SetValue(real.Window, false); }
        True(!github.Asked.Any(address => address.Contains("/download/", StringComparison.Ordinal)), "nothing is downloaded meanwhile: " + string.Join(", ", github.Asked));

        await OfferedAsync(real, async dialog =>
        {
            Contains(Said(dialog), "The app will close and reopen automatically.", "what will happen");
            Press(real, dialog, "Update");
            await Task.CompletedTask;
        }, async () => await real.Until(() => real.Named<TextBlock>("AboutUpdateText").Text == LocalizedText.Get("Str_About_UpdateRejected"), "the card to say that it was refused"));
        True(github.Asked.Any(address => address.EndsWith($"/releases/download/{Tag}/SHA256SUMS.txt.sig", StringComparison.Ordinal)), "the signature was asked for: " + string.Join(", ", github.Asked));
        True(!github.Asked.Any(address => address.EndsWith(".AppImage", StringComparison.Ordinal)), "a list without the signature leads to no download");
        Same("KillerBench.AppImage", string.Join(", ", Directory.GetFiles(folder).Select(Path.GetFileName)), "what lies beside the old one");
        Same("the old one", await File.ReadAllTextAsync(image), "the old one");
    }

    // Between the last look and the end of the program nothing new starts, or the restart would cut it off.
    private static async Task HeldRunsAsync(RealWindow real)
    {
        var hold = (IAboutRepairHold)real.Window;
        int reports = Reports(real);
        hold.HoldRunsForUpdate(true);
        try
        {
            var home = real.Named<ListBox>("SystemAreas");
            var search = Part<ListBox>(real, "TitleSearchResults");
            foreach (var (what, act) in new (string, Func<Task>)[]
            {
                ("a part of Home", () => Do(() => real.Click(Row(home, "Storage")))),
                ("the full scan", () => Do(() => real.Click(real.Named<Button>("OverviewCheckButton")))),
                ("a check", () => Page("Clock", "Clock")),
                ("a problem", () => Page("wrong time", "The time is wrong")),
                ("a repair's look", () => Page("Turn on clock sync", "Turn on clock sync")),
            })
            {
                real.Click(real.Named<Button>("SidebarHome"));
                real.Named<TextBlock>("StatusLabel").Text = "";
                await act();
                Same(LocalizedText.Get("Str_About_UpdateDetail"), Footer(real), "the footer after " + what + " was started");
            }
            Task Do(Action click) { click(); return Task.CompletedTask; }
            async Task Page(string words, string title)
            {
                await SearchChecks.Open(real, search, words, title);
                real.Click(real.Named<Button>("MainGo"));
            }
            for (int i = 0; i < 10; i++) { real.Settle(); await Task.Delay(20); }
            Same(reports, Reports(real), "reports while the update ends the program");
        }
        finally { hold.HoldRunsForUpdate(false); }
    }

    // ---- Helpers ----

    private static void Installed(LinuxInstall kind)
    {
        LinuxUpdate.AppImage = () => null;
        LinuxUpdate.Ask = (program, _) => (kind, program) switch
        {
            (LinuxInstall.Deb, "dpkg-query") => "killerbench: /opt/KillerBench/KillerBench\n",
            (LinuxInstall.Rpm, "rpm") => "killerbench",
            _ => null
        };
    }

    /// <summary>Opens About, waits for the offer, presses it and works in the question. Then About goes away again.</summary>
    private static async Task OfferedAsync(RealWindow real, Func<Window, Task> inside, Func<Task>? after = null)
    {
        real.Click(real.Named<KillerFamily.Controls.FooterCorner>("FooterCell").VersionText);
        await real.Until(() => real.Named<Control>("AboutOverlay") is { IsVisible: true, Opacity: >= 1 } && real.Named<Button>("AboutUpdateButton").IsEffectivelyVisible, "the offer on the About card");
        await ShellChecks.InDialog(real, () => real.Click(real.Named<Button>("AboutUpdateButton")), inside);
        if (after is not null) await after();
        real.Press(Avalonia.Input.Key.Escape);
        await real.Until(() => !real.Named<Control>("AboutOverlay").IsVisible, "Esc to put About away");
    }

    private static string Said(Window dialog) => string.Join("\n", dialog.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text));
    private static string[] Buttons(Window dialog) => [.. dialog.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible).Select(button => button.Content as string ?? "")];
    private static void Press(RealWindow real, Window dialog, string name) => real.Click(dialog.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => button.IsEffectivelyVisible && button.Content as string == name)
        ?? throw new Exception("There is no button \"" + name + "\". There are: " + string.Join(", ", Buttons(dialog))));
    private static string Footer(RealWindow real) => real.Named<TextBlock>("StatusLabel").Text ?? "";
    private static int Reports(RealWindow real) => Part<ListBox>(real, "SessionHistory").ItemCount;
    private static string Clipboard(RealWindow real) => real.Window.Clipboard is { } board && board.TryGetTextAsync() is { IsCompletedSuccessfully: true, Result: { } text } ? text : "";

    /// <summary>Says that there is a newer release, and gives a checksum list that nobody signed.</summary>
    private sealed class PlayedGitHub : HttpMessageHandler
    {
        internal List<string> Asked { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            string address = request.RequestUri?.AbsoluteUri ?? "";
            lock (Asked) Asked.Add(address);
            string body = address.EndsWith("/releases/latest", StringComparison.Ordinal) ? $$"""{"tag_name":"{{Tag}}","draft":false,"prerelease":false}""" : "Version  9.9.9\n";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8), RequestMessage = request });
        }
    }
}
