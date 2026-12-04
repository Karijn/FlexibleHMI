using VariabeleManager.Interfaces;
using System.Globalization;
using System.Windows.Data;

namespace VUMeter.UI;

/// <summary>Converts a Boolean setting to and from the selector's direct-value text.</summary>
public sealed class BooleanTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is bool boolean ? boolean.ToString() : Binding.DoNothing;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is string text && BooleanValueParser.TryParse(text, out var boolean) ? boolean : Binding.DoNothing;
}
