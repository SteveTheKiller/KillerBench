using System.Reflection;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using KillerBench.Engine;

/// <summary>Raw transcript completeness, export source identity and accessible names in the live shell.</summary>
internal static class ShellHandoffUiChecks
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

    private static MethodInfo Method(string name) => typeof(KillerBench.Shell.MainWindow).GetMethod(name, Flags) ??
        throw new Exception("The window has no " + name + " anymore.");
    private static FieldInfo Field(string name) => typeof(KillerBench.Shell.MainWindow).GetField(name, Flags) ??
        throw new Exception("The window has no " + name + " anymore.");
    private static T Is<T>(object? value) => value is T found ? found : throw new Exception("Expected a " + typeof(T).Name + " and got " + (value ?? "nothing") + ".");

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool GetKeyboardState(byte[] state);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool SetKeyboardState(byte[] state);

    private static void RaiseZeroKeyUp(Window window, bool shift)
    {
        var original = new byte[256];
        GetKeyboardState(original);
        var held = new byte[256];
        held[0x11] = held[0xA2] = 0x80;   // Ctrl and left Ctrl: WPF reads the sided key
        if (shift) held[0x10] = held[0xA0] = 0x80;
        try
        {
            SetKeyboardState(held);
            window.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
                Is<PresentationSource>(PresentationSource.FromVisual(window)), 0, System.Windows.Input.Key.D0)
                { RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyUpEvent });
        }
        finally { SetKeyboardState(original); }
    }

    internal static void Run(KillerBench.Shell.MainWindow window)
    {
        T Get<T>(string name) => (T)window.FindName(name);
        string Resource(string key) => (string)window.FindResource(key);
        string NameOf(UIElement element) => Is<AutomationPeer>(UIElementAutomationPeer.CreatePeerForElement(element)).GetName();

        Require(NameOf(Get<Slider>("ProfileAge")) == Resource("Str_Profile_MinimumAge"),
            "The profile age slider is named by its visible label");
        Require(NameOf(Get<ListBox>("ProfileSelection")) == Resource("Str_Profile_SelectAfterReview"),
            "The profile selection list is named by its visible heading");

        Require(Get<CheckBox>("UpdateThirdParty").Visibility == Visibility.Collapsed &&
            Get<Expander>("ThirdPartyUpdateSection").Visibility == Visibility.Collapsed,
            "Third-party application updates are hidden while they are turned off");

        foreach (bool guarded in new[] { false, true })
        {
            string marker = "Final BitLocker fixture line " + (guarded ? "guarded" : "ordinary");
            RunBitLocker(window, marker, guarded);
            Require(Get<TextBox>("EvidenceBox").Text.Contains(marker, StringComparison.Ordinal),
                "The final BitLocker result lines reach Raw output (" + (guarded ? "guarded" : "ordinary") + " branch)");
        }

        var register = Method("RegisterWorkflowResult");
        var begin = Method("BeginWorkflowOutput");
        var picker = typeof(KillerBench.Shell.MainWindow).GetMethod("CreateExportPicker", Flags)
            ?? throw new Exception("Export must build its save picker in one place so the source it names can be checked.");
        var sources = Get<ListBox>("SourcesList");
        register.Invoke(window, [new WorkflowResult(WorkflowKind.Services, "fixture", DateTimeOffset.UtcNow, "Needs attention",
            [new("Fixture A", CheckState.Attention, "Run A")], [], "fixture-a.json"), "Run A", false]);
        string first = ((TextBlock)((ListBoxItem)sources.SelectedItem).Content).Text;
        begin.Invoke(window, [WorkflowKind.Network, false]);
        var duringRun = Is<KillerBench.Controls.FileDialog>(picker.Invoke(window, []));
        Require(duringRun.Title.Contains(first, StringComparison.Ordinal) && duringRun.Title.Contains("earlier", StringComparison.OrdinalIgnoreCase),
            "Export during a live run names the earlier report it will save: " + duringRun.Title);
        register.Invoke(window, [new WorkflowResult(WorkflowKind.Network, "fixture", DateTimeOffset.UtcNow.AddSeconds(1), "Needs attention",
            [new("Fixture B", CheckState.Attention, "Run B")], [], "fixture-b.json"), "Run B", false]);
        var afterRun = Is<KillerBench.Controls.FileDialog>(picker.Invoke(window, []));
        Require(!afterRun.Title.Contains("earlier", StringComparison.OrdinalIgnoreCase),
            "After the new run completes, Export uses the new result");
        Console.WriteLine("PASS: final BitLocker output reaches Raw output, export names its source during a live run, and profile controls have accessible names.");

        var zoomKey = typeof(KillerBench.Shell.MainWindow).GetMethod("HandleZoomKey", Flags)
            ?? throw new Exception("Interface zoom needs a keyboard handler.");
        var scaleField = Field("appScale");
        var preference = typeof(KillerBench.Shell.MainWindow).Assembly.GetType("KillerBench.Services.Preferences")?.GetMethod("Get", BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new Exception("The saved zoom can't be read back.");
        const System.Windows.Input.ModifierKeys chord = System.Windows.Input.ModifierKeys.Control | System.Windows.Input.ModifierKeys.Shift;
        double Zoom(System.Windows.Input.Key key, System.Windows.Input.ModifierKeys modifiers = chord)
        {
            Require(Is<bool>(zoomKey.Invoke(window, [key, modifiers])), "Zoom key " + modifiers + "+" + key + " is handled");
            return Is<double>(scaleField.GetValue(window));
        }
        Require(Zoom(System.Windows.Input.Key.D0) == 1 && Zoom(System.Windows.Input.Key.OemPlus) == 1.05 && Zoom(System.Windows.Input.Key.Add) == 1.1 &&
            Zoom(System.Windows.Input.Key.OemMinus) == 1.05 && (string?)preference.Invoke(null, ["AppScale"]) == "1.05" &&
            Zoom(System.Windows.Input.Key.Subtract) == 1 && Zoom(System.Windows.Input.Key.OemPlus) == 1.05 && Zoom(System.Windows.Input.Key.NumPad0) == 1,
            "Ctrl+Shift+Plus, Minus and 0 step and reset the whole-app zoom and save it");
        Require(!Is<bool>(zoomKey.Invoke(window, [System.Windows.Input.Key.OemPlus, System.Windows.Input.ModifierKeys.Control])),
            "Ctrl alone does not change the interface zoom");
        Console.WriteLine("PASS: interface zoom is keyboard-operable with Ctrl+Shift+Plus, Minus and 0, and persists.");

        // Windows takes the key-down of Ctrl+Shift+0 for its input language switch, so only the key-up arrives.
        Zoom(System.Windows.Input.Key.OemPlus);
        RaiseZeroKeyUp(window, shift: false);
        Require(Is<double>(scaleField.GetValue(window)) == 1.05, "The key-up of Ctrl+0 leaves the interface zoom alone");
        RaiseZeroKeyUp(window, shift: true);
        Require(Is<double>(scaleField.GetValue(window)) == 1, "The key-up of Ctrl+Shift+0 resets the interface zoom");
        Console.WriteLine("PASS: Ctrl+Shift+0 resets the interface zoom when Windows delivers only its key-up.");

        var hold = typeof(KillerBench.Shell.MainWindow).GetMethods(Flags).Single(method => method.Name.EndsWith("HoldUpdateForRepair", StringComparison.Ordinal));
        var defender = new DelayedDefenderHost();
        Field("createDefenderScanHost").SetValue(window, (Func<KillerBench.Engine.Security.IDefenderScanHost>)(() => defender));
        Get<ComboBox>("DefenderScanChoice").SelectedIndex = 1;
        var scan = Is<Task>(Method("RunDefenderScanAsync").Invoke(window, [true]));
        Require(!scan.IsCompleted && Is<bool>(hold.Invoke(window, [])), "A confirmed Defender request holds close and self-update while it is being prepared");
        defender.Protection.SetException(new InvalidOperationException("Fixture provider ended the request."));
        while (!scan.IsCompleted) System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Background);
        scan.GetAwaiter().GetResult();
        Require(!Is<bool>(hold.Invoke(window, [])), "The Defender hold ends once the request has an outcome");
        Console.WriteLine("PASS: a confirmed Defender request holds close and self-update until its immediate outcome is recorded.");
    }

    private sealed class DelayedDefenderHost : KillerBench.Engine.Security.IDefenderScanHost
    {
        internal readonly TaskCompletionSource<WorkflowCheck> Protection = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool IsAdministrator() => true;
        public bool RebootPending() => false;
        public Task<WorkflowCheck> ReadProtectionAsync(CancellationToken token) => Protection.Task;
        public Task<WorkflowCheck> ReadHistoryAsync(CancellationToken token) => throw new InvalidOperationException("Not reached.");
        public Task<KillerBench.Engine.Infrastructure.ToolResult> StartAsync(KillerBench.Engine.Security.DefenderScanType type, CancellationToken token) =>
            throw new InvalidOperationException("No Defender scan is started by this check.");
    }

    private static void RunBitLocker(KillerBench.Shell.MainWindow window, string marker, bool guarded)
    {
        var outcomeType = typeof(KillerBench.Shell.MainWindow).GetNestedType("BitLockerOperationOutcome", BindingFlags.NonPublic) ??
            throw new Exception("The window has no BitLockerOperationOutcome anymore.");
        object? outcome = guarded
            ? Activator.CreateInstance(outcomeType, "Fixture detail", true, new[] { marker }, "BitLocker fixture", (KillerBench.Engine.Core.Texts.Phrase)$"The fixture is done", "fixture-journal.json", "Nothing further")
            : Activator.CreateInstance(outcomeType, "Fixture detail", true, new[] { marker }, null, null, null, null);
        var returning = typeof(ShellHandoffUiChecks).GetMethod(nameof(Returning), BindingFlags.Static | BindingFlags.NonPublic) ??
            throw new Exception("This check has no " + nameof(Returning) + ".");
        object? operation = returning.MakeGenericMethod(outcomeType).Invoke(null, [outcome]);
        var task = Is<Task>(Method("RunBitLockerOperationAsync").Invoke(window, [operation]));
        Require(task.IsCompleted, "The inert BitLocker fixture completes without a provider");
        task.GetAwaiter().GetResult();
    }

    private static Func<CancellationToken, Task<T>> Returning<T>(T value) => _ => Task.FromResult(value);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
