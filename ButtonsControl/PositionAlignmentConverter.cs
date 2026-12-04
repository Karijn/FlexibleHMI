using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace ButtonsControl;

/// <summary>Maps a nine-way position name (for example "TopRight") to a horizontal or vertical alignment; the parameter is "H" or "V".</summary>
public sealed class PositionAlignmentConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var position = value as string ?? "";
        if (string.Equals(parameter as string, "T", StringComparison.Ordinal))
            return position == "Left" ? TextAlignment.Left : position == "Right" ? TextAlignment.Right : TextAlignment.Center;
        if (string.Equals(parameter as string, "H", StringComparison.Ordinal))
            return position.EndsWith("Left", StringComparison.Ordinal) ? HorizontalAlignment.Left : position.EndsWith("Right", StringComparison.Ordinal) ? HorizontalAlignment.Right : HorizontalAlignment.Center;
        return position.StartsWith("Top", StringComparison.Ordinal) ? VerticalAlignment.Top : position.StartsWith("Bottom", StringComparison.Ordinal) ? VerticalAlignment.Bottom : VerticalAlignment.Center;
    }
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
