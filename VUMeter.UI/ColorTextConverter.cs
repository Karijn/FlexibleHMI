using VariabeleManager.Interfaces;
using System.Globalization;
using System.Windows.Data;

namespace VUMeter.UI;

/// <summary>Updates the saved color only when the direct text is valid.</summary>
public sealed class ColorTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is string text && ColorValue.TryParse(text, out _) ? text : Binding.DoNothing;
}
