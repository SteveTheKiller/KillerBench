using System.IO;
using KillerBench.Services;

/// <summary>Blood, Greed and Cyanotic are colors of Bruised now. Whoever saved one of them keeps its color at every start, and the saved name
/// stays in the file until something else is picked. Both systems run these steps on the settings file the app itself reads.</summary>
internal static class SavedThemeSteps
{
    // The backgrounds the three themes had in 2.0.0, and two of the new colors.
    private static readonly (string Saved, Accent Color, string Background)[] Old =
        [("Blood", Accent.Red, "240C0D"), ("Greed", Accent.Green, "002115"), ("Cyanotic", Accent.Blue, "001A28")];
    private const string Teal = "001E1F", Purple = "200F31";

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
            foreach (var (saved, color, was) in Old)
            {
                string one = $"{{\"Theme\":\"{saved}\",\"DarkAccent\":\"Magenta\"}}";
                Start(one);
                same(saved + " opens as", $"Bruised {color} {was}", Now());
                Restart();
                same(saved + " at the second start", $"Bruised {color} {was}", Now());
                same(saved + " stays saved", saved, Preferences.Get("Theme"));

                ThemeManager.Apply(Theme.Dark);
                Restart();
                same(saved + ", then Dark", "Dark Magenta", $"{ThemeManager.Current} {ThemeManager.AccentChoiceFor(Theme.Dark)}");
                ThemeManager.Apply(Theme.Bruised);
                same(saved + ", Dark and back", $"Bruised {color} {was}", Now());
                Restart();
                same(saved + ", Dark and back, at the next start", $"Bruised {color} {was}", Now());

                Start(one);
                ThemeManager.ApplyAccent(Theme.Bruised, Accent.Teal);
                Restart();
                same(saved + ", then teal", "Bruised Teal " + Teal, Now());

                // An older version can write its name again after this one saved a color.
                Start($"{{\"Theme\":\"{saved}\",\"BruisedAccent\":\"Purple\"}}");
                same(saved + " beside a saved purple", $"Bruised {color} {was}", Now());
            }
            Start("{\"Theme\":\"Bruised\",\"BruisedAccent\":\"Purple\"}");
            same("A saved purple", "Bruised Purple " + Purple, Now());
            Start("{\"Theme\":\"Bruised\"}");
            same("Bruised without a color", "Bruised Red 240C0D", Now());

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
