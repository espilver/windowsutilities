using System.Globalization;
using System.Windows.Data;

namespace WindowsUtilities.App.Converters;

/// <summary>
/// Converts between a string property and RadioButton IsChecked.
/// ConverterParameter = the value this radio represents.
/// Returns true if the value matches the parameter.
/// ConvertBack sets the value to the parameter when checked.
/// </summary>
public class RadioButtonConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value?.ToString() == parameter?.ToString();
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is true)
            return parameter?.ToString() ?? string.Empty;
        return Binding.DoNothing;
    }
}
