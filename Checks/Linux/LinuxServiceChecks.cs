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
        Console.WriteLine("PASS: Linux services and startup: each check finds its problem and stays incomplete when a part can't be read; recorded output only.");
    }

    private static async Task FailedServicesAsync()
    {
        const string Id = "services.failed";
        var failed = await LinuxSample.CheckAsync(new RecordedLinux().Answer(SystemUnits, TwoFailed).Answer(PersonUnits, "[]"), Id);
        LinuxSample.Is(failed, CheckStatus.Problem, "console-getty.service, getty@tty1.service");
        LinuxSample.Require(failed.Items is [{ Value: "console-getty.service", Detail: "Console Getty" }, { Value: "getty@tty1.service" }] && failed.Next is not null, "Each failed service is listed, with what to do next.");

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
}
