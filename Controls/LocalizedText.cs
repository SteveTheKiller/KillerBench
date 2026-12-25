using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace KillerBench.Controls;

/// <summary>
/// Looks up text that code builds at run time in the active string resources, so section names,
/// workflow titles and Engine choices follow the selected language. A missing key keeps the
/// Engine's English text instead of showing the key.
/// </summary>
public static partial class LocalizedText
{
    public static string Get(string key) => Application.Current?.TryFindResource(key) as string ?? key;

    public static string Format(string key, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, Get(key), args);

    /// <summary>What the engine said, in the selected language. The engine writes in English, and what has no translation stays that way.
    /// A text that is in the selected language already comes back as it is. For showing only: records, the raw output and what is copied stay English.</summary>
    public static string Of(string english) => Services.EngineTexts.Of(english);

    /// <summary>A report is saved in the language that the window shows it in.</summary>
    public static Engine.Core.Checks.ReportLanguage ForReport => new(Services.LocaleManager.LanguageTag, Of);

    public static string Choice(Enum value) =>
        Application.Current?.TryFindResource("Str_Choice_" + value.GetType().Name + "_" + value) as string
        ?? value.ToString();
}

/// <summary>Shows an Engine enum choice, such as a BitLocker operation, in the selected language.</summary>
public sealed class ChoiceLabelConverter : IValueConverter
{
    public static ChoiceLabelConverter Instance { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is Enum choice ? LocalizedText.Choice(choice) : value?.ToString() ?? "";

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Binding.DoNothing;
}
