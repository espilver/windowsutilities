using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using WindowsUtilities.App.Localization;

namespace WindowsUtilities.App.Converters
{
    public class InvertedBooleanToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool b)
            {
                return b ? Visibility.Collapsed : Visibility.Visible;
            }
            return Visibility.Visible;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotImplementedException();
    }

    public class BooleanToArchivedTextConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool b)
            {
                return b 
                    ? (LocalizationManager.Instance.GetString("PU_BackToUpdates") ?? "Volver") 
                    : (LocalizationManager.Instance.GetString("PU_ViewArchived") ?? "Ver archivados");
            }
            return string.Empty;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotImplementedException();
    }
}
