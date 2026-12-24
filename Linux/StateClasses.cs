using KillerBench.Controls;

namespace KillerBench;

/// <summary>Two attached properties that styles ask for, as style classes. A style here can only compare a property whose type
/// it knows, and the shared code keeps its properties without one. translate.py writes the same class names.</summary>
internal static class StateClasses
{
    internal static void Watch()
    {
        SideTabFace.IsOpenProperty.Changed.AddClassHandler<StyledElement>((element, change) => element.Classes.Set("tab-open", change.NewValue is true));
        MachineMapPanel.IsDrawnProperty.Changed.AddClassHandler<StyledElement>((element, change) => element.Classes.Set("drawn", change.NewValue is true));
    }
}
