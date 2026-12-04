using VariabeleManager.Interfaces;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace Controls.UI.Converters;

internal sealed class LiteralColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is string text && ColorValue.TryParse(text, out var color)
            ? Color.FromArgb(color.A, color.R, color.G, color.B) : Binding.DoNothing;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is Color color ? $"#{color.A:X2}{color.R:X2}{color.G:X2}{color.B:X2}" : Binding.DoNothing;
}
