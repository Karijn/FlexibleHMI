using System.Globalization;

namespace OscilloscopeControl;

internal static class ScopeSelectorText
{
    public static string Format(double value) => value.ToString("R", CultureInfo.CurrentCulture);
    public static bool TryDouble(string? text, Func<double, bool> valid, out double value) =>
        double.TryParse(text, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out value) && double.IsFinite(value) && valid(value);
    public static bool TryInteger(string? text, int min, int max, out int value) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.CurrentCulture, out value) && value >= min && value <= max;
}
