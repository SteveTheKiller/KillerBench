using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using KillerBench.Controls;
using KillerBench.Services;
using static BenchWindow;

/// <summary>Every key of the keyboard map that does something says what, in every language. A word that is too long at 9 px is left out, and then it needs a shorter one (the _Key names in Strings).</summary>
internal static class KeyboardWordsChecks
{
    internal static int Run()
    {
        using var desk = new FakeDesk { Elevated = true };
        return BenchWindow.Run(desk, window =>
        {
            ThemeManager.Apply(Theme.Dark);
            Pump(300);
            KeysStandAtTheStart(window);
            Invoke(window, "OnShortcuts", window, new RoutedEventArgs());
            Click(Named<Button>(window, "KsViewKeyboard"));
            var bare = new List<string>();
            foreach (double dpi in new[] { 1.0, 1.25 })
            {
                VisualTreeHelper.SetRootDpi(window, new DpiScale(dpi, dpi));
                foreach (var locale in Enum.GetValues<Locale>())
                {
                    LocaleManager.Apply(locale);
                    Invoke(window, "RefreshLanguage");
                    Pump(100);
                    int marked = 0;
                    for (int layer = 0; layer < Layers(window).Length; layer++)
                    {
                        Click(Layers(window)[layer]);
                        Pump(50);
                        if (dpi == 1 && locale is Locale.EnUS or Locale.De && Environment.GetEnvironmentVariable("TITLE_TABS_OUT") is { Length: > 0 } folder)
                        {
                            Pump(400);
                            TitleTabsChecks.Save(window, System.IO.Path.Combine(folder, $"map-{locale}-{layer}-{dpi * 100:0}.png"));
                        }
                        foreach (var key in Find<PaperKey>(Named<StackPanel>(window, "KsMapRows")).Where(key => key.Focusable))
                        {
                            marked++;
                            if (key.WordSize == 0) bare.Add($"{locale} at {dpi * 100:0}%: {UIElementAutomationPeer.CreatePeerForElement(key).GetName()}");
                        }
                    }
                    Expect(marked > 20, $"The map marks {marked} keys in {locale}.");
                }
            }
            Expect(bare.Count == 0, "Keys without a word:\n" + string.Join("\n", bare));
        }, "every key of the keyboard map says what it does in every language, at 100% and 125%.");
    }

    /// <summary>The list's keys start where their column does, on the left in English and on the right in Arabic.</summary>
    private static void KeysStandAtTheStart(KillerBench.Shell.MainWindow window)
    {
        LayoutDirection.Install();
        foreach (var locale in new[] { Locale.EnUS, Locale.Ar })
        {
            LocaleManager.Apply(locale);
            Invoke(window, "RefreshLanguage");
            Pump(300);
            // The list is made when it opens, in the language and direction of that moment.
            Invoke(window, "OnShortcuts", window, new RoutedEventArgs());
            Pump(500);
            Expect(Named<StackPanel>(window, "KsListHost").FlowDirection == LayoutDirection.For(LocaleManager.CultureFor(locale)), $"The list reads the way {locale} does.");
            var keys =Find<PaperKey>(Named<StackPanel>(window, "KsListHost")).Where(key => key.FlowDirection == FlowDirection.LeftToRight && key.Child is Panel).ToArray();
            Expect(keys.Length > 10, $"The list shows {keys.Length} shortcuts in {locale}.");
            foreach (var key in keys)
            {
                var row = (FrameworkElement)key.Parent;
                // The keys themselves, because the frame around them can be as wide as the column.
                double start = ((Panel)key.Child).Children.OfType<FrameworkElement>().Min(way => way.TransformToAncestor(row).TransformBounds(new Rect(way.RenderSize)).Left);
                Expect(Math.Abs(start - key.Margin.Left) < 1, $"A shortcut's keys stand {start:0.#} from the start of their column in {locale}.");
            }
            if (Environment.GetEnvironmentVariable("TITLE_TABS_OUT") is { Length: > 0 } folder) TitleTabsChecks.Save(window, System.IO.Path.Combine(folder, $"shortcuts-{locale}.png"));
            Invoke(window, "OnShortcuts", window, new RoutedEventArgs());
            Pump(500);
        }
        LocaleManager.Apply(Locale.EnUS);
        Invoke(window, "RefreshLanguage");
        Pump(100);
    }

    private static Button[] Layers(KillerBench.Shell.MainWindow window) => [.. Named<StackPanel>(window, "KsLayerTabs").Children.OfType<Button>()];
}
