using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using VariabeleManager.Interfaces;

namespace Controls.Converters;

public sealed class LedLensBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is Brush suppliedBrush) return suppliedBrush;
        if (value is not string text || !ColorValue.TryParse(text, out var color)) throw new InvalidOperationException("Invalid effective LED color.");
        var baseColor = Color.FromArgb(color.A, color.R, color.G, color.B);
        var highlight = Color.FromArgb(color.A, Blend(color.R, 255, .48), Blend(color.G, 255, .48), Blend(color.B, 255, .48));
        double brightness = Math.Max(color.R, Math.Max(color.G, color.B)) / 255d;
        byte Edge(byte component) => Blend(Blend(component, 0, .65), 96, .3 * (1 - brightness));
        var edge = Color.FromArgb(color.A, Edge(color.R), Edge(color.G), Edge(color.B));
        var brush = new RadialGradientBrush
        {
            Center = new Point(.43, .36), GradientOrigin = new Point(.29, .22), RadiusX = .75, RadiusY = .75,
            GradientStops = new GradientStopCollection { new(highlight, 0), new(baseColor, .48), new(edge, 1) }
        };
        brush.Freeze();
        return brush;
    }

    private static byte Blend(byte from, byte to, double amount) => (byte)Math.Round(from + (to - from) * amount);
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
