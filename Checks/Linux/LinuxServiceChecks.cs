using KillerBench.Engine.Core.Checks;

/// <summary>Services and startup. The samples were recorded on Ubuntu 26.04 unless a comment says otherwise.</summary>
internal static class LinuxServiceChecks
{
    private const string SystemUnits = "systemctl list-units --failed --output=json --no-pager";
    private const string PersonUnits = "systemctl --user list-units --failed --output=json --no-pager";
    private const string TwoFailed = """[{"unit":"console-getty.service","load":"loaded","active":"failed","sub":"failed","description":"Console Getty"},{"unit":"getty@tty1.service","load":"loaded","active":"failed","sub":"failed","description":"Getty on tty1"}]""";
    private const string NoUserBus = "Failed to connect to user scope bus via local transport: No such file or directory";

    internal static async Task RunAsync()
    {
        await FailedServicesAsync();
        await RestartingAsync();
        await TimersAsync();
        await SlowStartupAsync();
        await AutostartAsync();
        Console.WriteLine("PASS: Linux services and startup: each check finds its problem and stays incomplete when a part can't be read; recorded output only.");
    }

    private static async Task FailedServicesAsync()
    {
        const string Id = "services.failed";
        var failed = await LinuxSample.CheckAsync(new RecordedLinux().Answer(SystemUnits, TwoFailed).Answer(PersonUnits, "[]"), Id);
        LinuxSample.Is(failed, CheckStatus.Problem, "console-getty.service, getty@tty1.service");
        LinuxSample.Require(failed.Items is [{ Value: "console-getty.service", Detail: "Console Getty" }, { Value: "getty@tty1.service" }], "Each failed service is listed.");
        LinuxSample.Says(failed, "systemctl status console-getty.service");
        // The person's own services are asked about in another way. Handwritten: the name with a space.
        LinuxSample.Says(await LinuxSample.CheckAsync(new RecordedLinux().Answer(SystemUnits, "[]").Answer(PersonUnits, """[{"unit":"my notes.service","load":"loaded","active":"failed","sub":"failed","description":"Notes"}]"""), Id), "systemctl --user status 'my notes.service'");

        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Answer(SystemUnits, "[]").Answer(PersonUnits, "[]"), Id), CheckStatus.Healthy);

        // Recorded on Fedora 44: the system answers and the person's own services don't.
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Answer(SystemUnits, "[]").Answer(PersonUnits, "", 1, NoUserBus), Id), CheckStatus.Incomplete, NoUserBus);
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Answer(SystemUnits, TwoFailed).Answer(PersonUnits, "", 1, NoUserBus), Id), CheckStatus.Problem, "console-getty.service", NoUserBus);

        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux(), Id), CheckStatus.Incomplete, "systemctl isn't installed");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Answer(SystemUnits, "Units listed").Answer(PersonUnits, "[]"), Id), CheckStatus.Incomplete);

        // With readable logs, the last message says why. Handwritten: the message.
        var why = await LinuxSample.CheckAsync(new RecordedLinux().File("/etc/machine-id", "0123\n").File("/var/log/journal/0123/system.journal", "")
            .Answer(SystemUnits, """[{"unit":"mnt-nas.mount","load":"loaded","active":"failed","sub":"failed","description":"/mnt/nas"}]""").Answer(PersonUnits, "[]")
            .Answer("journalctl --unit=mnt-nas.mount --boot --lines=1 --output=cat --no-pager --quiet", "mount: /mnt/nas: bad option\n"), Id);
        LinuxSample.Require(why.Items is [{ Detail: "/mnt/nas. Last message: mount: /mnt/nas: bad option" }], "The last message from the log is shown: " + why.Items[0].Detail);

        // Root has no session of its own, so only the system's services count there.
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux { IsRoot = true }.Answer(SystemUnits, "[]"), Id), CheckStatus.Healthy, "system");
    }

    private static async Task RestartingAsync()
    {
        const string Id = "services.restarting", Ask = "--type=service --property=Id,NRestarts,SubState,ExecMainStartTimestampMonotonic --no-pager *.service";
        // The computer is up for 443088 seconds. The numbers of the services are handwritten in the recorded form.
        static string Service(string name, int restarts, string state, long startedSecond) => $"Id={name}\nSubState={state}\nNRestarts={restarts}\nExecMainStartTimestampMonotonic={startedSecond * 1_000_000}\n\n";
        RecordedLinux With(string services) => new RecordedLinux().File("/proc/uptime", "443088.35 6811402.03\n").Answer("systemctl show " + Ask, services).Answer("systemctl --user show " + Ask, "");

        string calm = Service("cups.service", 0, "running", 4) + Service("old-trouble.service", 12, "running", 1000) + Service("getty@tty1.service", 9, "running", 443000);
        LinuxSample.Is(await LinuxSample.CheckAsync(With(calm), Id), CheckStatus.Healthy);
        var busy = await LinuxSample.CheckAsync(With(calm + Service("minidlna.service", 41, "auto-restart", 443080) + Service("sync.service", 5, "running", 443000)), Id);
        LinuxSample.Is(busy, CheckStatus.Problem, "minidlna.service, sync.service");
        LinuxSample.Require(busy.Items[0].Detail == "Restarted 41 times", "The number of restarts is shown: " + busy.Items[0].Detail);
        LinuxSample.Says(busy, "journalctl -u minidlna.service -b");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().File("/proc/uptime", "10.0 1.0").Tool("systemctl").Answer("systemctl show " + Ask, "").Fail("systemctl --user show " + Ask, "no bus"), Id), CheckStatus.Incomplete, "no bus");
    }

    private static async Task TimersAsync()
    {
        const string Id = "services.timers", Ask = "systemctl list-timers --all --output=json --no-pager", OwnAsk = "systemctl --user list-timers --all --output=json --no-pager";
        const string Timers = """[{"next":1798062303809899,"left":1798062303809899,"last":1798018918495315,"passed":415383944512,"unit":"motd-news.timer","activates":"motd-news.service"},{"next":1798095089544737,"left":1798095089544737,"last":1798041543952637,"passed":437999840240,"unit":"apt-daily.timer","activates":"apt-daily.service"}]""";
        const string Results = "systemctl show motd-news.service apt-daily.service --property=Id,Result --no-pager";
        RecordedLinux With(string news) => new RecordedLinux().Answer(Ask, Timers).Answer(OwnAsk, "[]").Answer(Results, $"Id=motd-news.service\nResult={news}\n\nId=apt-daily.service\nResult=success\n");
        LinuxSample.Is(await LinuxSample.CheckAsync(With("success"), Id), CheckStatus.Healthy);
        var failed = await LinuxSample.CheckAsync(With("exit-code"), Id);
        LinuxSample.Is(failed, CheckStatus.Problem, "motd-news.timer");
        LinuxSample.Require(failed.Items is [{ Detail: "motd-news.service ended with: exit-code" }], "The job behind the timer is named.");
        // The log of the job says why. The timer's own log only says when.
        LinuxSample.Says(failed, "journalctl -u motd-news.service -b");

        // Two timers for one job, handwritten. systemctl shows a job again each time it is named.
        const string Two = """[{"unit":"backup-daily.timer","activates":"backup.service"},{"unit":"backup-weekly.timer","activates":"backup.service"}]""";
        RecordedLinux Shared(string how) => new RecordedLinux().Answer(Ask, Two).Answer(OwnAsk, "[]").Answer("systemctl show backup.service --property=Id,Result --no-pager", $"Id=backup.service\nResult={how}\n")
            .Answer("systemctl show backup.service backup.service --property=Id,Result --no-pager", $"Id=backup.service\nResult={how}\n\nId=backup.service\nResult={how}\n");
        LinuxSample.Is(await LinuxSample.CheckAsync(Shared("success"), Id), CheckStatus.Healthy);
        var both = await LinuxSample.CheckAsync(Shared("exit-code"), Id);
        LinuxSample.Is(both, CheckStatus.Problem, "backup-daily.timer");
        LinuxSample.Require(both.Items is [{ Value: "backup-daily.timer" }, { Value: "backup-weekly.timer" }], "Both timers of the job are listed.");
    }

    private static async Task SlowStartupAsync()
    {
        const string Id = "services.startup-time", Time = "systemd-analyze time --no-pager", Chain = "systemd-analyze critical-chain --no-pager";
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Answer(Time, "Startup finished in 1.613s (userspace) \ngraphical.target reached after 1.612s in userspace.\n"), Id), CheckStatus.Healthy, "2 seconds");
        // Handwritten after the manual: a slow computer, and one that is still starting.
        var slow = await LinuxSample.CheckAsync(new RecordedLinux().Answer(Time, "Startup finished in 12.804s (firmware) + 3.012s (loader) + 1.204s (kernel) + 2.980s (initrd) + 1min 33.504s (userspace) = 1min 53.504s \n")
            .Answer(Chain, "The time when unit became active or started is printed after the \"@\" character.\nThe time the unit took to start is printed after the \"+\" character.\n\ngraphical.target @1min 33.480s\n└─multi-user.target @1min 33.480s\n  └─nfs-client.mount @3.480s +1min 30.001s\n    └─network-online.target @3.470s\n      └─NetworkManager-wait-online.service @1.200s +2.260s\n        └─basic.target @1.100s\n"), Id);
        LinuxSample.Is(slow, CheckStatus.Problem, "98 seconds");
        LinuxSample.Require(slow.Items is [{ Value: "nfs-client.mount", Detail: "90 seconds" }, { Value: "NetworkManager-wait-online.service" }], "What the start waited for is listed, longest first.");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().Answer(Time, "", 1, "Bootup is not yet finished (org.freedesktop.systemd1.Manager.FinishTimestampMonotonic=0)."), Id), CheckStatus.Incomplete, "not yet finished");
    }

    private static async Task AutostartAsync()
    {
        const string Id = "services.autostart";
        // The first two were recorded, the others are handwritten.
        var computer = new RecordedLinux()
            .File("/etc/xdg/autostart/snap-userd-autostart.desktop", "[Desktop Entry]\nName=Snap user application autostart helper\nExec=/usr/bin/snap userd --autostart\nType=Application\n").File("/usr/bin/snap", "")
            .File("/etc/xdg/autostart/xdg-user-dirs.desktop", "[Desktop Entry]\nType=Application\nName=User folders update\nTryExec=xdg-user-dirs-update\nExec=xdg-user-dirs-update\n")
            .File("/etc/xdg/autostart/off.desktop", "[Desktop Entry]\nName=Switched off\nExec=/opt/gone/off\n")
            .File("/home/person/.config/autostart/off.desktop", "[Desktop Entry]\nName=Switched off\nExec=/opt/gone/off\nHidden=true\n")
            .File("/home/person/.config/autostart/env.desktop", "[Desktop Entry]\nName=With settings\nExec=env GDK_BACKEND=x11 \"/opt/My App/run\" --tray %U\n").File("/opt/My App/run", "");
        LinuxSample.Is(await LinuxSample.CheckAsync(computer, Id), CheckStatus.Healthy);
        // Recorded on Ubuntu 26.04: the package is gone and left its settings behind. Nobody misses this program.
        computer.File("/etc/xdg/autostart/pulseaudio.desktop", "[Desktop Entry]\nVersion=1.0\nName=PulseAudio Sound System\nExec=start-pulseaudio-x11\nTerminal=false\nType=Application\nNoDisplay=true\n");
        var left = await LinuxSample.CheckAsync(computer, Id);
        LinuxSample.Is(left, CheckStatus.Information, "PulseAudio Sound System");
        LinuxSample.Require(left.Items is [{ Detail: "start-pulseaudio-x11 isn't there. File: /etc/xdg/autostart/pulseaudio.desktop" }], "The leftover file is named.");
        computer.File("/home/person/.config/autostart/old.desktop", "[Desktop Entry]\nName[de]=Alte Wolke\nName=Old Cloud\nExec=/opt/oldcloud/client --background\n");
        var dead = await LinuxSample.CheckAsync(computer, Id);
        LinuxSample.Is(dead, CheckStatus.Problem, "Old Cloud");
        LinuxSample.Require(dead.Items is [{ Value: "/home/person/.config/autostart/old.desktop", Detail: "/opt/oldcloud/client isn't there. File: ~/.config/autostart/old.desktop" }], "The file and the missing program are named, and the person isn't.");
        LinuxSample.Is(await LinuxSample.CheckAsync(computer.Deny("/etc/xdg/autostart"), Id), CheckStatus.Problem, "Old Cloud", "Not everything could be read");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux { IsRoot = true, UserId = 0, Home = "/root" }, Id), CheckStatus.Incomplete, "without sudo");
    }
}
