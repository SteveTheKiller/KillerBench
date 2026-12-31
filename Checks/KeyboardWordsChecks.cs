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

    private static Button[] Layers(KillerBench.Shell.MainWindow window) => [.. Named<StackPanel>(window, "KsLayerTabs").Children.OfType<Button>()];
}
