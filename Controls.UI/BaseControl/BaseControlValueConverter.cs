using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace Controls.UI;

public sealed class BaseControlValueConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        Color color when targetType == typeof(Brush) => new SolidColorBrush(color),
        Brush brush when targetType == typeof(Brush) => brush,
        double number when targetType == typeof(Thickness) => new Thickness(number),
        double number when targetType == typeof(CornerRadius) => new CornerRadius(number),
        _ => throw new InvalidOperationException($"Cannot convert {value?.GetType()} to {targetType}.")
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
