using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using VariabeleManager.Interfaces;

namespace ButtonsControl;

public sealed class ButtonTextBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not string text || !ColorValue.TryParse(text, out var color))
            throw new InvalidOperationException("Invalid effective color.");

        var background = SystemColors.ControlColor;
        double alpha = color.A / 255d;
        double Linear(double channel)
        {
            channel /= 255d;
            return channel <= 0.04045 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
        }
        double luminance = 0.2126 * Linear(color.R * alpha + background.R * (1 - alpha))
            + 0.7152 * Linear(color.G * alpha + background.G * (1 - alpha))
            + 0.0722 * Linear(color.B * alpha + background.B * (1 - alpha));
        return luminance > 0.179 ? Brushes.Black : Brushes.White;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
