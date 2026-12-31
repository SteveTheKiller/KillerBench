using System;
using System.Globalization;
using System.Windows.Data;
using KillerFamily.Controls;

namespace KillerBench.Controls
{
    /// <summary>What an area's icon is besides its glyph. With "name" as its parameter this gives the Killer icon's name where the glyph's number
    /// stands for another one, and null where the number says it. The rest is for 98SE, which shows the glyphs: an icon that Windows 10's icon font
    /// may not have is drawn by the kit, over the place of the glyph, which is hidden. With a size as its parameter this gives the drawing, or null
    /// for an icon that comes from the font. Without one it gives the glyph's opacity.</summary>
    public sealed class AreaPicture : IValueConverter
    {
        public static AreaPicture Instance { get; } = new();

        /// <summary>The crossed-out eye, by the number that Windows 11's icon font has for it.</summary>
        internal const char EyeOff = '\uED1A';

        /// <summary>The power sign of Linux's area Starting up. Among the Killer icons it means switching off.</summary>
        private const char Power = '\uE7E8';

        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            char icon = value is string { Length: 1 } text ? text[0] : default;
            if (parameter is "name") return icon == Power ? "startup" : null;
            bool drawn = icon == EyeOff;
            if (parameter is null) return drawn ? 0.0 : 1.0;
            return drawn ? new DrawnIcon(IconDrawing.EyeOff, double.Parse(parameter.ToString()!, CultureInfo.InvariantCulture)) : null;
        }

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}
