// The WPF members KillerBench's shared files use that the kit leaves to each app.
global using Selector = Avalonia.Controls.Primitives.SelectingItemsControl;
global using static KillerBench.InheritedNames;
using System.Runtime.CompilerServices;
using Avalonia.Controls.Generators;

namespace KillerBench;

/// <summary>Properties every WPF element inherits, which the shared controls name without saying whose they are.</summary>
internal static class InheritedNames
{
    internal static AvaloniaProperty VisibilityProperty => KillerFamily.Compat.Wpf.VisibilityProperty;
    internal static AvaloniaProperty ToolTipProperty => Avalonia.Controls.ToolTip.TipProperty;
}

internal static class MemberExtensions
{
    extension(ItemContainerGenerator generator)
    {
        public Avalonia.Controls.Control? ContainerFromItem(object item) => Owner(generator).ContainerFromItem(item);

        /// <summary>A row was made or given another item, which is when WPF's generator tells.</summary>
        public EventHook<EventArgs> StatusChanged
        {
            get => new(Owner(generator), "status", handler =>
            {
                var list = Owner(generator);
                void Made(object? sender, ContainerPreparedEventArgs e) => handler(list, EventArgs.Empty);
                void Moved(object? sender, ContainerIndexChangedEventArgs e) => handler(list, EventArgs.Empty);
                list.ContainerPrepared += Made;
                list.ContainerIndexChanged += Moved;
                return () => { list.ContainerPrepared -= Made; list.ContainerIndexChanged -= Moved; };
            });
            set { }
        }
    }
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_owner")]
    private static extern ref ItemsControl Owner(ItemContainerGenerator generator);

    extension(ScrollChangedEventArgs e) { public double VerticalChange => e.OffsetDelta.Y; }

    public static void AppendText(this Avalonia.Controls.TextBox box, string text) => box.Text += text;

    /// <summary>The caret goes to the end, and the box scrolls to where its caret is.</summary>
    public static void ScrollToEnd(this Avalonia.Controls.TextBox box) => box.CaretIndex = box.Text?.Length ?? 0;

    // Text is drawn with gray smoothing at every size here, as the kit's Window asks for it.
    extension(TextRenderingMode) { public static TextRenderingMode Auto => TextRenderingMode.Antialias; }

    extension(ContextMenu menu)
    {
        public Style? ItemContainerStyle { get => menu.ItemContainerTheme; set => menu.ItemContainerTheme = value as Avalonia.Styling.ControlTheme; }
    }
}
