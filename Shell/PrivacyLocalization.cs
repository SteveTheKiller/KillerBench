using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using KillerBench.Engine.Security;

namespace KillerBench.Controls
{
    public sealed class PrivacyTextConverter : IValueConverter
    {
        public static PrivacyTextConverter Instance { get; } = new();

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
        {
            PrivacyChoice choice when parameter as string == "Impact" => LocalizedText.Get("Str_PrivacyArea_" + choice.Area + "_Impact"),
            PrivacyChoice choice => NameOf(choice),
            PrivacyBooleanSettingDefinition setting => NameOf(setting),
            _ => ""
        };

        /// <summary>The name that a part of the privacy check or one of its settings has in the window's language. Null for anything else.</summary>
        public static string? NameOf(string title) =>
            PrivacyCatalog.All.FirstOrDefault(choice => choice.Title == title) is { } part ? NameOf(part)
            : PrivacyBooleanSettingCatalog.All.FirstOrDefault(setting => setting.Title == title) is { } one ? NameOf(one) : null;

        private static string NameOf(PrivacyChoice choice) => LocalizedText.Get("Str_PrivacyArea_" + choice.Area + "_Title");
        private static string NameOf(PrivacyBooleanSettingDefinition setting) => LocalizedText.Get("Str_PrivacySetting_" + setting.Key.Replace('-', '_') + "_Title");

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
    }
}

namespace KillerBench.Shell
{
    public partial class MainWindow
    {
        private void RefreshPrivacyLanguage()
        {
            Refresh(PrivacyAreas);
            Refresh(PrivacyBooleanSettingChoice);
            ShowPrivacyUndo();

            static void Refresh(DependencyObject element)
            {
                if (element is TextBlock text) text.GetBindingExpression(TextBlock.TextProperty)?.UpdateTarget();
                if (element is CheckBox check)
                {
                    check.GetBindingExpression(ContentControl.ContentProperty)?.UpdateTarget();
                    check.GetBindingExpression(FrameworkElement.ToolTipProperty)?.UpdateTarget();
                }
                for (int i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
                    Refresh(VisualTreeHelper.GetChild(element, i));
            }
        }
    }
}
