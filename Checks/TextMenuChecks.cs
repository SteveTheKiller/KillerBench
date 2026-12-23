using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

internal static class TextMenuChecks
{
    private static readonly string[] Names = ["Cut", "Copy", "Paste", "Undo", "Redo", "Select all"];

    internal static void Run(Window owner)
    {
        var explicitStyle = new TextBox { Style = (Style)owner.FindResource("DarkTextBox"), Text = "Fixture" };
        var readOnly = new TextBox { Text = "Fixture", IsReadOnly = true };
        var rich = new RichTextBox();
        var password = new PasswordBox { Password = "Fixture" };
        var customMenu = new ContextMenu();
        var custom = new TextBox { ContextMenu = customMenu };
        var content = new StackPanel();
        foreach (var box in new Control[] { explicitStyle, readOnly, rich, password, custom }) content.Children.Add(box);
        var dialog = new Window { Owner = owner, Content = content, Width = 300, Height = 200, ShowInTaskbar = false };
        try
        {
            dialog.Show();
            dialog.UpdateLayout();
            dialog.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            foreach (var box in new Control[] { explicitStyle, rich, password }) RequireCard(box, box.GetType().Name);

            // Nothing is selected yet, so there is nothing to cut or copy.
            RequireLit(explicitStyle, cut: false, copy: false, "a text box with nothing selected");
            Card(explicitStyle).Single(tile => AutomationProperties.GetName(tile) == "Select all").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            if (explicitStyle.SelectedText != "Fixture") throw new InvalidOperationException("Select all must select the box's text.");
            RequireLit(explicitStyle, cut: true, copy: true, "a text box with its text selected");
            readOnly.SelectAll();
            RequireLit(readOnly, cut: false, copy: true, "a read-only box");
            password.SelectAll();
            RequireLit(password, cut: false, copy: false, "a password box");

            var keyboardBox = new RichTextBox();
            content.Children.Add(keyboardBox);
            dialog.UpdateLayout();
            keyboardBox.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(keyboardBox),
                Environment.TickCount, Key.Apps) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            if (keyboardBox.ContextMenu is null)
                throw new InvalidOperationException("The keyboard context action must expose the same family menu.");
            if (!ReferenceEquals(custom.ContextMenu, customMenu))
                throw new InvalidOperationException("An explicitly assigned text menu must remain unchanged.");
            Console.WriteLine("PASS: family text cards cover separately styled dialog text, rich text and passwords, light only what each box can do, and preserve explicit menus.");
        }
        finally { dialog.Close(); }
    }

    /// <summary>Requires a right-click on the box to bring up the six tiles, in order and by name.</summary>
    internal static void RequireCard(Control box, string name)
    {
        string[] shown = [.. Card(box).Select(AutomationProperties.GetName)];
        if (!shown.SequenceEqual(Names))
            throw new InvalidOperationException($"{name} must open the family text card with {string.Join(", ", Names)}, not {(shown.Length == 0 ? "no tiles" : string.Join(", ", shown))}.");
    }

    private static void RequireLit(Control box, bool cut, bool copy, string what)
    {
        var lit = Card(box).ToDictionary(AutomationProperties.GetName, tile => tile.IsEnabled);
        if ((lit["Cut"], lit["Copy"], lit["Select all"]) != (cut, copy, true))
            throw new InvalidOperationException($"In {what}, Cut must be {cut}, Copy {copy} and Select all True, not {lit["Cut"]}, {lit["Copy"]} and {lit["Select all"]}.");
    }

    /// <summary>The tiles a right-click on the box brings up, without opening the card.</summary>
    private static Button[] Card(Control box)
    {
        box.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Right)
            { RoutedEvent = UIElement.PreviewMouseRightButtonDownEvent });
        // WPF raises this one as the menu is about to open, from the mouse and the keyboard alike, and keeps its constructor to itself.
        box.RaiseEvent((ContextMenuEventArgs)Activator.CreateInstance(typeof(ContextMenuEventArgs),
            BindingFlags.Instance | BindingFlags.NonPublic, null, [box, true], null)!);
        return box.ContextMenu is { } menu ? [.. Within(menu).OfType<Button>()] : [];

        static IEnumerable<DependencyObject> Within(DependencyObject root)
        {
            yield return root;
            foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
                foreach (var found in Within(child)) yield return found;
        }
    }
}
