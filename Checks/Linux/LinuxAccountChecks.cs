using KillerBench.Engine.Core.Checks;
using KillerBench.Engine.Linux;

/// <summary>The extensions in a person's browsers, and home folders whose account is gone. Both only look.</summary>
internal static class LinuxAccountChecks
{
    internal static async Task RunAsync()
    {
        await ExtensionsAsync();
        await OldHomesAsync();
        Console.WriteLine("PASS: Linux accounts: extensions are named with their browser, home folders without an account are found, and what can't be read is never called clean.");
    }

    private static async Task ExtensionsAsync()
    {
        const string Id = "packages.browser-extensions", Home = "/home/person", Chrome = Home + "/.config/google-chrome", Key = "cjpalhdlnbpafiamejdnhcphjbkeiagm";
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux(), Id), CheckStatus.NotPresent);

        // Firefox lists what comes with it as well. Only what somebody added counts, also when it is switched off.
        static string Addons(params string[] rows) => "{\"schemaVersion\":37,\"addons\":[" + string.Join(",", rows) + "]}";
        static string Addon(string name, string location = "app-profile", string type = "extension", string active = "true") =>
            $$$"""{"id":"{{{name}}}@example","location":"{{{location}}}","type":"{{{type}}}","active":{{{active}}},"defaultLocale":{"name":"{{{name}}}"}}""";
        var fox = await LinuxSample.CheckAsync(new RecordedLinux().File(Home + "/.mozilla/firefox/ab12.default/extensions.json",
            Addons(Addon("uBlock Origin"), Addon("Dark Reader", active: "false"), Addon("Form Autofill", "app-builtin"), Addon("System theme", type: "theme"))), Id);
        LinuxSample.Is(fox, CheckStatus.Information, "Firefox", "uBlock Origin", "Dark Reader");
        LinuxSample.Require(!fox.Detail.Contains("Autofill", StringComparison.Ordinal) && !fox.Detail.Contains("theme", StringComparison.Ordinal), "What comes with Firefox isn't counted: " + fox.Detail);
        LinuxSample.Require(fox.Repairs.Count == 0 && fox.Next is not null, "It only says where to remove one.");

        // The newer place of Firefox, and those of Snap and Flatpak.
        foreach (string place in new[] { "/.config/mozilla/firefox", "/snap/firefox/common/.mozilla/firefox", "/.var/app/org.mozilla.firefox/.mozilla/firefox" })
            LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().File(Home + place + "/x.default/extensions.json", Addons(Addon("One"))), Id), CheckStatus.Information, "One");

        // Chrome keeps a folder for each version, and a name can stand in a list of words.
        var chrome = await LinuxSample.CheckAsync(new RecordedLinux()
            .File(Chrome + "/Default/Extensions/" + Key + "/1.9_0/manifest.json", """{"name":"Old name","version":"1.9"}""")
            .File(Chrome + "/Default/Extensions/" + Key + "/1.10_0/manifest.json", """{"name":"__MSG_appName__","default_locale":"en","version":"1.10"}""")
            .File(Chrome + "/Default/Extensions/" + Key + "/1.10_0/_locales/en/messages.json", """{"AppName":{"message":"Picture Saver"}}""")
            .File(Chrome + "/Profile 1/Extensions/" + Key + "/1.10_0/manifest.json", """{"name":"Second one"}""")
            .File(Chrome + "/Default/Extensions/Temp/x", ""), Id);
        LinuxSample.Is(chrome, CheckStatus.Information, "Chrome", "Picture Saver", "Second one");
        LinuxSample.Require(!chrome.Detail.Contains("Old name", StringComparison.Ordinal) && chrome.Items.Count == 2, "Only the newest version counts: " + chrome.Detail);

        // Without a name the number is still better than nothing.
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().File(Chrome + "/Default/Extensions/" + Key + "/1_0/manifest.json", """{"name":"__MSG_x__","default_locale":"en"}"""), Id), CheckStatus.Information, Key);

        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().File(Home + "/.mozilla/firefox/x.default/extensions.json", Addons()), Id), CheckStatus.Healthy, "Firefox");
        // What can't be read is said, and what was found beside it still counts.
        var closed = new RecordedLinux().File(Home + "/.mozilla/firefox/x.default/extensions.json", Addons()).Deny(Home + "/.mozilla/firefox/x.default/extensions.json");
        LinuxSample.Is(await LinuxSample.CheckAsync(closed, Id), CheckStatus.Incomplete);
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux().File(Home + "/.mozilla/firefox/x.default/extensions.json", "{"), Id), CheckStatus.Incomplete);
        LinuxSample.Is(await LinuxSample.CheckAsync(closed.File(Chrome + "/Default/Extensions/" + Key + "/1_0/manifest.json", """{"name":"Beside"}"""), Id), CheckStatus.Information, "Beside", "Not everything could be read.");
        // With sudo it would look at root's browsers.
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux { IsRoot = true, UserId = 0, Home = "/root" }, Id), CheckStatus.Incomplete, "without sudo");
    }

    private static async Task OldHomesAsync()
    {
        const string Id = "system.old-homes";
        static FileFacts Owner(uint owner) => new(0, owner, default);
        static RecordedLinux Homes(string accounts = "passwd: files systemd\n") => new RecordedLinux().File("/etc/nsswitch.conf", accounts)
            .Fact("/home/person", Owner(1000)).Answer("getent passwd 1000", "person:x:1000:1000::/home/person:/bin/bash\n");
        LinuxSample.Is(await LinuxSample.CheckAsync(new RecordedLinux(), Id), CheckStatus.NotPresent);
        LinuxSample.Is(await LinuxSample.CheckAsync(Homes().Fact("/home/lost+found", Owner(0)), Id), CheckStatus.Healthy);

        var gone = await LinuxSample.CheckAsync(Homes().Fact("/home/anna", Owner(1001)).Answer("getent passwd 1001", "", 2), Id);
        LinuxSample.Is(gone, CheckStatus.Information, "/home/anna");
        LinuxSample.Require(!gone.Detail.Contains("/home/person", StringComparison.Ordinal) && gone.Repairs.Count == 0, "Only the folder without an account is named, and nothing is offered: " + gone.Detail);
        LinuxSample.Says(gone, "sudo ls -la /home/anna");

        // Where accounts come over the network, one that doesn't answer isn't a deleted one.
        LinuxSample.Is(await LinuxSample.CheckAsync(Homes("passwd: files sss\n").Fact("/home/anna", Owner(1001)).Answer("getent passwd 1001", "", 2), Id), CheckStatus.Incomplete, "/home/anna", "network");
        // A list that isn't there leaves the same doubt. openSUSE has it in another place.
        LinuxSample.Is(await LinuxSample.CheckAsync(Homes().Gone("/etc/nsswitch.conf").File("/usr/etc/nsswitch.conf", "passwd: compat\n").Fact("/home/anna", Owner(1001)).Answer("getent passwd 1001", "", 2), Id), CheckStatus.Information, "/home/anna");
        LinuxSample.Is(await LinuxSample.CheckAsync(Homes().Gone("/etc/nsswitch.conf").Fact("/home/anna", Owner(1001)).Answer("getent passwd 1001", "", 2), Id), CheckStatus.Incomplete);
        LinuxSample.Is(await LinuxSample.CheckAsync(Homes().Fact("/home/anna", Owner(1001)).Fail("getent passwd 1001", "It took too long."), Id), CheckStatus.Incomplete);
        LinuxSample.Is(await LinuxSample.CheckAsync(Homes().Deny("/home"), Id), CheckStatus.Incomplete);
    }
}
