using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KillerBench.Services;

// The faces Windows really draws with, read back from the glyphs, in the four languages whose characters the
// Killer fonts do not have. A font address Windows cannot open falls back to Segoe UI without an error, so the
// name of the font that was asked for proves nothing. Opens no window.
internal static class InterfaceFontChecks
{
    public static int Run()
    {
        var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        foreach (string resource in new[] { "Themes/Dark.xaml", "Controls/Controls.xaml", "Strings/en-US.xaml", "Themes/Instrument.xaml" })
            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/KillerBench;component/" + resource, UriKind.Relative) });
        ThemeManager.GetSetting = _ => null;
        ThemeManager.SetSetting = (_, _) => { };
        ThemeManager.Initialize();

        var failures = new List<string>();
        foreach (var (locale, text, face) in new[]
        {
            (Locale.JaJP, "\u8A2D\u5B9A\u304B\u306A", "Yu Gothic UI"), (Locale.ZhCN, "\u8BBE\u7F6E", "Microsoft YaHei UI"),
            (Locale.ZhTW, "\u8A2D\u5B9A", "Microsoft JhengHei UI"), (Locale.KoKR, "\uC124\uC815", "Malgun Gothic")
        })
        {
            LocaleManager.Apply(locale);
            // Menus, buttons, dialogs and headings keep the characters at full size; titles draw them at 90%.
            Faces(locale + " interface", (FontFamily)app.Resources["UiFont"], text, "Killer Sans UI", face, 100, failures);
            Faces(locale + " title", ThemeManager.KillerSansTitleStack, text, "Killer Sans", face, 90, failures);
            Faces(locale + " heading", (FontFamily)app.Resources["HeadingFont"], text, "Killer Sans UI", face, 100, failures);
            if (!Equals(app.Resources["ToolbarCaptionUnderMargin"], new Thickness(0, 2, 0, 0)))
                failures.Add(locale + ": a caption under its toolbar icon sits 2 pixels below it, as in every other language");
            // 98SE heads its pages in Killer Sans itself and not in its interface version, with the characters at 90%.
            ThemeManager.Apply(Theme.SE98);
            Faces(locale + " 98SE heading", (FontFamily)app.Resources["HeadingFont"], text, "Killer Sans", face, 90, failures);
            ThemeManager.Apply(Theme.Dark);
        }
        LocaleManager.Apply(Locale.EnUS);

        // A brush no theme defines leaves the text in whatever color it inherits, without an error.
        string window = File.ReadAllText(Path.Combine(FindRoot(), "Shell", "MainWindow.xaml"));
        foreach (Theme theme in Enum.GetValues<Theme>())
        {
            ThemeManager.Apply(theme);
            // The color of a cut piece is only asked for where something is cut.
            string asked = theme == Theme.SE98 ? Regex.Replace(window, @"Property=""CutFill"" Value=""[^""]*""", "") : window;
            foreach (string key in Regex.Matches(asked, @"\{DynamicResource (\w+Brush)\}").Select(match => match.Groups[1].Value).Distinct())
                if (app.TryFindResource(key) is not Brush) failures.Add(theme + ": the main window asks for " + key + ", which the theme does not define");
        }

        foreach (string failure in failures) Console.WriteLine("FAIL: " + failure);
        if (failures.Count > 0) return 1;
        Console.WriteLine("PASS: Japanese, Chinese and Korean draw in their own faces beside the Killer fonts, at 90% in titles, and every main window brush exists in every theme.");
        return 0;
    }

    private static void Faces(string what, FontFamily family, string text, string latin, string face, double size, List<string> failures)
    {
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
            context.DrawText(new FormattedText("Abc" + text, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), 100, Brushes.Black, 1), new Point());
        var runs = Runs(visual.Drawing).ToArray();
        bool right = runs.Length > 1 && Is(runs[0], latin, 100) && runs.Skip(1).All(run => Is(run, face, size));
        if (!right) failures.Add(what + " drew in " + string.Join(", ", runs.Select(run => run.GlyphTypeface.FamilyNames.Values.First() + " at " + run.FontRenderingEmSize.ToString("0.#") + "%")) +
            ", not " + latin + " and " + face + " at " + size + "%");
    }

    private static bool Is(GlyphRun run, string face, double size) =>
        run.GlyphTypeface.FamilyNames.Values.Contains(face) && Math.Abs(run.FontRenderingEmSize - size) < 0.1;

    private static IEnumerable<GlyphRun> Runs(Drawing? drawing) => drawing switch
    {
        DrawingGroup group => group.Children.SelectMany(Runs),
        GlyphRunDrawing glyphs => [glyphs.GlyphRun],
        _ => []
    };

    private static string FindRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "KillerBench.csproj"))) return directory.FullName;
        throw new DirectoryNotFoundException("Run the interface font checks from the KillerBench checkout's build output.");
    }
}
