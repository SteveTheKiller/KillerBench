using System.Windows;
using KillerBench.Shell;

namespace KillerBench;

public partial class App : Application
{
    // Card header lines too long for the card fade, scroll once after the card opens and again under the
    // pointer, like a tab title; set here so the tests get it too.
    static App()
    {
        KillerFamily.Controls.SelectedWords.DrawOverSelection();
        KillerFamily.Controls.CardBuilder.LineScroll = clip =>
        {
            Controls.TabTitleScroll.SetHoverSource(clip, clip);
            Controls.TabTitleScroll.PlayWhenShown(clip);
        };
    }

    private bool _commandLine;
    public static bool DemoMode { get; private set; }
    public static bool ScreenshotMode { get; private set; }

    public static bool IsDemoArgument(string value) =>
        string.Equals(value, "--demo", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(value, "/demo", StringComparison.OrdinalIgnoreCase);

    public static bool IsScreenshotArgument(string value) =>
        string.Equals(value, "--demo-screenshot", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(value, "/demo-screenshot", StringComparison.OrdinalIgnoreCase);

    protected override void OnStartup(StartupEventArgs e)
    {
        // The elevated machine-update helper (Services/TrustedUpdate.cs) runs headless and exits.
        if (e.Args.Length > 0 && string.Equals(e.Args[0], Services.TrustedUpdate.HelperArgument, StringComparison.OrdinalIgnoreCase))
        {
            Shutdown(Services.TrustedUpdate.Apply(e.Args));
            return;
        }
        KillerFamily.Accessibility.AccessibleControls.Initialize();
        KillerFamily.Theming.AccentShadow.Initialize();
        Controls.SharpEdges.Install();
        Controls.AltDrag.Register();   // Alt+drag moves any window (Controls/AltDrag.cs)
        KillerFamily.Controls.WheelScroll.Register();   // Controls/WheelScroll.cs - the family wheel step
        Services.AppTheme.Configure();
        var cli = KillerFamily.CommandLine.CommandLineEntry.GetArguments(e.Args, Cli.CommandEngine.CommandNames);
        if (cli != null)
        {
            _commandLine = true;
            _ = RunCommandAsync(cli);
            return;
        }
        if (TryRunInstallerCommand(e)) return;
        // The first drawing. A start that a hung graphics driver keeps from it ends and is tried once more without the graphics
        // card, by a portable copy through its launcher (Shell/DrawingGuard.cs). Only the switches named here open the window.
        KillerFamily.Shell.DrawingGuard.Watch(e.Args, "KILLERBENCH_LAUNCHER",
            ["--demo", "/demo", "--demo-screenshot", "/demo-screenshot", "--lang-file", Services.FinishUpdate.FailedArgument]);
        ScreenshotMode = e.Args.Any(IsScreenshotArgument);
        DemoMode = ScreenshotMode || e.Args.Any(IsDemoArgument);
        WindowsEngine.Register();
        Services.Preferences.Load();
        KillerFamily.Layout.ShortcutHints.Initialize(Services.Preferences.Get, Services.Preferences.Set);
        Services.ThemeManager.Initialize();
        Shell.RailSizes.Init();
        Controls.AnimationSwitch.Start();
        Services.FilmGrain.Initialize();
        // The family LocaleManager reads and writes "Locale" through the theme settings hooks.
        // Demo screenshots are always English, without touching the saved language.
        if (ScreenshotMode)
        {
            var saved = Services.ThemeManager.GetSetting;
            Services.ThemeManager.GetSetting = key => key == "Locale" ? nameof(Services.Locale.EnUS) : saved(key);
            Services.LocaleManager.Initialize();
            Services.ThemeManager.GetSetting = saved;
        }
        else
        {
            // --lang-file <path>: translator test mode (Services/LocaleManager.cs).
            int langFile = Array.FindIndex(e.Args, a => string.Equals(a, "--lang-file", StringComparison.OrdinalIgnoreCase));
            if (langFile >= 0 && langFile + 1 < e.Args.Length)
                Services.LocaleManager.ExternalFile = System.IO.Path.GetFullPath(e.Args[langFile + 1]);
            Services.LocaleManager.Initialize();
        }
        base.OnStartup(e);
        // Right-to-left languages turn every window, menu and tooltip around (Services/LayoutDirection.cs).
        Services.LayoutDirection.Install();
        Controls.ContextMenuFlip.Register();   // a card that flips at a screen edge keeps the 5px gap
        // Every window (dialogs, pickers) takes the family UI face from the active theme unless it sets
        // its own, so no dialog falls back to the system Segoe UI.
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((s, _) =>
        {
            if (s is Window w && DependencyPropertyHelper.GetValueSource(w, System.Windows.Controls.Control.FontFamilyProperty).BaseValueSource == BaseValueSource.Default)
                w.SetResourceReference(System.Windows.Controls.Control.FontFamilyProperty, "UiFont");
        }));
        if (TryRunUninstall(e)) return;
        // The main window is created here instead of through StartupUri, so the installer and
        // uninstall hand-offs can exit without one.
        if (!DemoMode) Shell.MainWindow.SavedResults = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KillerBench", "Workflows");
        new MainWindow().Show();
    }
    protected override void OnExit(ExitEventArgs e)
    {
        // Only a run that loaded preferences may write them back; installer and update hand-offs
        // exit before Load and would otherwise replace the saved file with an empty one.
        if (!_commandLine && Services.Preferences.Loaded) Services.Preferences.Save();
        base.OnExit(e);
    }

    private async Task RunCommandAsync(string[] args)
    {
        int code;
        try
        {
            Services.CliConsole.AttachToParent();
            using var output = new System.IO.StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true };
            using var error = new System.IO.StreamWriter(Console.OpenStandardError()) { AutoFlush = true };
            Console.SetOut(output);
            Console.SetError(error);
            code = await Task.Run(() => Cli.CommandEngine.RunAsync(args));
        }
        catch (Exception error)
        {
            try { Console.Error.WriteLine(error.Message); } catch { }
            code = 1;
        }
        Shutdown(code);
    }
}
