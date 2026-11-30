using System.Globalization;
using System.Windows.Data;

namespace VUMeter.UI;

/// <summary>Converts a finite direct angle to and from selector text.</summary>
public sealed class AngleTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is double angle ? angle.ToString("R", CultureInfo.CurrentCulture) : string.Empty;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is string text && double.TryParse(text, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out var angle) && double.IsFinite(angle)
            ? angle : Binding.DoNothing;
}
