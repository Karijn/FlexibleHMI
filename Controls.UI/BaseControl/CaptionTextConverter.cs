using System.Globalization;
using System.Windows.Data;

namespace Controls.UI;

public sealed class CaptionTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value;
    // An explicit converter prevents WPF's default empty-string-to-null conversion.
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value;
}
