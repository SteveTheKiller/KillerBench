using System;
using System.Globalization;
using System.Windows.Data;
using KillerFamily.Controls;

namespace KillerBench.Controls
{
    /// <summary>An area's icon that Windows 10's icon font may not have is drawn by the kit instead, over the place of the glyph, which is hidden.
    /// With a size as its parameter this gives the drawing, or null for an icon that comes from the font. Without one it gives the glyph's opacity.</summary>
    public sealed class AreaPicture : IValueConverter
    {
        public static AreaPicture Instance { get; } = new();

        /// <summary>The crossed-out eye, by the number that Windows 11's icon font has for it.</summary>
        internal const char EyeOff = '\uED1A';

        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            bool drawn = value is string { Length: 1 } icon && icon[0] == EyeOff;
            if (parameter is null) return drawn ? 0.0 : 1.0;
            return drawn ? new DrawnIcon(IconDrawing.EyeOff, double.Parse(parameter.ToString()!, CultureInfo.InvariantCulture)) : null;
        }

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}
