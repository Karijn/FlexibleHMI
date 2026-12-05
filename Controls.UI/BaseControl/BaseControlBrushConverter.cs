using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace Controls.UI;

/// <summary>Uses the brush override when present, otherwise the direct or bound color.</summary>
public sealed class BaseControlBrushConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values[0] is Brush brush) return brush;
        if (values[1] is Color color) return new SolidColorBrush(color);
        return System.Windows.DependencyProperty.UnsetValue;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
