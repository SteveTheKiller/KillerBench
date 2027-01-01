using System.IO;
using KillerBench.Services;

/// <summary>Blood, Greed and Cyanotic are colors of Bruised now, and Malaise and Ectoplasm are colors of Delirium. Whoever saved one of them keeps
/// its color at every start, and the saved name stays in the file until something else is picked. Both systems run these steps on the settings file
/// the app itself reads.</summary>
internal static class SavedThemeSteps
{
    // The backgrounds the themes had in 2.0.0, and two of the new colors. Ectoplasm's window ends in deep teal since it became Delirium's purple.
    private static readonly (string Saved, Theme Now, Accent Color, string Background)[] Old =
        [("Blood", Theme.Bruised, Accent.Red, "240C0D"), ("Greed", Theme.Bruised, Accent.Green, "002115"), ("Cyanotic", Theme.Bruised, Accent.Blue, "001A28"),
         ("Malaise", Theme.Delirium, Accent.Teal, "365B58"), ("Ectoplasm", Theme.Delirium, Accent.Purple, "004A4C")];
    private const string Teal = "001E1F", Purple = "200F31", Blue = "561430";

    /// <summary>The two colors of Delirium's window in each of its eight, in the order of the theme menu.</summary>
    internal const string DeliriumSwatches = "641D25-2F2853 6E3A0C-182C52 73510A-47234F 0E4B31-522D16 563343-365B58 17326F-561430 5E1764-004A4C 6E144C-40430F";

    /// <param name="background">The color of the window's background now, as RRGGBB, and where it changes across the window its last one.</param>
    /// <param name="same">What is compared, what is expected and what there is.</param>
    internal static void Run(Func<string> background, Action<string, string, string?> same)
    {
        string file = Preferences.FilePath;
        var set = ThemeManager.SetSetting;
        string folder = Directory.CreateTempSubdirectory("kb-saved-theme-").FullName;
        Preferences.FilePath = Path.Combine(folder, "appearance.json");
        ThemeManager.SetSetting = Preferences.Set;
        try
        {
            foreach (var (saved, now, color, was) in Old)
            {
                string one = $"{{\"Theme\":\"{saved}\",\"DarkAccent\":\"Magenta\"}}", own = $"{now} {color} {was}";
                Start(one);
                same(saved + " opens as", own, Now());
                Restart();
                same(saved + " at the second start", own, Now());
                same(saved + " stays saved", saved, Preferences.Get("Theme"));

                ThemeManager.Apply(Theme.Dark);
                Restart();
                same(saved + ", then Dark", "Dark Magenta", $"{ThemeManager.Current} {ThemeManager.AccentChoiceFor(Theme.Dark)}");
                ThemeManager.Apply(now);
                same(saved + ", Dark and back", own, Now());
                Restart();
                same(saved + ", Dark and back, at the next start", own, Now());

                // The color belongs to the theme the old name leads to, and to no other.
                Start(one);
                var (beside, its) = now == Theme.Bruised ? (Theme.Delirium, "Delirium Red 2F2853") : (Theme.Bruised, "Bruised Red 240C0D");
                ThemeManager.Apply(beside);
                Restart();
                same(saved + ", then " + beside, its, Now());

                Start(one);
                var (other, ground) = now == Theme.Bruised ? (Accent.Teal, Teal) : (Accent.Blue, Blue);
                ThemeManager.ApplyAccent(now, other);
                Restart();
                same(saved + ", then " + other, $"{now} {other} {ground}", Now());

                // An older version can write its name again after this one saved a color.
                Start($"{{\"Theme\":\"{saved}\",\"{now}Accent\":\"Magenta\"}}");
                same(saved + " beside a saved magenta", own, Now());
            }
            Start("{\"Theme\":\"Bruised\",\"BruisedAccent\":\"Purple\"}");
            same("A saved purple", "Bruised Purple " + Purple, Now());
            Start("{\"Theme\":\"Bruised\"}");
            same("Bruised without a color", "Bruised Red 240C0D", Now());
            Start("{\"Theme\":\"Delirium\",\"BruisedAccent\":\"Purple\"}");
            same("Delirium as it was saved before it had colors", "Delirium Red 2F2853", Now());

            // Sepulchre has colors now. Whoever has it stays on teal, whatever is saved for another theme, until a color is picked.
            Start("{\"Theme\":\"Sepulchre\",\"DarkAccent\":\"Magenta\",\"BruisedAccent\":\"Purple\"}");
            same("Sepulchre opens as", "Sepulchre Teal 2C5458", Now());
            Restart();
            same("Nothing is saved for Sepulchre by itself", null!, Preferences.Get("SepulchreAccent"));
            ThemeManager.ApplyAccent(Theme.Sepulchre, Accent.Red);
            Restart();
            same("Sepulchre, then red", "Sepulchre Red 713A39", Now());
        }
        finally
        {
            Preferences.FilePath = file;
            Preferences.Load();
            ThemeManager.SetSetting = set;
            Directory.Delete(folder, true);
        }

        string Now() => $"{ThemeManager.Current} {ThemeManager.AccentChoiceFor(ThemeManager.Current)} {background()}";
        void Start(string text)
        {
            File.WriteAllText(Preferences.FilePath, text);
            Preferences.Load();
            ThemeManager.Initialize();
        }
        void Restart()
        {
            same("The settings are saved", "True", Preferences.Save().ToString());
            Preferences.Load();
            ThemeManager.Initialize();
        }
    }
}
