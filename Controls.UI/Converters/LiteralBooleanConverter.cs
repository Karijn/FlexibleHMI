using VariabeleManager.Interfaces;
using System.Globalization;
using System.Windows.Data;

namespace Controls.UI.Converters;

internal sealed class LiteralBooleanConverter : IValueConverter
{
    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is string text && BooleanValueParser.TryParse(text, out var result) ? result : null;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is bool result ? result.ToString() : Binding.DoNothing;
}
