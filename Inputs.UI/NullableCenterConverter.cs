using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Inputs.UI;

public sealed class NullableCenterConverter : IValueConverter
{
    public static NullableCenterConverter Instance { get; } = new();

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is double center ? center.ToString(culture) : "";

    public object? ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var text = ((string)value).Trim();
        if (text.Length == 0) return null;
        if (double.TryParse(text, NumberStyles.Float, culture, out var center) && double.IsFinite(center)) return center;
        return DependencyProperty.UnsetValue;
    }
}
