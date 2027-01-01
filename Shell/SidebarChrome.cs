using System.Windows;
using System.Windows.Controls;
using KillerBench.Controls;

namespace KillerBench.Shell
{
    /// <summary>Shared geometry and behavior for the sidebar chrome. The rail's own sizes are in RailSizes.cs, and the two here
    /// are Medium's.</summary>
    internal static class SidebarChrome
    {
        internal const double RailWidth = 32;
        internal const double RailButtonSize = 28;
        internal const double ResizeGripWidth = 5;

        /// <summary>
        /// Fades a sidebar's list out at the top and the bottom for as long as there is more behind that edge (ScrollFade).
        /// The borders an app painted its own fades with are put away.
        /// </summary>
        internal static void WireEdgeFades(ItemsControl list, params Border[] painted)
        {
            foreach (var border in painted) border.Visibility = Visibility.Collapsed;
            ScrollFade.SetEdges(list, FadeEdges.Top | FadeEdges.Bottom);
        }
    }
}
