// WPF's commands, as far as the shared shortcut table uses them: a name, the keys for it, and what it runs in the window.
using System.Windows.Input;

namespace System.Windows.Input
{
    public sealed class RoutedUICommand;
}

namespace KillerBench.Shell
{
    internal sealed class KeyGestureConverter
    {
        // Avalonia takes a digit for the number of a key in its list, so 1 would be Cancel. WPF means the key with the 1 on it.
        internal object? ConvertFromInvariantString(string keys) =>
            Avalonia.Input.KeyGesture.Parse(keys is [.., '+', >= '0' and <= '9'] ? keys[..^1] + "D" + keys[^1] : keys);
    }

    internal sealed record KeyBinding(RoutedUICommand Command, KeyGesture Gesture);

    internal sealed class CommandEventArgs { internal bool Handled { get; set; } internal bool CanExecute { get; set; } }

    internal sealed record CommandBinding(RoutedUICommand Command, RoutedEventHandler Execute, Action<object, CommandEventArgs> CanExecute);

    public partial class MainWindow
    {
        private List<KeyBinding> InputBindings { get; } = [];
        private List<CommandBinding> CommandBindings { get; } = [];

        // On the way up, so a key that the focused control uses itself never runs a command, as in WPF.
        private void InitializeCommands() => AddHandler(KeyDownEvent, (_, e) =>
        {
            if (InputBindings.LastOrDefault(binding => binding.Gesture.Matches(e)) is not { } pressed) return;
            if (CommandBindings.LastOrDefault(binding => binding.Command == pressed.Command) is not { } command) return;
            var asked = new CommandEventArgs();
            command.CanExecute(this, asked);
            if (!asked.CanExecute) return;
            command.Execute(this, new RoutedEventArgs());
            e.Handled = true;
        }, RoutingStrategies.Bubble);
    }
}
