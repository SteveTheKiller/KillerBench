using System.Globalization;
using System.Windows.Data;
using KillerBench.Engine.Windows;

namespace KillerBench.Controls;

/// <summary>Shows a choice that the engine names in English, or a number of days, in the selected language. The choice itself stays as the engine knows it.</summary>
public sealed class EngineTextConverter : IValueConverter
{
    public static EngineTextConverter Instance { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        double days => LocalizedText.Of(WindowsBench.Days((long)days)),
        string choice => LocalizedText.Of(choice),
        _ => ""
    };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}
