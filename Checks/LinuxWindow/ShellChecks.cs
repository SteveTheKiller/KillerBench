using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KillerBench;
using KillerBench.Controls;
using KillerBench.Services;
using KillerBench.Shell;
using static ScanChecks;
using Pick = KillerBench.Controls.FileDialog;

/// <summary>What stands around the pages: the keys, the menus of the sidebar, About, App Settings, the title bar, and saving through the picker.</summary>
internal static class ShellChecks
{
    internal static async Task RunAsync(RealWindow real)
    {
        await KeysAsync(real);
        await AboutAsync(real);
        await WhatsNewAsync(real);
        await TitleBarAsync(real);
        await MenusAsync(real);
        await TipsAsync(real);
        await SettingsAsync(real);
        await SavingAsync(real);
    }

    // ---- About ----

    // It says who made the app. A Linux program has no certificate inside, so nothing may sound as if one were broken.
    private static async Task AboutAsync(RealWindow real)
    {
        real.Click(real.Named<KillerFamily.Controls.FooterCorner>("FooterCell").VersionText);
        await real.Until(() => Named(real, "AboutOverlay").IsVisible && real.Named<TextBlock>("AboutSha256Block").Text?.Length == 64 && real.Named<TextBlock>("AboutPublisherBlock").Text != LocalizedText.Get("Str_About_Computing"), "the About card");
        string said = string.Join("\n", Named(real, "AboutOverlay").GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible)
            .Select(text => text.Inlines is { Count: > 0 } parts ? string.Concat(parts.OfType<Avalonia.Controls.Documents.Run>().Select(run => run.Text)) : text.Text));
        Contains(said, "workbench for Windows and Linux", "what the app is");
        Contains(said, AppInfo.SignerName, "who made it");
        Contains(said, AppInfo.AkaName, "the name everybody knows");
        True(!said.Contains("not signed", StringComparison.Ordinal), "nothing about a signature: " + said);
        real.Shoot("s1-about");
        real.Press(Key.Escape);
        await real.Until(() => !Named(real, "AboutOverlay").IsVisible, "Esc to put About away");
    }

    // What's new comes by itself after an update. The checks run as the demo, where it stays away, so it is opened here with this version's notes.
    private static async Task WhatsNewAsync(RealWindow real)
    {
        var notes = ReleaseNotes.LoadEmbedded(typeof(MainWindow).Assembly, AppInfo.Version) ?? throw new Exception("There are no notes for " + AppInfo.Version + " in the program.");
        var show = typeof(MainWindow).GetMethod("ShowWhatsNew", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic) ?? throw new Exception("There is no ShowWhatsNew.");
        show.Invoke(real.Window, [notes]);
        await real.Until(() => Named(real, "WhatsNewOverlay") is { IsVisible: true, Opacity: >= 1 }, "the What's new card");
        True(real.Named<Panel>("WhatsNewList").Children.Count > 3, "it lists what is new");
        real.Shoot("s15-whats-new");
        real.Press(Key.Escape);
        await real.Until(() => !Named(real, "WhatsNewOverlay").IsVisible, "Esc to put What's new away");
    }

    // ---- The title bar ----

    // No desktop draws a title bar for this window, so everything that one can do is in the app: the double click, the card with Move, Size and
    // Close on a right click and on Alt+Space, and the corner that sizes the window.
    private static async Task TitleBarAsync(RealWindow real)
    {
        var window = real.Window;
        var empty = new Point(420, 14);
        // The second one is somewhere else, or it would be the third and fourth click of the first.
        void Double(Point at) { foreach (int _ in new[] { 1, 2 }) { window.MouseDown(at, MouseButton.Left); window.MouseUp(at, MouseButton.Left); } real.Settle(); }
        Double(empty);
        Same(WindowState.Maximized, window.WindowState, "the window after a double click on the title bar");
        Double(new Point(560, 14));
        Same(WindowState.Normal, window.WindowState, "the window after a second double click");
        real.Click(real.Named<Button>("MaximizeButton"));
        Same(WindowState.Maximized, window.WindowState, "the window after its maximize button");

        Button Tile(string name) => RealWindow.Shown<Button>().FirstOrDefault(tile => tile.FindAncestorOfType<ContextMenu>() is not null && AutomationProperties.GetName(tile) is { } said && said.StartsWith(name, StringComparison.Ordinal)) ?? throw new Exception("The window's card has no " + name + ".");
        bool Open() => RealWindow.Shown<ContextMenu>().Any();
        void Right(Point at) { window.MouseDown(at, MouseButton.Right); window.MouseUp(at, MouseButton.Right); real.Settle(); }
        Right(empty);
        await real.Until(Open, "the window's card on a right click");
        True(Tile("Restore").IsEnabled && Tile("Minimize").IsEnabled && Tile("Close").IsEnabled, "what a window that fills the screen can do");
        True(!Tile("Move").IsEnabled && !Tile("Size").IsEnabled, "what it can't do");
        real.Click(Tile("Restore"));
        await real.Until(() => window.WindowState == WindowState.Normal && !Open(), "the window at its own size");

        // The card's switch puts the page's tabs into a row of their own and back.
        foreach (string home in new[] { "CheckTabRow", "CaptionBar" })
        {
            Right(empty);
            await real.Until(Open, "the card with the switch for the tabs");
            real.Click(Tile("Tabs in title bar"));
            await real.Until(() => !Open() && Named(real, "CheckTabHost").Parent == Named(real, home), "the tabs in " + home);
        }

        // With the keyboard: the first tile has the focus, so the arrows and Enter work. Esc puts the card away.
        real.Press(Key.Space, RawInputModifiers.Alt);
        await real.Until(Open, "the window's card on Alt+Space");
        await real.Until(() => Tile("Minimize").IsFocused, "the first tile to have the focus");
        real.Shoot("s7-window-card", Tile("Minimize"));
        Press(TopLevel.GetTopLevel(Tile("Minimize")) ?? window, Key.Escape);
        await real.Until(() => !Open(), "Esc to put the card away");

        // Move and Size take hold at the next press, because a desktop only allows both while a button is held.
        foreach (string what in new[] { "Move", "Size" })
        {
            Right(empty);
            await real.Until(Open, "the card for " + what);
            real.Click(Tile(what));
            await real.Until(() => !Open() && window.IsSet(InputElement.CursorProperty), "the pointer that says " + what);
            if (what == "Move") real.Press(Key.Escape); else { window.MouseDown(new Point(600, 400), MouseButton.Left); window.MouseUp(new Point(600, 400), MouseButton.Left); }
            real.Settle();
            True(!window.IsSet(InputElement.CursorProperty), what + " is over after " + (what == "Move" ? "Esc" : "a press"));
        }
        // The search box has a menu of its own.
        Right(real.Named<TextBox>("TitleSearchBox").TranslatePoint(new Point(60, 8), window) ?? default);
        await real.Until(Open, "the text box's card");
        True(!RealWindow.Shown<Button>().Any(tile => AutomationProperties.GetName(tile)?.StartsWith("Minimize", StringComparison.Ordinal) == true && tile.FindAncestorOfType<ContextMenu>() is not null), "a right click in the search is about its text");
        real.Shoot("s8-text-card", RealWindow.Shown<ContextMenu>().First());
        real.Press(Key.Escape);
        await real.Until(() => !Open(), "the text box's card to go away");

        var grip = Named(real, "ResizeGrip");
        var corner = grip.TranslatePoint(new Rect(grip.Bounds.Size).Center, window) ?? default;
        True(window.InputHitTest(corner) is Visual hit && (hit == grip || grip.IsVisualAncestorOf(hit)), "the dots in the corner can be grabbed");
        True(grip.Cursor is not null, "the pointer over the dots says that they size the window");
        // Every edge sizes the window, as on Windows, also where the title bar is. A pointer that shows it is what the drag starts from.
        double wide = window.Bounds.Width, high = window.Bounds.Height;
        foreach (var (where, at, cursor) in new[]
        {
            ("right", new Point(wide - 3, high / 2), KillerFamily.Compat.Cursors.SizeWE), ("left", new Point(2, high / 2), KillerFamily.Compat.Cursors.SizeWE),
            ("top", new Point(wide / 2, 2), KillerFamily.Compat.Cursors.SizeNS), ("bottom", new Point(wide / 2, high - 3), KillerFamily.Compat.Cursors.SizeNS),
            ("top left", new Point(2, 2), KillerFamily.Compat.Cursors.SizeNWSE), ("bottom left", new Point(2, high - 3), KillerFamily.Compat.Cursors.SizeNESW)
        })
        {
            Avalonia.Headless.HeadlessWindowExtensions.MouseMove(window, at);
            True(window.Cursor == cursor, "the pointer shows that the " + where + " edge sizes the window");
        }
        Avalonia.Headless.HeadlessWindowExtensions.MouseMove(window, new Point(wide / 2, high / 2));
        True(!window.IsSet(Avalonia.Input.InputElement.CursorProperty), "the pointer is an ordinary one again inside");
        window.WindowState = WindowState.Maximized; real.Settle();
        corner = grip.TranslatePoint(new Rect(grip.Bounds.Size).Center, window) ?? default;
        True(grip.IsEffectivelyVisible && window.InputHitTest(corner) is Visual behind && behind != grip && !grip.IsVisualAncestorOf(behind), "the corner of a window that fills the screen can't be pulled");
        window.WindowState = WindowState.Normal; real.Settle();
    }

    // ---- The sidebar's menus ----

    /// <summary>Rests on a button until its tooltip is there, and says where the pointer and the tooltip are.</summary>
    private static async Task<(Point Pointer, Rect Tip)> RestAsync(RealWindow real, Button on)
    {
        real.Window.MouseMove(new Point(600, 300));
        await real.Until(() => !RealWindow.Shown<ToolTip>().Any(), "the last tooltip to go");
        var at = on.TranslatePoint(new Rect(on.Bounds.Size).Center, real.Window) ?? throw new Exception(on.Name + " has no place in the window.");
        real.Window.MouseMove(at);
        await real.Until(() => ToolTip.GetIsOpen(on) && RealWindow.Shown<ToolTip>().Any(), "the tooltip of " + on.Name);
        var tip = RealWindow.Shown<ToolTip>().Single();
        return (at, new Rect(tip.TranslatePoint(default, real.Window) ?? throw new Exception("The tooltip of " + on.Name + " has no place in the window."), tip.Bounds.Size));
    }

    /// <summary>A tooltip stands below the pointer, or above it where there is no room, and never over the button it belongs to,
    /// because it would take the press that is meant for the button.</summary>
    private static async Task TipsAsync(RealWindow real)
    {
        const RawInputModifiers Zoom = RawInputModifiers.Control | RawInputModifiers.Shift;
        double first = 0;
        foreach (int steps in new[] { 0, 4 })
        {
            for (int i = 0; i < steps; i++) real.Press(Key.OemPlus, Zoom);
            string size = Preferences.Get("AppScale") + " of its size: ";
            var (pointer, tip) = await RestAsync(real, real.Named<Button>("SidebarHome"));
            real.Shoot("tip-" + steps, RealWindow.Shown<ToolTip>().Single());
            if (steps == 0) first = tip.Width;
            True(Math.Abs(tip.Width / first - (1 + steps * 0.05)) < 0.03, size + $"Home's tooltip has the app's size. It is {tip.Width:0.#} wide, and {first:0.#} at 100%");
            True(tip.Top > pointer.Y, size + "Home's tooltip is below the pointer. Pointer " + pointer + ", tooltip " + tip);
            foreach (string name in new[] { "ActivityButton", "ShortcutButton", "LangButton", "ThemeButton", "SettingsButton" })
            {
                (pointer, tip) = await RestAsync(real, real.Named<Button>(name));
                True(tip.Bottom < pointer.Y, size + "the tooltip of " + name + " is above the pointer. Pointer " + pointer + ", tooltip " + tip);
            }
            real.Press(Key.D0, Zoom);
        }
        real.Window.MouseMove(new Point(600, 300));
        await real.Until(() => !RealWindow.Shown<ToolTip>().Any(), "the last tooltip to go");
    }

    private static async Task MenusAsync(RealWindow real)
    {
        T[] Items<T>() where T : Control => [.. RealWindow.Shown<T>().Where(item => item.FindAncestorOfType<ContextMenu>() is not null)];
        string Home() => real.Named<Button>("SidebarHome").GetVisualDescendants().OfType<TextBlock>().Last().Text ?? "";
        async Task Away() { Press(RealWindow.Shown<ContextMenu>().Select(menu => TopLevel.GetTopLevel(menu)).First() ?? real.Window, Key.Escape); await real.Until(() => !RealWindow.Shown<ContextMenu>().Any(), "a menu to go away"); }

        // A language shows at once, the menu stays open so that two can be compared, and the window turns for those that read from the right.
        var results = Part<Avalonia.Controls.Primitives.Popup>(real, "TitleSearchPopup");
        real.Named<TextBox>("TitleSearchBox").Text = "sound";
        await real.Until(() => results.IsOpen, "the search");
        real.Press(Key.Escape);
        await real.Until(() => !results.IsOpen, "the search to go away");
        // The button's tooltip is open when it is pressed, as it is for somebody who rests on it first.
        await RestAsync(real, real.Named<Button>("LangButton"));
        real.Click(real.Named<Button>("LangButton"));
        await real.Until(() => Items<RadioButton>().Length > 0, "the languages");
        Same(30, Items<RadioButton>().Length, "languages");
        real.Shoot("s9-languages", Items<RadioButton>()[0]);
        RadioButton Language(Locale locale) => Items<RadioButton>().Single(item => item.Tag is Locale tag && tag == locale);
        string english = Home();
        real.Click(Language(Locale.De));
        True(Home() != english, "Home in German: " + Home());
        True(Items<RadioButton>().Length == 30, "the languages stay open");
        real.Click(Language(Locale.Ar));
        Same(Avalonia.Media.FlowDirection.RightToLeft, real.Named<Control>("ContentPane").FlowDirection, "the window's direction in Arabic");
        await real.Until(() => Items<RadioButton>().Length == 30, "the languages after the window turned");
        // Words that still stand in the search box don't bring its list back.
        await Task.Delay(500);
        real.Settle();
        True(!results.IsOpen, "the search stays closed when the language changes");
        real.Named<TextBox>("TitleSearchBox").Text = "";
        real.Settle();
        real.Shoot("s10-arabic");
        // The dots are at the bottom left now, and what is pulled is the corner under the pointer.
        var grip = Named(real, "ResizeGrip");
        True(grip.TranslatePoint(default, real.Window) is { X: < 40 }, "the dots are at the bottom left");
        True(grip.Cursor == KillerFamily.Compat.Cursors.SizeNESW, "the pointer over the dots points to the bottom left");
        Same(WindowEdge.West, Sized(real, new Point(100, 400)), "what Alt and the right button pull on the left side of a mirrored window");
        real.Click(Language(Locale.EnUS));
        True(grip.Cursor == KillerFamily.Compat.Cursors.SizeNWSE, "the pointer over the dots points to the bottom right again");
        Same(WindowEdge.West, Sized(real, new Point(100, 400)), "what Alt and the right button pull on the left side");
        Same(english, Home(), "Home in English again");
        Same(Avalonia.Media.FlowDirection.LeftToRight, real.Named<Control>("ContentPane").FlowDirection, "the window's direction in English");
        await Away();

        real.Click(real.Named<Button>("ThemeButton"));
        await real.Until(() => Items<RadioButton>().Length > 0, "the themes");
        Same(15, Items<RadioButton>().Length, "themes");
        await real.Until(() => RealWindow.Shown<ContextMenu>().First().Opacity >= 1, "the menu to fade in");
        real.Shoot("s11-themes", Items<RadioButton>()[0]);
        foreach (var theme in new[] { Theme.Light, Theme.SE98, Theme.Dark })
        {
            real.Click(Items<RadioButton>().Single(item => item.Tag as string == theme.ToString()));
            Same(theme, ThemeManager.Current, "the theme after its row was clicked");
        }
        var accent = Items<CutFace>().Single(dot => dot.Name == "AccentStripDot5");
        real.Click(accent);
        Same(accent.Tag, ThemeManager.AccentChoiceFor(Theme.Dark), "the accent after its color was clicked");
        True(accent.Stands, "an accent to pick has raised edges");
        real.Shoot("s11-accents", accent);
        real.Click(Items<CutFace>().Single(dot => dot.Name == "AccentStripDot2"));
        Same(Accent.Yellow, ThemeManager.AccentChoiceFor(Theme.Dark), "yellow again");

        // The last switch changes the picker's icons at once. A picture that is missing from the app would show as the desktop's, without an error.
        string? Folder() => PixelArt.NameOf(ShellIcons.Small("/tmp/some folder", true));
        var killerIcons = Items<CheckBox>().Last();
        Same("Killer icons", killerIcons.Content as string, "the last switch");
        Same(LocalizedText.Get("Str_Theme_KillerIconsLinux"), ToolTip.GetTip(killerIcons) as string, "what it says it does");
        Same("folder_icon", Folder(), "a folder's icon at first");
        real.Click(killerIcons);
        Same((string?)null, Folder(), "a folder's Killer icon after they were turned off");
        real.Click(killerIcons);
        Same("folder_icon", Folder(), "a folder's icon after they were turned on again");
        await Away();

        // A second click on a button closes its menu, and the next one opens it again.
        foreach (string name in new[] { "ThemeButton", "LangButton" })
        {
            bool Shown() => RealWindow.Shown<ContextMenu>().Any();
            foreach (bool open in new[] { true, false, true, false })
            {
                real.Click(real.Named<Button>(name));
                await Task.Delay(300);
                real.Settle();
                True(Shown() == open, name + ": the menu is " + (open ? "open" : "closed") + " after this click");
            }
            if (Shown()) await Away();
        }

        // A right click on an empty part of the sidebar has the look of its tabs.
        var side = Named(real, "LeftPanel");
        var at = side.TranslatePoint(new Point(side.Bounds.Width / 2, side.Bounds.Height * .7), real.Window) ?? default;
        real.Window.MouseDown(at, MouseButton.Right); real.Window.MouseUp(at, MouseButton.Right); real.Settle();
        await real.Until(() => Items<Button>().Length > 0, "the look of the sidebar");
        real.Shoot("s12-sidebar-card", Items<Button>()[0]);
        real.Click(Items<Button>().First(tile => AutomationProperties.GetName(tile)?.StartsWith(LocalizedText.Get("Str_Toolbar_TextNone"), StringComparison.Ordinal) == true));
        Same("None", Preferences.Get("ToolbarLabels"), "the sidebar's look after its tile");
        if (RealWindow.Shown<ContextMenu>().Any()) await Away();
        real.Press(Key.D4, RawInputModifiers.Control | RawInputModifiers.Shift);

        // One on an app button without a picker of its own has the three sizes of those buttons.
        var button = real.Named<Button>("SettingsButton");
        Same("terminal, help, language, palette, settings", string.Join(", ", real.Named<StackPanel>("RailButtons").GetVisualDescendants().OfType<KillerFamily.Controls.CutIcon>().Select(icon => icon.Drawn ?? "a glyph")), "the app buttons' icons");
        // Small is 24 around the Killer icons, whose smallest size is 20.
        foreach (var (size, wide) in new[] { ("Small", 24.0), ("Large", 36.0), ("Small", 24.0), ("Medium", 28.0) })
        {
            var spot = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), real.Window) ?? default;
            real.Window.MouseDown(spot, MouseButton.Right); real.Window.MouseUp(spot, MouseButton.Right); real.Settle();
            await real.Until(() => Items<Button>().Length == 3, "the sizes of the app buttons");
            real.Shoot("s13-rail-card-" + size, Items<Button>()[0]);
            real.Click(Items<Button>().First(tile => AutomationProperties.GetName(tile)?.StartsWith(LocalizedText.Get("Str_Rail_" + size), StringComparison.Ordinal) == true));
            Same(size, Preferences.Get("RailSize"), "the size after its tile");
            Same(wide, button.Bounds.Width, "an app button's width at " + size);
            if (RealWindow.Shown<ContextMenu>().Any()) await Away();
            // All of it can be pressed, up to its corners. A scroller that kept the last size cut the last button off.
            foreach (var corner in new[] { new Point(1, 1), new Point(wide - 1, wide - 1) })
                True(real.Window.InputHitTest(button.TranslatePoint(corner, real.Window) ?? default) is Visual hit && (hit == button || button.IsVisualAncestorOf(hit)), $"the last app button is whole at {size}, also at {corner}");
            real.Shoot("s13-rail-" + size);
        }
    }

    // ---- Keys ----

    // Every key that F1 lists does what the list says, and a key that is added to the list needs a line here.
    private static async Task KeysAsync(RealWindow real)
    {
        const RawInputModifiers Ctrl = RawInputModifiers.Control, Shift = RawInputModifiers.Shift, Alt = RawInputModifiers.Alt;
        var window = real.Window;
        var pages = real.Named<ListBox>("WorkspaceNavigation");
        real.Click(real.Named<Button>("SidebarHome"));
        real.Click(real.Named<Button>("OverviewCheckButton"));
        await Report(real);

        void Page(Key key, int page) { pages.SelectedIndex = (page + 1) % 3; real.Settle(); real.Press(key, Ctrl); Same(page, pages.SelectedIndex, "the page after Ctrl+" + (page + 1)); }
        void Label(Key key, string kind) { real.Press(key, Ctrl | Shift); Same(kind, Preferences.Get("ToolbarLabels"), "the sidebar's look after " + key); }
        // The area's tab and two checks, with this one open.
        var tabs = real.Named<ListBox>("CheckTabs");
        void Tabs(int open)
        {
            System.Reflection.MethodInfo Own(string name) => typeof(KillerBench.Shell.MainWindow).GetMethod(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic) ?? throw new Exception("The window has no " + name + ".");
            var check = Own("OpenCheck");
            // Earlier checks leave tabs open.
            foreach (var tab in tabs.Items.OfType<object>().Skip(1).ToArray()) { Own("RemoveCheckTab").Invoke(window, [tab]); real.Settle(); }
            foreach (var tool in real.Named<ListBox>("CategoryList").Items.OfType<ToolCategory>().SelectMany(area => area.Tools).Take(2)) { check.Invoke(window, [tool]); real.Settle(); }
            Same(3, tabs.ItemCount, "the open tabs");
            pages.SelectedIndex = 1; real.Settle();
            tabs.SelectedIndex = open; real.Settle();
            True(tabs.IsVisible, "the tabs are to be seen");
        }
        async Task Menu(Key key, int rows, string what)
        {
            int Rows() => RealWindow.Shown<RadioButton>().Count(row => row.FindAncestorOfType<ContextMenu>() is not null);
            real.Press(key, Alt | Shift);
            await real.Until(() => Rows() > 0, "the menu with the " + what);
            Same(rows, Rows(), what);
            Press(RealWindow.Shown<ContextMenu>().Select(menu => TopLevel.GetTopLevel(menu)).First() ?? window, Key.Escape);
            await real.Until(() => !RealWindow.Shown<ContextMenu>().Any(), "the menu to go away");
        }
        Dictionary<string, Func<Task>> keys = new()
        {
            ["F1"] = async () => { real.Press(Key.F1); await real.Until(() => !Named(real, "ShortcutsOverlay").IsVisible, "F1 to put the list away"); real.Press(Key.F1); await real.Until(() => Named(real, "ShortcutsOverlay").IsVisible, "F1 to show the list"); },
            ["Esc"] = () => { real.Press(Key.Escape); return real.Until(() => !Named(real, "ShortcutsOverlay").IsVisible, "Esc to put the list away"); },
            ["F12"] = async () => { real.Press(Key.F12); await real.Until(() => Named(real, "AboutOverlay").IsVisible, "About"); real.Press(Key.Escape); await real.Until(() => !Named(real, "AboutOverlay").IsVisible, "Esc to put About away"); },
            ["Alt+Shift+G"] = () => { bool grain = FilmGrain.Enabled; real.Press(Key.G, Alt | Shift); Same(!grain, FilmGrain.Enabled, "film grain"); real.Press(Key.G, Alt | Shift); Same(grain, FilmGrain.Enabled, "film grain again"); return Task.CompletedTask; },
            ["Ctrl+1"] = () => { Page(Key.D1, 0); return Task.CompletedTask; },
            ["Ctrl+2"] = () => { Page(Key.D2, 1); return Task.CompletedTask; },
            ["Ctrl+3"] = () => { Page(Key.D3, 2); return Task.CompletedTask; },
            ["Ctrl+Tab"] = () => { Tabs(1); real.Press(Key.Tab, Ctrl); Same(2, tabs.SelectedIndex, "the tab after Ctrl+Tab"); real.Press(Key.Tab, Ctrl); Same(0, tabs.SelectedIndex, "the tab after the last one"); return Task.CompletedTask; },
            ["Ctrl+Shift+Tab"] = () => { Tabs(1); real.Press(Key.Tab, Ctrl | Shift); Same(0, tabs.SelectedIndex, "the tab after Ctrl+Shift+Tab"); real.Press(Key.Tab, Ctrl | Shift); Same(2, tabs.SelectedIndex, "the tab before the first one"); return Task.CompletedTask; },
            ["Ctrl+W"] = async () =>
            {
                Tabs(2);
                foreach (int left in new[] { 2, 1 }) { real.Press(Key.W, Ctrl); await real.Until(() => tabs.ItemCount == left, "Ctrl+W to close a tab"); Same(left - 1, tabs.SelectedIndex, "the open tab"); }
                real.Press(Key.W, Ctrl); await Task.Delay(400); real.Settle();
                True(tabs.ItemCount == 1 && window.IsVisible, "Ctrl+W leaves the area's own tab and the window");
            },
            ["Alt+Shift+K"] = () => Menu(Key.K, 15, "themes"),
            ["Alt+Shift+J"] = () => Menu(Key.J, 30, "languages"),
            ["Shift+F12"] = () =>
            {
                // A stand-in, because the real one opens the browser.
                int opened = 0;
                var real12 = KillerBench.Shell.MainWindow.OpenReleaseNotes;
                KillerBench.Shell.MainWindow.OpenReleaseNotes = _ => opened++;
                try { real.Press(Key.F12, Shift); } finally { KillerBench.Shell.MainWindow.OpenReleaseNotes = real12; }
                Same(1, opened, "the release notes after Shift+F12");
                True(!Named(real, "AboutOverlay").IsVisible, "Shift+F12 doesn't open About");
                return Task.CompletedTask;
            },
            ["Ctrl+Q"] = () =>
            {
                // It asks the window to close, which can say no, as it does while a repair runs.
                int asked = 0;
                void Stay(object? sender, WindowClosingEventArgs e) { asked++; e.Cancel = true; }
                window.Closing += Stay;
                try { real.Press(Key.Q, Ctrl); } finally { window.Closing -= Stay; }
                Same(1, asked, "how often Ctrl+Q closes the window");
                True(window.IsVisible, "the window stays when it says no");
                return Task.CompletedTask;
            },
            ["Ctrl+Shift+3"] = () => { Label(Key.D3, "None"); return Task.CompletedTask; },
            ["Ctrl+Shift+6"] = () => { Label(Key.D6, "Only"); return Task.CompletedTask; },
            ["Ctrl+Shift+4"] = () => { Label(Key.D4, "Beside"); return Task.CompletedTask; },
            ["Ctrl+Shift+1"] = () => { real.Press(Key.D1, Ctrl | Shift); Same("Small", Preferences.Get("ToolbarIconSize"), "the size of the icons"); return Task.CompletedTask; },
            ["Ctrl+Shift+Plus / Minus / 0"] = () =>
            {
                real.Press(Key.OemPlus, Ctrl | Shift); Same("1.05", Preferences.Get("AppScale"), "the size after Plus");
                real.Press(Key.OemMinus, Ctrl | Shift); real.Press(Key.Subtract, Ctrl | Shift); Same("0.95", Preferences.Get("AppScale"), "the size after Minus twice");
                real.Press(Key.D0, Ctrl | Shift); Same("1", Preferences.Get("AppScale"), "the size after 0");
                return Task.CompletedTask;
            },
            ["Alt+Shift+Plus / Minus / 0"] = () =>
            {
                void Rail(Key key, string size) { real.Press(key, Alt | Shift); Same(size, RailSizes.Current.ToString(), "the size of the app buttons after " + key); }
                Rail(Key.OemPlus, "Large"); Rail(Key.OemPlus, "Large"); Rail(Key.OemMinus, "Medium"); Rail(Key.Subtract, "Small"); Rail(Key.D0, "Medium");
                return Task.CompletedTask;
            },
            ["Alt+drag"] = () => { Drag(real, MouseButton.Left, out bool moved, out _); True(moved, "Alt and the left button move the window"); return Task.CompletedTask; },
            ["Alt+right-drag"] = () => { Drag(real, MouseButton.Right, out _, out bool sized); True(sized, "Alt and the right button size the window"); return Task.CompletedTask; },
            ["F2"] = () => { var output = Named(real, "TerminalPanel"); bool open = output.IsVisible; real.Press(Key.F2); Same(!open, output.IsVisible, "the results after F2"); real.Press(Key.F2); Same(open, output.IsVisible, "the results after F2 again"); return Task.CompletedTask; },
            ["F3"] = () => { real.Press(Key.F3); True(Named(real, "ActivityPanel").IsVisible, "F3 shows the activity"); real.Shoot("s2-activity"); real.Press(Key.F3); True(!Named(real, "ActivityPanel").IsVisible, "F3 puts the activity away"); return Task.CompletedTask; },
            ["Ctrl+O"] = () => InDialog(real, () => real.Press(Key.O, Ctrl), dialog => { True(dialog is Pick { Title: "Open log files" }, "Ctrl+O asks which logs to open: " + dialog.Title); Press(dialog, Key.Escape); return Task.CompletedTask; }),
            ["Ctrl+E"] = () => InDialog(real, () => real.Press(Key.E, Ctrl), dialog => { True(dialog is Pick { Title: "Export report" }, "Ctrl+E asks where to save the report: " + dialog.Title); Press(dialog, Key.Escape); return Task.CompletedTask; }),
            ["Ctrl+Shift+E"] = () => InDialog(real, () => real.Press(Key.E, Ctrl | Shift), dialog => { True(dialog is Pick, "Ctrl+Shift+E asks where to save the activity: " + dialog.Title); Press(dialog, Key.Escape); return Task.CompletedTask; }),
            ["Ctrl+F"] = () => { real.Press(Key.F, Ctrl); True(Focused(real) is TextBox { Name: "SearchBox" }, "Ctrl+F goes to the box that filters the output, not to " + Focused(real)); return Task.CompletedTask; },
            ["Ctrl+K"] = () => { real.Press(Key.K, Ctrl); True(Focused(real) is TextBox { Name: "TitleSearchBox" }, "Ctrl+K goes to the search, not to " + Focused(real)); return Task.CompletedTask; },
            ["Ctrl+,"] = () => InDialog(real, () => real.Press(Key.OemComma, Ctrl), dialog => { True(dialog is KillerBench.Controls.AppSettingsDialog, "Ctrl+, opens App Settings"); Press(dialog, Key.OemComma, Ctrl); return Task.CompletedTask; }),
        };

        real.Press(Key.F1);
        await real.Until(() => Named(real, "ShortcutsOverlay").IsVisible, "the list of keys");
        real.Shoot("s3-keys");
        // The keys are pieces of paper, which a screen reader reads as they are written.
        string[] listed = [.. real.Named<StackPanel>("KsListHost").GetVisualDescendants().OfType<Grid>()
            .Where(row => row.Children is [KillerBench.Controls.PaperKey, TextBlock]).Select(row => Avalonia.Automation.Peers.ControlAutomationPeer.CreatePeerForElement(row.Children[0]).GetName())];
        // The sliding switch between the list and the keyboard.
        RadioButton View(int which) => Named(real, "ShortcutsOverlay").GetVisualDescendants().OfType<KillerBench.Controls.SlideSwitch>().Single().GetVisualDescendants().OfType<RadioButton>().ElementAt(which);
        True(listed.Length > 10, "the list has rows: " + listed.Length);
        Same("", string.Join("; ", listed.Except(keys.Keys)), "keys that are listed and not checked");
        Same("", string.Join("; ", keys.Keys.Except(listed)), "keys that are checked and not listed");
        Same("LIST, KEYBOARD", View(0).Content + ", " + View(1).Content, "the words on the switch");
        real.Click(View(1));
        real.Shoot("s4-keyboard");
        // Tab goes to every marked key, which says what it does and has a name for a screen reader.
        var marked = real.Named<StackPanel>("KsMapRows").GetVisualDescendants().OfType<Border>().Where(key => key.Focusable).ToList();
        var reached = new HashSet<object>();
        for (int press = 0; press < marked.Count + 15 && reached.Count < marked.Count; press++)
        {
            real.Press(Key.Tab);
            if (Focused(real) is not Border key || !marked.Contains(key) || !reached.Add(key)) continue;
            if (reached.Count == 1) real.Shoot("s4-keyboard-focus");
            string name = Avalonia.Automation.Peers.ControlAutomationPeer.CreatePeerForElement(key).GetName();
            True(name.Length > 5 && Named(real, "ShortcutsOverlay").GetVisualDescendants().OfType<TextBlock>().Any(line => line.IsEffectivelyVisible && line.Text == name), "a marked key is named, and the line under the map says it: " + name);
        }
        Same(marked.Count, reached.Count, "marked keys that Tab reaches");
        True(marked.Count > 3, "the map marks keys: " + marked.Count);
        real.Click(View(0));
        var wrong = new List<string>();
        foreach (var (key, check) in keys)
        {
            try { await check(); }
            catch (Exception error) { wrong.Add(key + ": " + error.Message); }
            foreach (string card in new[] { "ShortcutsOverlay", "AboutOverlay" })
                if (key != "F1" && Named(real, card).IsVisible) { real.Press(Key.Escape); await real.Until(() => !Named(real, card).IsVisible, "a card to go away after " + key); }
        }
        Same("", string.Join("\n", wrong), "keys that don't do what the list says");
    }

    private static void Drag(RealWindow real, MouseButton button, out bool moved, out bool sized)
    {
        var (move, size) = (KillerBench.Controls.AltDrag.Move, KillerBench.Controls.AltDrag.Resize);
        bool hasMoved = false, hasSized = false;
        KillerBench.Controls.AltDrag.Move = (_, _) => hasMoved = true;
        KillerBench.Controls.AltDrag.Resize = (_, _, _) => hasSized = true;
        try
        {
            var at = new Point(600, 300);
            real.Window.MouseDown(at, button, RawInputModifiers.Alt);
            real.Window.MouseUp(at, button, RawInputModifiers.Alt);
            real.Settle();
        }
        finally { (KillerBench.Controls.AltDrag.Move, KillerBench.Controls.AltDrag.Resize) = (move, size); }
        (moved, sized) = (hasMoved, hasSized);
    }

    private static WindowEdge? Sized(RealWindow real, Point at)
    {
        var before = AltDrag.Resize;
        WindowEdge? pulled = null;
        AltDrag.Resize = (_, edge, _) => pulled = edge;
        try
        {
            real.Window.MouseDown(at, MouseButton.Right, RawInputModifiers.Alt);
            real.Window.MouseUp(at, MouseButton.Right, RawInputModifiers.Alt);
            real.Settle();
            return pulled;
        }
        finally { AltDrag.Resize = before; }
    }

    // ---- App Settings ----

    // Every choice is kept, and nothing in the dialog belongs to Windows.
    private static async Task SettingsAsync(RealWindow real)
    {
        await InDialog(real, () => real.Click(real.Named<Button>("SettingsButton")), async dialog =>
        {
            real.Shoot("s5-settings", dialog);
            string said = string.Join("\n", dialog.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text));
            True(!said.Contains("MCP", StringComparison.Ordinal) && !said.Contains("Windows", StringComparison.Ordinal), "nothing in App Settings is for Windows only: " + said);
            foreach (var box in dialog.GetVisualDescendants().OfType<CheckBox>().Where(box => box.IsEffectivelyVisible).ToArray())
            {
                bool on = box.IsChecked == true;
                real.Click(box);
                Same(!on, box.IsChecked == true, "the box " + box.Name + " after a click");
                real.Click(box);
                Same(on, box.IsChecked == true, "the box " + box.Name + " after a second click");
            }
            Press(dialog, Key.Escape);
            await Task.CompletedTask;
        });
        await AnimationsAsync(real);
    }

    // The Animations box decides alone whether anything moves, and it is kept. The other checks run with it off, so what they look at is at its end at once.
    private static async Task AnimationsAsync(RealWindow real)
    {
        var log = Named(real, "ActivityPanel");
        Task Turn(bool on) => InDialog(real, () => real.Click(real.Named<Button>("SettingsButton")), dialog =>
        {
            var box = In<CheckBox>(dialog, "AnimationsBox");
            if (box.IsChecked != on) real.Click(box);
            Same(on ? "1" : "0", Preferences.Get("Animations"), "the kept choice");
            Same(on, Anim.Enabled, "whether anything moves");
            Press(dialog, Key.Escape);
            return Task.CompletedTask;
        });
        // Both ways, so the box really is clicked, whatever the choice was.
        await Turn(true);
        await Turn(false);
        real.Press(Key.F3);
        Same(124.0, log.Bounds.Height, "the activity's height at once");
        real.Press(Key.F3);
        True(!log.IsVisible, "the activity is away at once");

        await Turn(true);
        // Every height on the way, because how far it is at one moment depends on how fast this computer is.
        var steps = new List<double>();
        log.PropertyChanged += Note;
        try
        {
            // The third press comes while it is still on its way out, and brings it back.
            foreach (var (presses, open) in new[] { (1, true), (2, true), (1, false) })
            {
                steps.Clear();
                for (int i = 0; i < presses; i++)
                {
                    // A slide moves from its second frame on, and only then is there something to bring back.
                    if (i > 0) await real.Until(() => steps.Any(height => height < 124), "the activity to be on its way");
                    real.Window.KeyPress(Key.F3, RawInputModifiers.None, PhysicalKey.None, null);
                }
                await Task.Delay(600);
                real.Settle();
                True(steps.Any(height => height is > 0 and < 124), (open ? "the activity comes in" : "the activity goes") + " step by step: " + string.Join(", ", steps));
                Same(open, log.IsVisible, "whether the activity can be seen after " + presses + " presses");
                if (open) Same(124.0, log.Bounds.Height, "its height in the end");
            }
            await TabsMoveAsync(real);
        }
        finally { log.PropertyChanged -= Note; AnimationSwitch.On = false; }

        void Note(object? sender, AvaloniaPropertyChangedEventArgs e) { if (e.Property == Layoutable.HeightProperty && e.NewValue is double height) steps.Add(height); }
    }

    // A tab that opens fades in. One that closes fades out where it stands, and then the others slide over. Afterwards they are at rest and in full.
    private static async Task TabsMoveAsync(RealWindow real)
    {
        var tabs = real.Named<ListBox>("CheckTabs");
        var open = typeof(MainWindow).GetMethod("OpenCheck", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic) ?? throw new Exception("The window opens no checks.");
        var tools = real.Named<ListBox>("CategoryList").Items.OfType<ToolCategory>().SelectMany(area => area.Tools).Take(4).ToArray();
        real.Named<ListBox>("WorkspaceNavigation").SelectedIndex = 1;
        real.Settle();
        foreach (var tool in tools) { open.Invoke(real.Window, [tool]); await real.Until(Still, "the tab to be there in full"); }
        int count = tabs.ItemCount;
        True(count >= 4, "enough tabs are open: " + count);
        tabs.ContainerFromIndex(1)!.BringIntoView();
        real.Settle();

        var closing = tabs.Items[1]!;
        var faded = new List<double>();
        var slid = new List<double>();
        var gone = tabs.ContainerFromIndex(1)!;
        gone.PropertyChanged += Fade;
        real.Window.LayoutUpdated += Slide;
        try
        {
            real.Click(gone.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "CheckTabClose"));
            await real.Until(() => !tabs.Items.Contains(closing), "the closed tab to be gone");
            await real.Until(() => slid.Count > 0, "the other tabs to slide");
            await real.Until(Still, "the other tabs to come to rest");
        }
        finally { gone.PropertyChanged -= Fade; real.Window.LayoutUpdated -= Slide; }
        True(faded.Any(opacity => opacity is > 0 and < 1), "the closed tab fades: " + string.Join(", ", faded));
        Same(count - 1, tabs.ItemCount, "the tabs that are left");

        AnimationSwitch.On = false;
        while (tabs.ItemCount > 1) real.Click(tabs.ContainerFromIndex(1)!.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "CheckTabClose"));
        Same(1, tabs.ItemCount, "with animations off a tab is gone at once");

        bool Still() => Enumerable.Range(0, tabs.ItemCount).All(index => tabs.ContainerFromIndex(index) is { Opacity: 1 } tab && Shift(tab) == 0);
        static double Shift(Visual tab) => tab.RenderTransform?.Value.M31 ?? 0;
        void Fade(object? sender, AvaloniaPropertyChangedEventArgs e) { if (e.Property == Visual.OpacityProperty && tabs.Items.Contains(closing)) faded.Add(gone.Opacity); }
        void Slide(object? sender, EventArgs e)
        {
            if (tabs.Items.Contains(closing)) return;
            foreach (int index in Enumerable.Range(0, tabs.ItemCount)) if (tabs.ContainerFromIndex(index) is { } tab && Shift(tab) != 0) slid.Add(Shift(tab));
        }
    }

    // ---- Saving ----

    // A report is saved under the name and in the form that somebody picks, an existing file is only replaced after a yes, and Esc saves nothing.
    private static async Task SavingAsync(RealWindow real)
    {
        string folder = Directory.CreateTempSubdirectory("kb-export-").FullName;
        try
        {
            real.Click(real.Named<Button>("SidebarHome"));
            real.Click(real.Named<Button>("OverviewCheckButton"));
            await Report(real);
            // answers: what is said to "replace it?", one after the other. A no leaves the picker open, so the button is pressed again.
            Task Save(string name, int kind = 0, bool activity = false, params bool[] answers) => InDialog(real, () => { if (activity) real.Press(Key.E, RawInputModifiers.Control | RawInputModifiers.Shift); else real.Click(real.Named<Button>("ExportReportButton")); }, async dialog =>
            {
                await Ready(real, dialog);
                if (name.Length == 0) real.Shoot("s6-save", dialog);
                if (kind > 0) { In<ComboBox>(dialog, "FilterCombo").SelectedIndex = kind; real.Settle(); }
                var box = In<TextBox>(dialog, "FileNameBox");
                box.Focus(); box.SelectAll();
                if (name.Length == 0) { Press(dialog, Key.Escape); return; }
                dialog.KeyTextInput(Path.Combine(folder, name));
                real.Settle();
                // Save is off while the picker looks into the folder, and until it is done with its last question. A click does nothing then.
                Task On() => real.Until(() => In<Button>(dialog, "AcceptButton").IsEffectivelyEnabled, "the picker's Save button to be on");
                await On();
                if (answers.Length == 0) { real.Click(In<Button>(dialog, "AcceptButton")); return; }
                foreach (bool yes in answers)
                {
                    await On();
                    await InDialog(real, () => real.Click(In<Button>(dialog, "AcceptButton")), async question =>
                    {
                        Contains(In<TextBlock>(question, "HeadingText").Text + "\n" + In<TextBlock>(question, "DetailText").Text, name, "the question names the file");
                        if (yes) real.Shoot("s13-replace", question);
                        real.Click(In<Button>(question, yes ? "OkButton" : "CancelButton"));
                        await Task.CompletedTask;
                    }, dialog);
                    if (!yes) True(dialog.IsVisible, "the picker is still there after a no");
                }
            });
            string Footer() => real.Named<TextBlock>("StatusLabel").Text ?? "";
            await Save("");
            Same(0, Directory.GetFileSystemEntries(folder).Length, "files after Esc");
            await Save("first");
            await real.Until(() => File.Exists(Path.Combine(folder, "first.html")), "the page. There is: " + string.Join(", ", Directory.GetFiles(folder)));
            Contains(await File.ReadAllTextAsync(Path.Combine(folder, "first.html")), "Package lists", "the saved page");
            await Save("second", kind: 1);
            await real.Until(() => File.Exists(Path.Combine(folder, "second.txt")), "the text. There is: " + string.Join(", ", Directory.GetFiles(folder)));
            await real.Until(() => Footer().Contains(Path.Combine(folder, "second.txt"), StringComparison.Ordinal), "the footer to say where it is");

            // A file that is there stays as it is after a no, and is replaced after a yes.
            string mine = Path.Combine(folder, "mine.html");
            await File.WriteAllTextAsync(mine, "mine");
            await Save("mine.html", answers: [false, true]);
            await real.Until(() => Footer().Contains(mine, StringComparison.Ordinal), "the footer to name the replaced file");
            Contains(await File.ReadAllTextAsync(mine), "Package lists", "the replaced file");

            // One that can't be replaced stays whole, the footer says so, and nothing half-written is left beside it.
            await File.WriteAllTextAsync(mine, "mine");
            using (Closed(mine))
            {
                await Save("mine.html", answers: true);
                await real.Until(() => Footer().Contains("isn't allowed to write to " + folder, StringComparison.Ordinal), "the footer to say that it didn't work. It says: " + Footer());
                real.Shoot("s14-not-saved");
            }
            // The system's own sentence would name the file it was written to first, which nobody picked.
            Contains(ReportFile.Why(new IOException("Read-only file system : '/a/b.html.12345678.part'", 30), "/a/b.html"), "read-only", "a disk that takes no changes");
            Contains(ReportFile.Why(new IOException("No space left on device : '/a/b.html.12345678.part'", 28), "/a/b.html"), "is full", "a full disk");
            Same("Something else", ReportFile.Why(new IOException("Something else"), "/a/b.html"), "any other reason");
            Same("mine", await File.ReadAllTextAsync(mine), "the file that couldn't be replaced");
            Same(3, Directory.GetFileSystemEntries(folder).Length, "files, with none left half-written");

            // What was done in this session, in its three forms.
            foreach (var (kind, end, part) in new[] { (0, ".txt", "Full system scan"), (1, ".csv", ","), (2, ".html", "<html") })
            {
                string path = Path.Combine(folder, "activity" + end);
                await Save("activity" + end, kind, activity: true);
                await real.Until(() => Footer().Contains(path, StringComparison.Ordinal), "the footer to name " + path + ". It says: " + Footer());
                string text = await File.ReadAllTextAsync(path);
                Contains(text, part, "the activity as " + end);
                Contains(text, "Full system scan", "the activity as " + end);
            }
        }
        finally { Directory.Delete(folder, true); }
    }

    // ---- Helpers ----

    /// <summary>Keeps a file from being replaced: held open on Windows, and in a folder that takes no changes on Linux, where an open file can be replaced.</summary>
    private static IDisposable Closed(string file)
    {
        if (OperatingSystem.IsWindows()) return new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
        string folder = Path.GetDirectoryName(file) ?? throw new Exception(file + " has no folder.");
        var before = File.GetUnixFileMode(folder);
        File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        return new Again(() => { if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(folder, before); });
    }
    private sealed class Again(Action end) : IDisposable { public void Dispose() => end(); }

    private static Control Named(RealWindow real, string name) => real.Named<Control>(name);
    private static object? Focused(RealWindow real) => real.Window.FocusManager?.GetFocusedElement();
    private static T In<T>(Window dialog, string name) where T : Control => dialog.GetVisualDescendants().OfType<T>().FirstOrDefault(control => control.Name == name) ?? throw new Exception("The dialog has no " + name + ".");
    private static Task Ready(RealWindow real, Window dialog) => real.Until(() => In<Button>(dialog, "AcceptButton").IsEffectivelyVisible, "the picker");

    /// <summary>Types a file's path into the picker and takes it.</summary>
    internal static async Task PickAsync(RealWindow real, Window dialog, string path)
    {
        await Ready(real, dialog);
        var box = In<TextBox>(dialog, "FileNameBox");
        box.Focus(); box.SelectAll();
        dialog.KeyTextInput(path);
        await real.Until(() => In<Button>(dialog, "AcceptButton").IsEffectivelyEnabled, "the picker's button to be on");
        real.Click(In<Button>(dialog, "AcceptButton"));
    }

    private static void Press(TopLevel on, Key key, RawInputModifiers with = RawInputModifiers.None)
    {
        on.KeyPress(key, with, PhysicalKey.None, null);
        // The key can have closed the window that it was pressed in.
        if (on.IsVisible) on.KeyRelease(key, with, PhysicalKey.None, null);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Opens a dialog, works in it, and waits until it is gone. A dialog holds up whatever opened it, so the work has to be in line before it opens.</summary>
    internal static async Task InDialog(RealWindow real, Action open, Func<Window, Task> inside, Window? over = null)
    {
        Exception? went = null;
        bool done = false;
        Window[] Open() => [.. (over ?? real.Window).OwnedWindows.Where(window => window.IsVisible)];
        async void Work()
        {
            try
            {
                for (int i = 0; i < 250 && Open().Length == 0; i++) await Task.Delay(20);
                var dialog = Open() is [.., var top] ? top : throw new TimeoutException("Waited 5 seconds for a dialog.");
                await real.Until(() => In<Control>(dialog, dialog is Pick ? "RootFade" : "RootBorder").Opacity >= 1, "the dialog to fade in");
                await inside(dialog);
            }
            catch (Exception error) { went = error; foreach (var window in Open()) window.Close(); }
            done = true;
        }
        Dispatcher.UIThread.Post(Work, DispatcherPriority.Background);
        open();
        await real.Until(() => done && Open().Length == 0, "a dialog to close");
        if (went is not null) throw new Exception(went.Message, went);
    }
}
