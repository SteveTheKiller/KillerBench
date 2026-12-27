using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using KillerBench.Controls;
using KillerBench.Features.About;
using KillerBench.Services;

internal static class AboutUpdateIntegrationChecks
{
    internal static int Run()
    {
        IsolatedDesktop.Verify();
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        foreach (string resource in new[] { "Themes/Black.xaml", "Controls/Controls.xaml", "Strings/en-US.xaml" })
            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/KillerBench;component/" + resource, UriKind.Relative) });
        var owner = new Window { Width = 700, Height = 300, ShowInTaskbar = false };
        var signer = AboutController.ReadSigner;
        var context = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        AboutController.ReadSigner = () => (false, "fixture", "fixture");
        try
        {
            owner.Show();
            CheckAnswers(owner);
            var host = new Host(owner);
            var operations = new Operations { DownloadFailure = new UpdateVerificationException("missing checksum") };
            var controller = new AboutController(host, operations);
            controller.Show();
            Require(host.Alias == "\u200E\u201CSteve the Killer\u201D\u200E",
                "The alias must keep a quote at each end in a right-to-left window.");
            PumpUntil(() => host.UpdateVisible, "update offer");
            ConfirmUpdate(controller, owner);
            PumpUntil(() => operations.Downloads == 1 && host.UpdateEnabled, "refused update recovery");
            Require(host.Caption.Text == host.Loc("Str_About_UpdateRejected") && host.Caption.IsVisible &&
                owner.IsVisible && operations.Handoffs == 0,
                "A checksum rejection must be explained in the rendered About status, preserve the open app and restore retry without handoff.");
            foreach (string rejection in new[] { "checksum mismatch", "wrong signer", "untrusted signer" })
            {
                operations.DownloadFailure = new UpdateVerificationException(rejection);
                int before = operations.Downloads;
                ConfirmUpdate(controller, owner);
                PumpUntil(() => operations.Downloads == before + 1 && host.UpdateEnabled, rejection);
                Require(host.Caption.Text == host.Loc("Str_About_UpdateRejected") && owner.IsVisible && operations.Handoffs == 0,
                    "Every checksum or signature refusal must retain an explanation, the open app and retry controls without handoff: " + rejection);
            }
            operations.DownloadFailure = null;
            operations.HandoffFailure = new Win32Exception(5);
            ConfirmUpdate(controller, owner);
            PumpUntil(() => operations.Handoffs == 1 && host.UpdateEnabled, "failed handoff recovery");
            Require(host.Caption.Text == host.Loc("Str_About_UpdateHandoffFailed") && owner.IsVisible,
                "A denied handoff must be explained in About while the app remains open and Update is available for retry.");
            operations.HandoffFailure = new Win32Exception(1223);
            ConfirmUpdate(controller, owner);
            PumpUntil(() => operations.Handoffs == 2 && host.UpdateEnabled, "canceled elevation recovery");
            Require(host.Caption.Text == host.Loc("Str_About_UpdateElevationCanceled") && owner.IsVisible,
                "Canceled elevation must be distinguished from update rejection or a denied helper launch.");
            foreach (string locale in new[] { "de-DE", "fr-FR" })
            {
                var dictionary = new ResourceDictionary { Source = new Uri("/KillerBench;component/Strings/" + locale + ".xaml", UriKind.Relative) };
                app.Resources.MergedDictionaries.Add(dictionary);
                operations.DownloadFailure = new UpdateVerificationException("checksum mismatch");
                int before = operations.Downloads;
                ConfirmUpdate(controller, owner);
                PumpUntil(() => operations.Downloads == before + 1 && host.UpdateEnabled, locale + " refusal");
                Require(host.Caption.Text == dictionary["Str_About_UpdateRejected"] as string && owner.IsVisible,
                    "The rendered failure must use the active " + locale + " resource.");
                app.Resources.MergedDictionaries.Remove(dictionary);
            }
            operations.DownloadFailure = null;
            operations.HandoffFailure = null;
            ConfirmUpdate(controller, owner);
            PumpUntil(() => !owner.IsVisible, "successful update shutdown");
            controller.Update();
            Require(operations.Handoffs == 3 && !host.UpdateEnabled,
                "A successful verified handoff must close the app once and keep repeated update actions disabled.");
            Console.WriteLine("PASS: 16 real About update cases (7 answers to the check, 4 verification refusals, denied launch, canceled elevation, 2 translated notices and one successful handoff).");
            return 0;
        }
        finally
        {
            AboutController.ReadSigner = signer;
            SynchronizationContext.SetSynchronizationContext(context);
            owner.Close();
            app.Shutdown();
        }
    }

    // What the About card shows for each answer that GitHub can give. A check without an answer must never look like one that found nothing newer.
    private static void CheckAnswers(Window owner)
    {
        const string api = "api.github.com", page = "https://github.com/SteveTheKiller/KillerBench/releases/tag/";
        string failed = LocaleManager.Loc("Str_About_CheckFailed"), offered = string.Format(LocaleManager.Loc("Str_About_UpdateAvailable"), "v9.9.9");
        System.Net.Http.HttpResponseMessage Refused() => new(System.Net.HttpStatusCode.Forbidden);
        System.Net.Http.HttpResponseMessage Leads(string to) => new(System.Net.HttpStatusCode.Found) { Headers = { Location = new Uri(to) } };
        System.Net.Http.HttpResponseMessage Release(string tag) => new(System.Net.HttpStatusCode.OK) { Content = new System.Net.Http.StringContent($$"""{"tag_name":"{{tag}}","draft":false,"prerelease":false}""") };
        foreach (var (what, answer, shows) in new (string, Func<Uri, System.Net.Http.HttpResponseMessage>, string?)[]
        {
            ("no internet", _ => throw new System.Net.Http.HttpRequestException("offline"), failed),
            ("GitHub refusing both ways", _ => Refused(), failed),
            ("GitHub refusing, and its release page leading elsewhere", at => at.Host == api ? Refused() : Leads("https://github.com/login"), failed),
            ("GitHub refusing, and its release page leading to a newer release", at => at.Host == api ? Refused() : Leads(page + "v9.9.9"), offered),
            ("GitHub refusing, and its release page leading to this release", at => at.Host == api ? Refused() : Leads(page + "v" + AppInfo.Version), null),
            ("a newer release", _ => Release("v9.9.9"), offered),
            ("nothing newer", _ => Release("v0.0.1"), null),
        })
        {
            var github = new PlayedGitHub(answer);
            var before = UpdateService.Handler;
            UpdateService.Handler = github;
            try
            {
                var host = new Host(owner);
                var controller = new AboutController(host);
                controller.Show();
                if (shows is not null) PumpUntil(() => host.UpdateVisible, what);
                else
                {
                    PumpUntil(() => github.Asked > 0, what);
                    var still = Stopwatch.StartNew();
                    PumpUntil(() => still.ElapsedMilliseconds > 300, what);
                }
                Require(host.UpdateVisible == (shows is not null) && (shows is null || host.Caption.Text == shows), $"With {what}, About shows \"{(host.UpdateVisible ? host.Caption.Text : "")}\" and not \"{shows}\".");
                Require(shows is null || host.UpdateEnabled == (shows == offered), $"With {what}, there is an update to press only when one is offered.");
            }
            finally { UpdateService.Handler = before; }
        }
    }

    private sealed class PlayedGitHub(Func<Uri, System.Net.Http.HttpResponseMessage> answer) : System.Net.Http.HttpMessageHandler
    {
        internal volatile int Asked;
        protected override Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage request, CancellationToken cancel)
        {
            Interlocked.Increment(ref Asked);
            return Task.FromResult(answer(request.RequestUri!));
        }
    }

    private static void ConfirmUpdate(AboutController controller, Window owner)
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(10) };
        var elapsed = Stopwatch.StartNew();
        bool confirmed = false;
        timer.Tick += (_, _) =>
        {
            var dialog = owner.OwnedWindows.OfType<ConfirmDialog>().SingleOrDefault();
            if (dialog?.FindName("OkButton") is Button { IsVisible: true, IsEnabled: true } button)
            {
                confirmed = true;
                timer.Stop();
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            else if (elapsed.Elapsed > TimeSpan.FromSeconds(5))
            {
                timer.Stop();
                dialog?.Close();
            }
        };
        timer.Start();
        try { controller.Update(); }
        finally { timer.Stop(); }
        Require(confirmed, "The real update confirmation must become ready within five seconds.");
    }

    private static void PumpUntil(Func<bool> condition, string stage)
    {
        var elapsed = Stopwatch.StartNew();
        while (!condition())
        {
            if (elapsed.Elapsed > TimeSpan.FromSeconds(5)) throw new TimeoutException(stage);
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
            Thread.Sleep(1);
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private sealed class Operations : IAboutUpdateOperations
    {
        internal Exception? DownloadFailure;
        internal Exception? HandoffFailure;
        internal int Downloads, Handoffs;
        public Task<string?> CheckAsync(Version? current) => Task.FromResult<string?>("v9.9.9");
        public Task<string> DownloadAsync(string tag)
        {
            Downloads++;
            return DownloadFailure is null ? Task.FromResult("verified-fixture.exe") : Task.FromException<string>(DownloadFailure);
        }
        public void StartSwap(string path, string version)
        {
            Interlocked.Increment(ref Handoffs);
            if (HandoffFailure is not null) throw HandoffFailure;
        }
    }

    private sealed class Host : IAboutHost
    {
        internal readonly TextBlock Caption = new() { TextWrapping = TextWrapping.Wrap };
        private readonly Button retry = new() { Content = "Update" };
        internal Host(Window owner)
        {
            Window = owner;
            var body = new StackPanel { Margin = new Thickness(20) };
            body.Children.Add(Caption);
            body.Children.Add(retry);
            owner.Content = body;
        }
        public Window Window { get; }
        public string Loc(string key) => LocaleManager.Loc(key);
        public void SetStatus(string text) { }
        public string Version { private get; set; } = "";
        public string ReleaseDate { private get; set; } = "";
        public string Publisher { private get; set; } = "";
        public string Alias { get; set; } = "";
        public bool AliasVisible { private get; set; }
        public string Thumbprint { private get; set; } = "";
        public string Sha256 { private get; set; } = "";
        public string UpdateText { set => Caption.Text = value; }
        public bool UpdateVisible { get; set; }
        public bool UpdateEnabled { get => retry.IsEnabled; set => retry.IsEnabled = value; }
        public bool StartupUpdateCheck { private get; set; }
        public void ShowCard() => Window.UpdateLayout();
    }
}
