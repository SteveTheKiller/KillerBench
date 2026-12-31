using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;
using KillerBench;
using KillerBench.Controls;
using KillerBench.Services;
using KillerBench.Shell;
using static ScanChecks;

/// <summary>What stands on the pane in the accent's color, as Checks/PageColorChecks.cs has it for Windows: Trash Polka's own red is hard to read on
/// its ink, so it is lighter there, and every other theme and accent keeps one color for all of it.</summary>
internal static class ColorChecks
{
    internal static async Task RunAsync(RealWindow real)
    {
        var found = Part<ListBox>(real, "TitleSearchResults");
        real.Click(Row(real.Named<ListBox>("CategoryList"), "Network"));
        Look(real, "area", "", "Network", "glyph Network");
        // The entry of the sidebar that was pressed has the keyboard until something on the page takes it.
        LookAt(real, "area-entry", "", Row(real.Named<ListBox>("CategoryList"), "Network"), "Network in the sidebar", "icon E968");
        LookAt(real, "home-entry", "", real.Named<Button>("SidebarHome"), "Home in the sidebar", "icon E80F");
        real.Click(real.Named<Button>("SidebarHome"));
        const Avalonia.Input.RawInputModifiers Zoom = Avalonia.Input.RawInputModifiers.Control | Avalonia.Input.RawInputModifiers.Shift;
        double wide = real.Window.Width, high = real.Window.Height;
        for (int i = 0; i < 30; i++) real.Press(Avalonia.Input.Key.OemPlus, Zoom);
        // The window grows with the app, and a bigger screen has room for the picture at 250%. A small one doesn't.
        (real.Window.MinWidth, real.Window.MinHeight, real.Window.Width, real.Window.Height) = (wide, high, wide, high);
        Look(real, "home-list", "", "glyph Network", "glyph Storage");
        real.Press(Avalonia.Input.Key.D0, Zoom);
        real.Click(Row(real.Named<ListBox>("CategoryList"), "Network"));
        real.Click(Button(real, "Turn on clock sync"));
        Look(real, "repair", "", "Turn on clock sync", "glyph Network", "Here's what the fix will do", "How it goes", "Problems this helps with");
        await SearchChecks.Open(real, found, "memory, crashes", "Diagnostics");
        Look(real, "summary", "", "Diagnostics", "glyph Diagnostics", "Choose checks");
        var held = new HeldDesk(after: 0);
        var before = Desk.Current;
        Desk.Current = held;
        try
        {
            real.Click(real.Named<Button>("SidebarHome"));
            real.Click(real.Named<Button>("OverviewCheckButton"));
            await real.Until(() => held.Waiting, "the first check");
            Look(real, "running", "", "tab Full system scan", "Full system scan / Live");
            real.Press(Avalonia.Input.Key.Escape);
            await Report(real);
        }
        finally { Desk.Current = before; }

        real.Click(real.Named<Button>("SidebarHome"));
        real.Click(real.Named<Button>("OverviewCheckButton"));
        await Report(real);
        Look(real, "report", "", "Full system scan");
        real.Click(real.Named<Button>("SidebarHome"));
        Look(real, "home", "DEMO / SYNTHETIC DIAGNOSIS", "Things to review: 3");
        await SearchChecks.Open(real, found, "disks", "Storage");
        Look(real, "summary-after", "", "Storage", "glyph Storage", "Review next", "1", "Attention");
        real.Click(real.Named<Button>("SidebarHistory"));
        Look(real, "history", "", "History", "glyph History");
    }

    private static void Look(RealWindow real, string page, string still, params string[] lighter) => LookAt(real, page, still, null, lighter);

    private static void LookAt(RealWindow real, string page, string still, Control? keyed, params string[] lighter)
    {
        string light = Color.Parse("#FF5A63").ToString(), red = Color.Parse("#D7263D").ToString();
        var (theme, accent) = (ThemeManager.Current, ThemeManager.AccentChoiceFor(Theme.TrashPolka));
        try
        {
            foreach (var one in Enum.GetValues<Theme>())
            {
                ThemeManager.Apply(one);
                foreach (var color in one == Theme.TrashPolka ? Enum.GetValues<Accent>() : [accent])
                {
                    if (one == Theme.TrashPolka) ThemeManager.ApplyAccent(one, color);
                    // An entry of the sidebar has this color too while it has the keyboard, as on Windows, so only the looks at an entry leave it there.
                    if (keyed is null) real.Window.FocusManager?.Focus(null); else True(keyed.Focus(), page + " takes the keyboard");
                    real.Settle();
                    bool polka = one == Theme.TrashPolka && color == Accent.Red;
                    string look = page + " in " + one + " " + color, own = (real.Window.FindResource("PrimaryBrush") as ISolidColorBrush)?.Color.ToString() ?? "nothing";
                    if (polka) real.Shoot("polka-" + page);
                    Same("", string.Join(" | ", lighter.Except(In(real, polka ? light : own)).Except(OnStroke(real))), look + ", what doesn't have the color for titles. These have it: " + string.Join(" | ", In(real, polka ? light : own)) + ". Missing");
                    Same(polka ? still : "", string.Join(" | ", In(real, polka ? red : light)), look + ", what has the other red");
                }
            }
        }
        finally { ThemeManager.ApplyAccent(Theme.TrashPolka, accent); ThemeManager.Apply(theme); real.Settle(); }
    }

    // The app's name in the title bar is a run of its own inside a text, so it isn't in here.
    private static string[] In(RealWindow real, string color)
    {
        bool Is(IBrush? brush) => brush is ISolidColorBrush solid && solid.Color.ToString() == color;
        return [.. real.Window.GetVisualDescendants().OfType<Control>().Where(one => one.IsEffectivelyVisible).Select(one => one switch
        {
            TextBlock { Text: [>= '\uE000' and <= '\uF8FF'] } icon when Is(icon.Foreground) => "icon " + ((int)icon.Text[0]).ToString("X4"),
            TextBlock { Text.Length: > 0 } text when Is(text.Foreground) => Called(text),
            AreaIllustration glyph when Is(glyph.Stroke) => "glyph " + glyph.Id,
            _ => ""
        }).Where(one => one.Length > 0).Distinct()];
    }

    private static string Called(TextBlock text) => text.Text is [>= '\uE000' and <= '\uF8FF'] ? "icon " + ((int)text.Text[0]).ToString("X4")
        : (text.Name == "TabTitle" ? "tab " : "") + text.Text + (Beside(text) ? " in the sidebar" : "");
    private static bool Beside(TextBlock text) => text.Name is "CategoryText" or "SidebarHomeText";

    // A heading, and the open tab's icon and name, stand on a stroke in the accent's color, with letters in the color that reads on it. 98SE draws no stroke.
    private static string[] OnStroke(RealWindow real)
    {
        if (real.Window.FindResource("CutPaper") is not true) return [];
        string? letters = (real.Window.FindResource("TabMarkerTextBrush") as ISolidColorBrush)?.Color.ToString();
        return [.. real.Window.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible && text.Text is { Length: > 0 } &&
            (text.Foreground as ISolidColorBrush)?.Color.ToString() == letters && (SideTabFace.GetIsOpen(text) || KillerFamily.Theming.Marker.GetEnabled(text))).Select(Called).Distinct()];
    }
}
