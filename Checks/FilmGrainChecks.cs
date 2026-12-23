using KillerBench.Services;

// Turning film grain on or off redraws the theme on show. It must not save that theme: a theme that stands in for
// the chosen one, as in high contrast, would replace the person's own choice.
internal static class FilmGrainChecks
{
    internal static void Run()
    {
        var save = ThemeManager.SetSetting;
        bool shown = FilmGrain.Enabled;
        var saved = new List<string>();
        ThemeManager.SetSetting = (key, _) => saved.Add(key);
        try
        {
            FilmGrain.Set(!shown);
            FilmGrain.Set(shown);
        }
        finally { ThemeManager.SetSetting = save; }
        if (saved is not ["FilmGrain", "FilmGrain"])
            throw new InvalidOperationException("Film grain off and on must save its own switch each time and nothing else, not " + string.Join(", ", saved) + ".");
        Console.WriteLine("PASS: turning film grain on or off saves the switch and leaves the saved theme alone.");
    }
}
