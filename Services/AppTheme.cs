using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace KillerBench.Services
{
    /// <summary>
    /// KillerBench's side of the family theme engine. ThemeManager.cs is the KillerUI template and
    /// is never edited here; everything particular to KillerBench comes in through its hooks:
    /// the saved settings, the Dark/Yellow first run, and the values in Themes/App.
    /// </summary>
    public static class AppTheme
    {
        /// <summary>Call once before ThemeManager.Initialize, in the app and in every check harness.</summary>
        public static void Configure()
        {
            // Trash Polka's background ink on every dialog and flyout, not just the main window.
            Controls.ThemeMotif.EnableForAllWindows();
            // The icon in front of the name in every dialog's title (Controls/DialogChrome.cs).
            Controls.DialogChrome.IconUri = new Uri("pack://application:,,,/Assets/AppIcon.ico");
            // The icon and the name in one piece, for the title bars and the cards (Controls/AppMark.cs).
            Controls.AppMark.Art = KillerFamily.Controls.WordmarkArt.Own;
            ThemeManager.GetSetting = Get;
            ThemeManager.SetSetting = Set;
            ThemeManager.SetDefaults(Theme.Dark, dark: Accent.Yellow, light: Accent.Green, black: Accent.Green, se98: Accent.Green);
            ThemeManager.AppTokens = AppTokens;
            ThemeManager.AppDerivedTokens = AppDerivedTokens;
#if WINDOWS
            // Worked out below against the theme's pane, which Windows' high contrast replaces.
            KillerFamily.Accessibility.HighContrastResources.Add(KillerFamily.Accessibility.ContrastColor.WindowText,
                "StatusFixTextBrush", "StatusLookTextBrush", "StatusClearTextBrush", "StatusQuietTextBrush", "CheckTabTextBrush");
            KillerFamily.Accessibility.HighContrastResources.Add(KillerFamily.Accessibility.ContrastColor.Window, "MapBadgeTextBrush");
#endif
        }

        // KillerBench saved 98SE as "Retro98" and its accent as "RetroAccent" before it took the
        // family engine, which writes "98SE" and "98SEAccent". Older settings read through.
        private static string? Get(string key)
        {
            string? value = Preferences.Get(key);
            if (key == "Theme" && value == "Retro98") return "98SE";
            if (key == "98SEAccent" && value == null) return Preferences.Get("RetroAccent");
            // KillerBench saved Czech and Italian as "Cs" and "It" before the family Locale names.
            if (key == "Locale") return value switch { "Cs" => "CsCZ", "It" => "ItIT", _ => value };
            return value;
        }

        // The update check choice is saved at once, as it was before the shared About controller
        // read it through these hooks; everything else is saved when the app closes.
        private static void Set(string key, string value)
        {
            Preferences.Set(key, value);
            if (key == Features.About.AboutController.StartupCheckSetting) Preferences.Save();
        }

        private static string FileName(Theme theme) => theme == Theme.SE98 ? "98SE" : theme.ToString();

        // Before the family contract: KillerBench's per-theme values, then its accent values, then
        // its defaults for whatever a theme left unsaid.
        private static void AppTokens(ResourceDictionary d, Theme theme, Accent accent)
        {
            Merge(d, $"Themes/App/{FileName(theme)}.xaml", overwrite: true);
            if (ThemeManager.SupportsAccents(theme))
                Merge(d, $"Themes/App/Accents/{FileName(theme)}/{accent}.xaml", overwrite: true);
            Merge(d, "Themes/App/Defaults.xaml", overwrite: false);
            // The family gap under a toolbar icon grows in Chinese, Japanese and Korean. Here it is 2 in every language.
            if (!d.Contains("ToolbarCaptionUnderMargin")) d["ToolbarCaptionUnderMargin"] = new Thickness(0, 2, 0, 0);
            // 98SE heads its pages in Killer Sans, with the Chinese, Japanese and Korean faces every other theme has.
            if (theme == Theme.SE98) d["HeadingFont"] = ThemeManager.KillerSansTitleStack;
            // The marker stroke behind the open tab's name begins 7 before the word, and a tab's icon here is wider than most.
            // 98SE's symbols fill more or less of their box, and the name starts 6 after the whole of it.
            d["TabIconMargin"] = theme == Theme.SE98 ? new Thickness(2, 0, 6, 0) : new Thickness(1, -1, 8, -1);
            // The title bar centers its icon. The family TitleIconMargin pins a dialog's icon 2 down, and only a
            // theme that sets that margin itself, as 98SE does, means it for both.
            if (!d.Contains("MainTitleIconMargin"))
                d["MainTitleIconMargin"] = d.Contains("TitleIconMargin") ? d["TitleIconMargin"] : new Thickness(0, 0, 7, 0);
        }

        // After the family contract: tokens KillerBench's own views build from family ones.
        private static void AppDerivedTokens(ResourceDictionary d, Theme theme, Accent accent)
        {
            // Report cards and metric tiles. 98SE draws them as white client areas inside its gray pane.
            ThemeManager.Mirror(d, "ReportCardBrush", "SurfaceBrush");
            ThemeManager.Mirror(d, "ReportMetricBrush", "PaneBrush");
            // The lists to choose single checks from have the window's color, and are white in 98SE as Windows 98's lists are. The activity log and
            // the lists of updates and profiles use the family's ToolTreeBrush, which shows the page through and is white in 98SE too.
            if (theme != Theme.SE98) d["ToolContentBrush"] = d["BackgroundBrush"];
            // The count on a badge of Home's picture. 98SE's gray is too close to its amber, so it has white there.
            ThemeManager.Mirror(d, "MapBadgeTextBrush", "BackgroundBrush");
            // A closed tab's title. Windows 98 wrote every tab's title in black, and gray is hard to read on a light theme's sidebar.
            ThemeManager.Mirror(d, "SideTabTextBrush", theme == Theme.SE98 || d["MarkerBrush"] is SolidColorBrush ? "TextBrush" : "MutedTextBrush");
            ThemeManager.Mirror(d, "CheckTabTextBrush", theme == Theme.SE98 ? "TextBrush" : "MutedTextBrush");
            d["CheckTabFaceVisibility"] = theme == Theme.SE98 ? Visibility.Collapsed : Visibility.Visible;
            // Every other theme shows the title bar behind a closed tab.
            d["CheckTabClosedBrush"] = theme == Theme.SE98 ? d["TabInactiveBrush"] : Brushes.Transparent;
            // The open side tab's icon and name with the keyboard on it. They stay readable on the marker stroke, and 98SE has none.
            ThemeManager.Mirror(d, "SideTabFocusTextBrush", theme == Theme.SE98 ? "PrimaryBrush" : "TabMarkerTextBrush");
            // The status dot on that stroke, one larger all round for its edge.
            d["OpenDotSize"] = theme == Theme.SE98 ? 7.0 : 9.0;
            d["OpenDotMargin"] = new Thickness(theme == Theme.SE98 ? 0 : -1);
            if (theme == Theme.SE98) d["OpenDotEdgeBrush"] = Brushes.Transparent; else ThemeManager.Mirror(d, "OpenDotEdgeBrush", "TabMarkerTextBrush");
            // The X on a tab where nothing is cut: its square, its color under the pointer and with the keyboard on it.
            d["TabCloseFaceBrush"] = theme == Theme.SE98 ? d["RowHoverBrush"] : Brushes.Transparent;
            ThemeManager.Mirror(d, "TabCloseHoverBrush", theme == Theme.SE98 ? "TextBrush" : "DangerRed");
            ThemeManager.Mirror(d, "TabCloseFocusBrush", theme == Theme.SE98 ? "MutedTextBrush" : "DangerRed");
            // Room for the stroke between the arrow and a report's title. The "?" is level with the icons beside it, and 98SE keeps it where it was.
            d["OutputReach"] = new Thickness(theme == Theme.SE98 ? 0 : -8, 0, 0, 0);
            d["OutputRoom"] = new Thickness(theme == Theme.SE98 ? 0 : 8, 0, 14, 14);
            d["OutputBackMargin"] = new Thickness(0, 0, theme == Theme.SE98 ? 8 : 14, 0);
            d["ShortcutGlyphDrop"] = theme == Theme.SE98 ? 2.0 : 0.0;
            // Home's question and its percent. Killer Sans is wider and taller than the letters they had.
            d["HomeHeadingSize"] = theme == Theme.SE98 ? 24.0 : 21.0;
            // Room for the stroke between Home's question and the line below. 98SE draws none.
            d["HomeStrokeRoom"] = theme == Theme.SE98 ? new Thickness(0) : new Thickness(0, 7, 0, 3);
            // Bars have square ends and boxes on a page have the page's corner. 98SE keeps what it had.
            d["ThinBarCorner"] = new CornerRadius(theme == Theme.SE98 ? 2 : 0);
            d["BarCorner"] = new CornerRadius(theme == Theme.SE98 ? 3 : 0);
            d["PartGlowCorner"] = new CornerRadius(theme == Theme.SE98 ? 8 : 0);
            d["NoteBoxCorner"] = theme == Theme.SE98 ? new CornerRadius(6) : d["PanelCornerRadius"];
            // 98SE's sunken cells part the footer's status from the version. Everywhere else the thin line does.
            d["FooterVersionDividerVisibility"] = theme == Theme.SE98 ? Visibility.Collapsed : Visibility.Visible;
            // A page's title, the glyph beside it, its headings, and words on the pane that mark something. Trash Polka's own red is hard to read
            // on its ink, so they are lighter there.
            if (theme == Theme.TrashPolka && accent == Accent.Red) d["PageHeadingBrush"] = Frozen(Color.FromRgb(0xFF, 0x5A, 0x63));
            ThemeManager.Mirror(d, "PageHeadingBrush", "PrimaryBrush");
            // The words in the results table keep clear of the slanted ends of its rows and headings, which 98SE doesn't have.
            d["ResultsCellMargin"] = theme == Theme.SE98 ? new Thickness(8, 6, 8, 6) : new Thickness(10, 6, 6, 6);
            // The room for the search box's icon. A text box counts its padding twice, except on 98SE, which takes only what one side has over the other.
            d["TitleSearchPadding"] = theme == Theme.SE98 ? new Thickness(24, 0, 8, 0) : new Thickness(14, 0, 4, 0);
            d["TitleSearchHintMargin"] = theme == Theme.SE98 ? new Thickness(26, 0, 8, 3) : new Thickness(30, 0, 8, 0);
            d["TitleSearchGlyphSize"] = theme == Theme.SE98 ? 11.0 : 14.0;
            // How far the side tabs reach into the page, over the gap of 8 and the page's edge, which is two lines wide in 98SE.
            d["SidebarReach"] = new Thickness(0, 0, theme == Theme.SE98 ? -10 : -9, 0);
            // The list of areas ends one line past its tabs, and past two in 98SE, so that it doesn't cut off what the open one covers of the page's edge.
            int past = theme == Theme.SE98 ? 2 : 1;
            d["SidebarListReach"] = new Thickness(-5, 0, -past, 0);
            d["SidebarListRoom"] = new Thickness(5, 8, past, 8);
            // A card's dimmed backdrop reaches back over 98SE's window frame, which the page stands inside of.
            var frame = d["WindowFramePadding"] is Thickness inset ? inset : default;
            d["OverlayBleed"] = new Thickness(-frame.Left, -frame.Top, -frame.Right, -frame.Bottom);
            ApplyConsoleTokens(d);
            // The state words in a report. A dot or a stripe can be fainter than a word, so these start from the same
            // colors and move only as far as 4.5:1 needs on the page and on both row faces of the results table.
            d["StatusFixTextBrush"] = StatusText(d, BrushColor(d, "DangerRed", Colors.Red));
            d["StatusLookTextBrush"] = StatusText(d, BrushColor(d, "WarnBrush", Colors.Goldenrod));
            d["StatusClearTextBrush"] = StatusText(d, BrushColor(d, "OkBrush", Colors.Green));
            d["StatusQuietTextBrush"] = StatusText(d, BrushColor(d, "MutedTextBrush", Colors.Gray));
        }

        private static SolidColorBrush StatusText(ResourceDictionary d, Color color)
        {
            // The page itself too: the verdict and the entries under the table stand right on it.
            var pane = BrushColor(d, "ContentPaneBrush", Colors.Black);
            color = ColorContrast.ReadableOn(color, pane, 4.5);
            foreach (string row in new[] { "TableRowBrush", "GridRowAltBrush" })
            {
                var face = BrushColor(d, row, Colors.Transparent);
                color = ColorContrast.ReadableOn(color, Mix(pane, face, face.A / 255.0), 4.5);
            }
            return Frozen(color);
        }

        // The raw output console: a smoked, nearly opaque surface under accent text that is lifted
        // or deepened only as far as 4.5:1 needs, with a soft accent border and its own shadow.
        private static void ApplyConsoleTokens(ResourceDictionary d)
        {
            var background = BrushColor(d, "BackgroundBrush", Colors.Black);
            var primary = BrushColor(d, "PrimaryBrush", Colors.White);
            var smoke = Mix(background, Colors.Black, 0.72);
            var text = EnsureContrast(primary, smoke, 4.5);
            var borderColor = Mix(primary, smoke, 0.52);
            d["ConsoleSurfaceBrush"] = Frozen(Color.FromArgb(235, smoke.R, smoke.G, smoke.B));
            d["ConsoleTextBrush"] = Frozen(text);
            // The theme's text selection. Dark words need more of it here than on a light page, because the smoke shows through.
            var words = BrushColor(d, "TextSelectionTextBrush", Colors.White);
            var selection = BrushColor(d, "TextSelectionBrush", primary);
            double strength = d["TextSelectionOpacity"] is double own ? own : 0.3;
            while (strength < 1 && ColorContrast.Luminance(words) < 0.5 && ColorContrast.Contrast(words, Mix(smoke, selection, strength)) < 4.6) strength += 0.05;
            d["ConsoleSelectionBrush"] = Frozen(Color.FromArgb((byte)Math.Round(255 * Math.Min(strength, 1)), selection.R, selection.G, selection.B));
            d["ConsoleBorderBrush"] = Frozen(Color.FromArgb(170, borderColor.R, borderColor.G, borderColor.B));
            var shadow = new DropShadowEffect { Color = Colors.Black, BlurRadius = 18, ShadowDepth = 5, Direction = 270, Opacity = 0.42 };
            shadow.Freeze();
            d["ConsoleShadowEffect"] = shadow;
        }

        private static Color BrushColor(ResourceDictionary d, string key, Color fallback) =>
            d.Contains(key) && d[key] is SolidColorBrush brush ? brush.Color : fallback;

        private static Color Mix(Color source, Color destination, double amount) =>
            Color.FromRgb(
                (byte)Math.Round(source.R + (destination.R - source.R) * amount),
                (byte)Math.Round(source.G + (destination.G - source.G) * amount),
                (byte)Math.Round(source.B + (destination.B - source.B) * amount));

        private static Color EnsureContrast(Color foreground, Color background, double minimum)
        {
            var result = foreground;
            var destination = ColorContrast.Luminance(background) < 0.5 ? Colors.White : Colors.Black;
            for (int attempt = 0; attempt < 12 && ColorContrast.Contrast(result, background) < minimum; attempt++)
                result = Mix(result, destination, 0.18);
            return result;
        }

        private static SolidColorBrush Frozen(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        private static void Merge(ResourceDictionary d, string path, bool overwrite)
        {
            ResourceDictionary source;
            try { source = new ResourceDictionary { Source = new Uri($"pack://application:,,,/KillerBench;component/{path}") }; }
            catch (IOException) { return; }   // no file for this theme or accent
            foreach (object key in source.Keys)
                if (overwrite || !d.Contains(key)) d[key] = source[key];
        }
    }
}
