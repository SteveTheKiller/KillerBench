using System.Buffers.Binary;
using KillerBench;
using KillerBench.Services;
using static ScanChecks;

/// <summary>The menu entry that a copy run from a folder or an AppImage keeps for itself. The desktop finds the window's icon and name through it.
/// Everything here happens in a folder of its own, never in the one of whoever runs this.</summary>
internal static class MenuEntryChecks
{
    internal static async Task RunAsync(RealWindow real)
    {
        string packaged = MenuEntry.Packaged();
        byte[] picture = MenuEntry.Picture();
        var entry = Read(packaged);
        Same("/opt/KillerBench/KillerBench", entry.GetValueOrDefault("Exec"), "what the packages' entry starts");
        Same("KillerBench,killerbench,KillerBench,Application,false", string.Join(",", new[] { "Name", "Icon", "StartupWMClass", "Type", "Terminal" }.Select(key => entry.GetValueOrDefault(key))), "what the packages' entry says");
        Same("256,256", string.Join(",", Size(picture)), "how big the icon is");

        // The same entry for a loose copy: hidden, because it would be in the menu twice, and it starts that copy.
        byte[] icon = [1, 2, 3];
        var loose = Read(MenuEntry.Text(packaged, "/home/me/KillerBench/KillerBench", icon));
        Same("true,/home/me/KillerBench/KillerBench,KillerBench", loose.GetValueOrDefault("NoDisplay") + "," + loose.GetValueOrDefault("Exec") + "," + loose.GetValueOrDefault("StartupWMClass"), "the entry of a copy in a folder");
        // The format reads \\ as one backslash before it reads the quotes, and there a backslash or a $ needs one more in front.
        Same("\"/a\\\\\\\\b/my 100%%/\\\\$k\"", Read(MenuEntry.Text(packaged, MenuEntry.Quoted("/a\\b/my 100%/$k"), icon)).GetValueOrDefault("Exec"), "a path with spaces and signs");

        string work = Directory.CreateTempSubdirectory("kb-menu-").FullName;
        try { Kept(packaged, work); }
        finally { Directory.Delete(work, true); }
        await Task.CompletedTask;
    }

    private static void Kept(string packaged, string work)
    {
        string home = Path.Combine(work, "home"), system = Path.Combine(work, "system");
        string file = Path.Combine(home, "applications", "KillerBench.desktop"), package = Path.Combine(system, "applications", "KillerBench.desktop");
        string theme = Path.Combine(home, "icons", "hicolor"), pictures = Path.Combine(theme, "256x256", "apps"), picture = Path.Combine(pictures, "killerbench.png");
        byte[] first = [1, 2, 3], second = [6, 7, 8], theirs = [4, 5];
        // Some desktops name the person's own folder among the system's too.
        void Keep(string command, byte[] icon) => MenuEntry.Keep(home, [home + "/", system], packaged, command, icon);
        string Now() => File.Exists(file) ? File.ReadAllText(file) : "";
        bool Has(byte[] bytes) => File.Exists(picture) && File.ReadAllBytes(picture).SequenceEqual(bytes);
        void Clear() { if (Directory.Exists(home)) Directory.Delete(home, true); }

        Keep("/new/KillerBench", first);
        True(Now() == MenuEntry.Text(packaged, "/new/KillerBench", first) && Has(first), "a first start writes the entry and its icon");
        Keep("/new/KillerBench", first);
        True(Now() == MenuEntry.Text(packaged, "/new/KillerBench", first) && Has(first), "a second start leaves both");
        Keep("/moved/KillerBench", first);
        True(Now() == MenuEntry.Text(packaged, "/moved/KillerBench", first), "it follows a copy that was moved");

        // GNOME looks for new icons only when the theme's own folder has changed, and shows a gear until then.
        File.Delete(picture);
        var before = new DateTime(2019, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        Directory.SetLastWriteTimeUtc(theme, before);
        Keep("/moved/KillerBench", first);
        True(Has(first) && Directory.GetLastWriteTimeUtc(theme) > before, "an icon that is gone comes back in a way GNOME notices");

        // A newer version brings its icon. One that the person chose stays, and so does an entry they made or changed.
        Keep("/moved/KillerBench", second);
        True(Has(second) && Directory.GetFileSystemEntries(pictures).Length == 1, "a newer version's icon takes the older one's place and leaves nothing beside it");
        File.WriteAllBytes(picture, theirs);
        Keep("/moved/KillerBench", first);
        True(Has(theirs), "an icon the person chose stays");
        Clear();
        foreach (string own in new[]
        {
            "[Desktop Entry]\nType=Application\nName=KillerBench\nExec=/mine/KillerBench\n",
            MenuEntry.Text(packaged, "/new/KillerBench", first).Replace("NoDisplay=true", "NoDisplay=false"),
        })
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file) ?? home);
            File.WriteAllText(file, own);
            Keep("/other/KillerBench", first);
            Same(own, Now(), "an entry the person made or changed");
        }

        // A folder of icons that can't be written to doesn't cost the entry. Here a file has its name.
        Clear();
        Directory.CreateDirectory(home);
        File.WriteAllText(Path.Combine(home, "icons"), "");
        Keep("/new/KillerBench", first);
        True(File.Exists(file), "the entry without its icon");

        // Once a package has its own, a loose copy's would take its place in the menu, so it goes. Nothing comes back beside it.
        Clear();
        Keep("/new/KillerBench", first);
        Directory.CreateDirectory(Path.GetDirectoryName(package) ?? system);
        File.WriteAllText(package, packaged);
        Keep("/opt/KillerBench/KillerBench", second);
        True(!File.Exists(file) && !File.Exists(picture), "the entry and its icon go once a package is there");
        Keep("/opt/KillerBench/KillerBench", second);
        True(!File.Exists(file) && !File.Exists(picture), "a packaged copy writes nothing");
    }

    private static Dictionary<string, string> Read(string entry)
    {
        string[] lines = [.. entry.Split('\n').Where(line => line.Length > 0)];
        Same("[Desktop Entry]", string.Join(",", lines.Where(line => line[0] == '[')), "the groups of the entry");
        True(!entry.Contains('\r'), "the entry has the line ends of Linux");
        return lines.Skip(1).ToDictionary(line => line[..line.IndexOf('=')], line => line[(line.IndexOf('=') + 1)..]);
    }

    // A PNG says its size in the first block.
    private static int[] Size(byte[] png)
    {
        Same("89504E47", Convert.ToHexString(png.AsSpan(0, 4)), "the first bytes of a PNG");
        return [BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)), BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20))];
    }
}
