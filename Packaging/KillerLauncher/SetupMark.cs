using System.ComponentModel;
using System.Windows;
using KillerBench.Controls;

namespace KillerLauncher
{
    /// <summary>Gives a setup window the icon and the name as Branding draws them (Controls/AppMark.cs). A Windows contrast
    /// theme keeps the icon and the letters.</summary>
    internal static class SetupMark
    {
        /// <summary>Call it after InitializeComponent, which brings the window's own resources.</summary>
        internal static void Apply(Window window)
        {
            AppMark.Art = KillerFamily.Controls.WordmarkArt.Own;
            window.Resources["HeadingMarkerBrush"] = window.FindResource("Accent");
            window.Resources["CutPaper"] = !SystemParameters.HighContrast;
            void Changed(object? sender, PropertyChangedEventArgs e)
            {
                if (e.PropertyName == nameof(SystemParameters.HighContrast)) window.Resources["CutPaper"] = !SystemParameters.HighContrast;
            }
            SystemParameters.StaticPropertyChanged += Changed;
            window.Closed += (_, _) => SystemParameters.StaticPropertyChanged -= Changed;
        }
    }
}

namespace KillerBench.Services
{
    /// <summary>The one thing AppMark.cs reads from the app's own AppInfo: what a screen reader calls it.</summary>
    internal static class AppInfo
    {
        internal const string DisplayName = "KillerBench";
    }
}
