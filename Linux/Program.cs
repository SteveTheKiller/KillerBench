using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using KillerBench.Services;

namespace KillerBench;

public partial class App : Application
{
    internal static string[] Args = [];
    internal static string? Option(string name) { int i = Array.IndexOf(Args, "--" + name); return i >= 0 && i + 1 < Args.Length ? Args[i + 1] : null; }
    public static bool DemoMode { get; private set; }
    /// <summary>The site's pictures are taken by the Windows app.</summary>
    public static bool ScreenshotMode => false;
    /// <summary>The window talks to a Wayland desktop itself, not through X11.</summary>
    internal static bool OnWayland => OperatingSystem.IsLinux() && Environment.GetEnvironmentVariable("WAYLAND_DISPLAY") is { Length: > 0 } && !Args.Contains("--x11");

    // Card header lines too long for the card fade and scroll like a tab title, as App.xaml.cs sets them on Windows.
    static App() => KillerFamily.Controls.CardBuilder.LineScroll = clip =>
    {
        Controls.TabTitleScroll.SetHoverSource(clip, clip);
        Controls.TabTitleScroll.PlayWhenShown(clip);
    };

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        DemoMode = Args.Contains("--demo");
        Preferences.Load();
        AppTheme.Configure();
        ThemeManager.Initialize();
        Shell.RailSizes.Init();
        Controls.AnimationSwitch.Start();
        KillerFamily.Layout.ShortcutHints.Initialize(Preferences.Get, Preferences.Set);
        KillerFamily.Compat.TreeExtensions.TrackInput();
        KillerFamily.Compat.SelectedText.Track();   // a closed list shows its choice in the new language
        if (OnWayland) { KillerFamily.Accessibility.ScreenReader.StartOnWayland(); KillerFamily.Compat.WaylandPointer.Start(); }
        Controls.AltDrag.Register();         // Alt+drag moves and Alt+right-drag sizes any window, as on Windows
        Controls.TextInputMenu.Register();   // the right-click card of every text box
        KillerFamily.Controls.WheelNotch.Register();   // a notch of the wheel goes as far as on Windows
        // An AppImage copy updates itself from this release asset. build/package-linux.ps1 gives it that name.
        LinuxUpdate.AppImageAsset = "KillerBench-x86_64.AppImage";
        LinuxUpdate.RememberImage();
        // What the desktop says about motion, its pointer and its icons, as Windows' settings do there.
        KillerFamily.Accessibility.DesktopMotion.Watch();
        // A tooltip sits inside a margin that holds its shadow, so it moves back by that margin.
        ToolTip.HorizontalOffsetProperty.OverrideDefaultValue<Control>(-8);
        CursorTheme.PlaceTips();
        IconTheme.Watch();
        ContentControl.ContentProperty.Changed.AddClassHandler<ToolTip>((tip, _) => KillerFamily.Layout.TooltipTextConverter.SetWrapContent(tip, true));
        KillerFamily.Accessibility.AccessibleControls.Initialize();
        KillerFamily.Theming.AccentShadow.Initialize();
        StateClasses.Watch();
        // The order of App.xaml: the controls, the workbench's own styles, the texts.
        foreach (string file in new[] { "Controls/Controls.xaml", "Themes/Instrument.xaml" })
            Resources.MergedDictionaries.Add(System.Windows.ResourceDictionary.Load(file));
        Resources.MergedDictionaries.Add(new System.Windows.ResourceDictionary { Source = new Uri("pack://application:,,,/Strings/en-US.xaml") });
        LocaleManager.Initialize();
        LayoutDirection.Install();
        FilmGrain.Initialize();
        // Linux desktops give no contrast palette, so while the desktop asks for high contrast the app shows Black with
        // no grain and saves neither, and goes back to the saved theme the moment it stops asking.
        KillerFamily.Accessibility.DesktopContrast.Changed += () =>
        {
            System.Windows.SystemParameters.Changed(nameof(System.Windows.SystemParameters.HighContrast));
            ThemeManager.StandIn(KillerFamily.Accessibility.DesktopContrast.High ? Theme.Black : null);
        };
        KillerFamily.Accessibility.DesktopContrast.Watch();
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new Shell.MainWindow();
            desktop.Exit += (_, _) => Preferences.Save();
        }
        base.OnFrameworkInitializationCompleted();
        // A copy from a folder or an AppImage has no package that tells the desktop its name and icon.
        if (OperatingSystem.IsLinux() && !DemoMode) _ = Task.Run(MenuEntry.Keep);
    }
}

internal static class Startup
{
    /// <summary>The app's own fonts, and the Windows faces the themes name as their closest faces here. One that is installed keeps its
    /// name: the system also picks it for scripts the app's own faces lack, and a stand-in without those letters would leave the text blank.</summary>
    internal static FontManagerOptions Fonts(IEnumerable<string> installed)
    {
        string code = KillerFamily.Controls.CodeFont.Pick(installed);
        var faces = new Dictionary<string, FontFamily>
        {
            ["Segoe UI"] = new("avares://KillerBench/Fonts/#Killer Sans UI"),
            ["Microsoft Sans Serif"] = new("Liberation Sans"), ["Consolas"] = new(code), ["Courier New"] = new(code),
        };
        var own = installed.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (string name in faces.Keys.Where(own.Contains).ToList()) faces.Remove(name);
        faces["Segoe MDL2 Assets"] = faces["Marlett"] = new("avares://KillerBench/Fonts/#Killer Icons");
        return new() { DefaultFamilyName = "avares://KillerBench/Fonts/#Killer Sans UI", FontFamilyMappings = faces };
    }

    /// <summary>What has to be set before the toolkit starts, in the app and in its checks.</summary>
    internal static void Defaults()
    {
        // WPF lets a button draw outside its own box; Avalonia cuts it off there (theme radios sit 8 px to the left).
        Visual.ClipToBoundsProperty.OverrideDefaultValue<Avalonia.Controls.Button>(false);
        // WPF registers pack: addresses; the shared files name their theme files and fonts with them.
        if (!UriParser.IsKnownScheme("pack")) UriParser.Register(new GenericUriParser(GenericUriParserOptions.GenericAuthority), "pack", -1);
    }
}

internal static class Program
{
    [System.Runtime.InteropServices.DllImport("libc.so.6", EntryPoint = "dlopen")]
    private static extern nint OpenLibrary(string path, int flags);

    /// <summary>Ties the text shaper that ships with the app to its own code. FreeType 2.14 loads the system's HarfBuzz for the whole process
    /// while fontconfig reads a font that isn't in its cache yet. A shaper still looking for its functions after that finds the system's, and the app crashes.</summary>
    private static void BindTextShaper()
    {
        const int now = 2;
        try { OpenLibrary(Path.Combine(AppContext.BaseDirectory, "libHarfBuzzSharp.so"), now); }
        catch (EntryPointNotFoundException) { }   // a C library from before 2.34, older than any FreeType that does this
    }

    [STAThread]
    public static void Main(string[] args)
    {
        // Asked by the package checks on a computer without a screen, so it comes before everything that belongs to a window.
        if (args is ["--version"]) { Console.WriteLine(typeof(Program).Assembly.GetName().Version?.ToString(3)); return; }
        App.Args = args;
        Startup.Defaults();
        if (OperatingSystem.IsLinux()) BindTextShaper();   // before anything looks for a font
        var app = AppBuilder.Configure<App>().UsePlatformDetect().With(Startup.Fonts(SkiaSharp.SKFontManager.Default.GetFontFamilies()))
            .LogToTrace(Avalonia.Logging.LogEventLevel.Warning);
        System.Diagnostics.Trace.Listeners.Add(new System.Diagnostics.TextWriterTraceListener(Console.Error));
        if (OperatingSystem.IsLinux())
            app = App.OnWayland
                ? app.With(new WaylandPlatformOptions { GlProfiles = [] }).UseWayland()
                : app.With(new X11PlatformOptions { RenderingMode = [X11RenderingMode.Software] });
        app.StartWithClassicDesktopLifetime(args);
    }
}
