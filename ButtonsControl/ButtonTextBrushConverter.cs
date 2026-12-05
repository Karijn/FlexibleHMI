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
        var background = SystemColors.ControlColor;
        double Linear(double channel)
        {
            channel /= 255d;
            return channel <= 0.04045 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
        }
        double Luminance(byte r, byte g, byte b, double alpha) =>
            0.2126 * Linear(r * alpha + background.R * (1 - alpha)) +
            0.7152 * Linear(g * alpha + background.G * (1 - alpha)) +
            0.0722 * Linear(b * alpha + background.B * (1 - alpha));
        double luminance;
        if (value is string text && ColorValue.TryParse(text, out var color))
            luminance = Luminance(color.R, color.G, color.B, color.A / 255d);
        else if (value is SolidColorBrush solid)
            luminance = Luminance(solid.Color.R, solid.Color.G, solid.Color.B, solid.Color.A / 255d * solid.Opacity);
        else if (value is GradientBrush gradient && gradient.GradientStops.Count > 0)
            luminance = gradient.GradientStops.Average(stop => Luminance(stop.Color.R, stop.Color.G, stop.Color.B, stop.Color.A / 255d * gradient.Opacity));
        else if (value is Brush)
            luminance = Luminance(background.R, background.G, background.B, 1);
        else
            throw new InvalidOperationException("Invalid effective color or brush.");
        return luminance > 0.179 ? Brushes.Black : Brushes.White;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
