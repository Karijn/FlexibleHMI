using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using VariabeleManager.Interfaces;

namespace Controls.Converters;

public sealed class ColorBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is Brush brush) return brush;
        if (value is not string text || !ColorValue.TryParse(text, out var color)) throw new InvalidOperationException("Invalid effective color.");
        return new SolidColorBrush(Color.FromArgb(color.A, color.R, color.G, color.B));
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
