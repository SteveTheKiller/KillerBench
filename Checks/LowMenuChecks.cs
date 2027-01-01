using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KillerBench.Services;
using KillerBench.Shell;
using static BenchWindow;

/// <summary>In a window too low for the whole theme or language menu, the menu scrolls. It opens with the row in use in sight, the arrow keys bring
/// their row into sight, and the last row can be reached. With LOW_MENU_OUT set, a picture of each one goes there.</summary>
internal static class LowMenuChecks
{
    internal static int Run()
    {
        using var desk = new FakeDesk();
        return BenchWindow.Run(desk, window =>
        {
            LayoutDirection.Install();   // App.xaml.cs does it when the app starts
            double width = window.Width, height = window.Height;
            var last = Enum.Parse<Theme>((string)Named<StackPanel>(window, "ThemeSubmenu").Children.OfType<RadioButton>().Last().Tag);
            try
            {
                // The last theme has no colors to pick, so its menu is narrower. It comes last, because a theme never changes together with the
                // reading direction while the menu is closed, and WPF then keeps the old width.
                foreach (var (theme, locale) in new[] { (Theme.Dark, Locale.EnUS), (Theme.Light, Locale.Ar), (Theme.SE98, Locale.HeIL), (Theme.Dark, Locale.ZhTW), (Theme.Dark, Locale.KkKZ), (last, Locale.EnUS) })
                {
                    ThemeManager.Apply(theme);
                    LocaleManager.Apply(locale);
                    window.Width = window.MinWidth;
                    window.Height = window.MinHeight;
                    Pump(300);
                    foreach (string button in new[] { "ThemeButton", "LangButton" }) Low(window, button, $"{button} {theme} {locale}");
                }
                // A window with room for them shows them whole and has no bar.
                ThemeManager.Apply(Theme.Dark);
                LocaleManager.Apply(Locale.EnUS);
                window.Height = 1000;
                Pump(300);
                foreach (string button in new[] { "ThemeButton", "LangButton" })
                {
                    var menu = Open(window, button);
                    Expect(!Bars(menu).Any(), button + ": no bar in a window with room for the menu.");
                    menu.IsOpen = false;
                    Pump(100);
                }
            }
            finally { ThemeManager.Apply(Theme.Dark); LocaleManager.Apply(Locale.EnUS); window.Width = width; window.Height = height; }
        }, "In a low window the theme and language menus scroll, open with the row in use in sight and follow the arrow keys.");
    }

    private static ContextMenu Open(MainWindow window, string button)
    {
        Invoke(window, button =="ThemeButton" ? "ThemeMenuKey" : "LanguageMenuKey");
        Pump(500);
        return Named<Button>(window, button).ContextMenu;
    }

    private static IEnumerable<ScrollBar> Bars(ContextMenu menu) => Find<ScrollBar>(menu).Where(bar => bar.IsVisible && bar.Orientation == Orientation.Vertical && bar.ActualHeight > 0);

    private static void Low(MainWindow window, string button, string name)
    {
        var menu = Open(window, button);
        Expect(menu.IsOpen, name + ": the menu is open.");
        var card = Find<Border>(menu).First(border => border.ActualWidth > 100);
        Rect On(FrameworkElement part) => part.TransformToAncestor(menu).TransformBounds(new Rect(part.RenderSize));
        bool InSight(FrameworkElement row) => On(row).Top >= On(card).Top - 1 && On(row).Bottom <= On(card).Bottom + 1;
        var rows = Find<ToggleButton>(menu).Where(row => row is RadioButton or CheckBox).Cast<FrameworkElement>().ToArray();
        if ((ThemeManager.Current == Theme.SE98 || button == "LangButton") && rows.All(InSight))
        {
            // 98SE's rows are lower and the languages stand in columns, so the whole menu can have room.
            var area = Find<ScrollViewer>(menu).First();
            Expect(!Bars(menu).Any(), $"{name}: no bar where everything has room. The menu needs {area.ExtentHeight:0.#} and has {area.ViewportHeight:0.#}.");
            menu.IsOpen = false;
            Pump(150);
            return;
        }
        Expect(rows.Sum(row => row.ActualHeight) / (Find<KillerBench.Controls.LanguageColumns>(menu).FirstOrDefault()?.Columns ?? 1) > 200 && rows.Any(row => !InSight(row)), name + ": the window is low enough for the check.");
        if (Environment.GetEnvironmentVariable("LOW_MENU_OUT") is { Length: > 0 } folder) Save(menu, Path.Combine(folder, name.Replace(' ', '-') + ".png"));

        var used = rows.OfType<RadioButton>().Single(row => row.IsChecked == true);
        Expect(InSight(used), $"{name}: the row in use is in sight. It is at {On(used).Top:0} to {On(used).Bottom:0}, the menu at {On(card).Top:0} to {On(card).Bottom:0}.");

        // A menu gets no keyboard focus on this desktop. So this asks WPF for the row an arrow key goes to, and does what WPF does with a row
        // that gets the focus.
        var seen = new HashSet<FrameworkElement>();
        FrameworkElement at = used;
        for (int i = 0; i < 40; i++)
        {
            // The languages go from the end of a column on into the next one (LanguageColumns).
            if (button == "LangButton") at = rows[(Array.IndexOf(rows, at) + (i < 20 ? 1 : rows.Length - 1)) % rows.Length];
            else if (at.PredictFocus(i < 20 ? FocusNavigationDirection.Down : FocusNavigationDirection.Up) is not FrameworkElement next || !rows.Contains(next)) continue;
            else at = next;
            at.BringIntoView();
            Pump(20);
            seen.Add(at);
            Expect(InSight(at), $"{name}: the row the arrow keys reach is in sight. It is at {On(at).Top:0} to {On(at).Bottom:0}.");
        }
        Expect(seen.Count >= 14, $"{name}: the arrow keys go through the rows. They reached {seen.Count}.");

        var bar = Bars(menu).FirstOrDefault();
        Expect(bar is not null, name + ": the menu has a bar.");
        if (bar is not null)
        {
            // Inside the mirrored menu the bar is always at the end, so the place on the screen counts.
            double At(FrameworkElement part) => part.PointToScreen(new Point(part.ActualWidth / 2, 0)).X;
            bool left = At(bar) < At(card), mirrored = LayoutDirection.Current == FlowDirection.RightToLeft;
            Expect(left == mirrored, name + ": the bar is on the " + (mirrored ? "left." : "right."));
            Find<ScrollViewer>(menu).First().ScrollToEnd();
            Pump(100);
        }
        double end = rows.Max(row => On(row).Bottom);
        Expect(end <= On(card).Bottom + 1, $"{name}: the last row can be reached. It ends at {end:0}, the menu at {On(card).Bottom:0}.");
        menu.IsOpen = false;
        Pump(150);
    }

    private static void Save(FrameworkElement menu, string file)
    {
        const int fine = 2;
        // The menu's whole window. A menu that reads right to left isn't drawn whole on its own.
        var all = (FrameworkElement)PresentationSource.FromVisual(menu)!.RootVisual;
        var picture = new RenderTargetBitmap((int)Math.Ceiling(all.ActualWidth * fine), (int)Math.Ceiling(all.ActualHeight * fine), 96 * fine, 96 * fine, PixelFormats.Pbgra32);
        picture.Render(all);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        using var stream = File.Create(file);
        new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } }.Save(stream);
    }
}
