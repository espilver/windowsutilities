using System.Globalization;
using System.Windows;
using System.Windows.Data;
using WindowsUtilities.App.ViewModels;

namespace WindowsUtilities.App.Converters;

public class ViewModelToBooleanConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value == null || parameter == null) return false;

        string? targetVmName = parameter.ToString();
        string currentVmName = value.GetType().Name;

        return currentVmName.Equals(targetVmName, StringComparison.OrdinalIgnoreCase);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return Binding.DoNothing;
    }
}
