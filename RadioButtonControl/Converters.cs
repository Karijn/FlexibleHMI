using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace RadioButtonControl;

/// <summary>Maps Left/Center/Right to an alignment; the parameter is "H" (horizontal) or "T" (text alignment).</summary>
public sealed class AlignmentConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var alignment = value as string ?? "";
        if (string.Equals(parameter as string, "T", StringComparison.Ordinal))
            return alignment == "Left" ? TextAlignment.Left : alignment == "Right" ? TextAlignment.Right : TextAlignment.Center;
        return alignment == "Left" ? HorizontalAlignment.Left : alignment == "Right" ? HorizontalAlignment.Right : HorizontalAlignment.Center;
    }
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
