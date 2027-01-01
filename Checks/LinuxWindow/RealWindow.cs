using System.Reflection;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KillerBench;
using KillerBench.Services;
using KillerBench.Shell;

/// <summary>The app itself, on a pretend computer and with settings of its own.</summary>
internal sealed class RealApp : App
{
    private static readonly string Home = Path.Combine(Path.GetTempPath(), "kb-window-" + Guid.NewGuid().ToString("N"));

    // Before anything else runs, so nothing here can reach the settings of whoever runs it.
    [ModuleInitializer]
    internal static void LeaveTheRealFilesAlone()
    {
        foreach (string name in new[] { "CONFIG", "DATA", "CACHE", "STATE" })
            Environment.SetEnvironmentVariable($"XDG_{name}_HOME", Directory.CreateDirectory(Path.Combine(Home, name)).FullName);
        Preferences.FilePath = Path.Combine(Home, "appearance.json");
        AppDomain.CurrentDomain.ProcessExit += (_, _) => { try { Directory.Delete(Home, true); } catch (IOException) { } };
    }

    /// <summary>The AppImage that the app finds itself in while it starts. The checks begin as a copy from a folder.</summary>
    internal static readonly string StartImage = Path.Combine(Home, "KillerBench.AppImage");
    internal static readonly Func<string?> NoImage = LinuxUpdate.AppImage;

    public static AppBuilder BuildAvaloniaApp()
    {
        File.WriteAllText(StartImage, "the one that runs");
        LinuxUpdate.AppImage = () => StartImage;
        Startup.Defaults();
        Args = ["--demo"];
        Desk.Current = new DemoDesk { Pace = TimeSpan.Zero };
        var builder = AppBuilder.Configure<RealApp>().UseSkia().With(Startup.Fonts(SkiaSharp.SKFontManager.Default.GetFontFamilies())).UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
        // The session sets the app up itself and leaves it without a lifetime, which is what holds the main window.
        var lifetime = typeof(AppBuilder).GetField("_lifetime", BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new MissingFieldException("AppBuilder._lifetime");
        lifetime.SetValue(builder, new ClassicDesktopStyleApplicationLifetime());
        return builder;
    }
}

/// <summary>The main window, driven by keys, mouse and text as the desktop would send them. All checks share it.</summary>
internal sealed class RealWindow
{
    private static readonly HeadlessUnitTestSession Session = HeadlessUnitTestSession.StartNew(typeof(RealApp), AvaloniaTestIsolationLevel.PerAssembly);
    private static readonly List<TopLevel> Tops = [];
    private static RealWindow? shared;

    internal MainWindow Window { get; } = Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: MainWindow window } ? window : throw new Exception("The app has no main window.");

    /// <summary>How high the window opened by itself.</summary>
    internal double FirstHeight { get; private set; }

    internal static Task Run(Func<RealWindow, Task> check) => Session.Dispatch(async () =>
    {
        if (shared is not { } real)
        {
            Control.LoadedEvent.AddClassHandler<TopLevel>((top, _) => { if (!Tops.Contains(top)) Tops.Add(top); });
            KillerBench.Controls.AnimationSwitch.On = false;   // what is looked at is at its end at once
            real = new RealWindow();
            LinuxUpdate.AppImage = RealApp.NoImage;
            real.Window.Show();
            real.Settle();
            real.FirstHeight = real.Window.Height;
            (real.Window.Width, real.Window.Height) = (1200, 800);
            real.Settle();
            shared = real;
        }
        await check(real);
        return true;
    }, CancellationToken.None);

    /// <summary>What can be seen in any open window of the app: menus, cards and dialogs have windows of their own.</summary>
    internal static IEnumerable<T> Shown<T>() where T : Control => Tops.Where(top => top.IsVisible).SelectMany(top => top.GetVisualDescendants().OfType<T>()).Where(control => control.IsEffectivelyVisible);

    internal T Named<T>(string name) where T : Control => Window.GetVisualDescendants().OfType<T>().FirstOrDefault(control => control.Name == name) ?? throw new Exception("There is no " + typeof(T).Name + " named " + name + ".");

    internal void Settle()
    {
        for (int i = 0; i < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Lets the window work until something is so.</summary>
    internal async Task Until(Func<bool> so, string what)
    {
        for (int i = 0; i < 250; i++)
        {
            Settle();
            if (so()) return;
            await Task.Delay(20);
        }
        throw new TimeoutException("Waited 5 seconds for " + what + ".");
    }

    internal void Click(Visual on)
    {
        var top = TopLevel.GetTopLevel(on) ?? throw new Exception("It isn't in a window.");
        var at = on.TranslatePoint(new Rect(on.Bounds.Size).Center, top) ?? throw new Exception("It has no place in its window.");
        top.MouseMove(at);
        top.MouseDown(at, MouseButton.Left);
        top.MouseUp(at, MouseButton.Left);
        Settle();
    }

    internal void Press(Key key, RawInputModifiers with = RawInputModifiers.None)
    {
        Window.KeyPress(key, with, PhysicalKey.None, null);
        Window.KeyRelease(key, with, PhysicalKey.None, null);
        Settle();
    }

    /// <summary>Saves what the window shows, to look at, when KILLERBENCH_WINDOW_SHOTS names a folder. A menu or a list that
    /// drops down has a window of its own, and any part of it names that one.</summary>
    internal void Shoot(string name, Visual? within = null)
    {
        if (Environment.GetEnvironmentVariable("KILLERBENCH_WINDOW_SHOTS") is not { Length: > 0 } folder) return;
        Settle();
        Directory.CreateDirectory(folder);
        (within is null ? Window : TopLevel.GetTopLevel(within))?.CaptureRenderedFrame()?.Save(Path.Combine(folder, name + ".png"), Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
    }
}
