using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Inputs.UI;

internal static class ScaleDrawing
{
    public static bool ShowLabel(int index, int steps) => index == 0 || index == steps || (steps <= 5 || index % (int)Math.Ceiling(steps / 5d) == 0);
    public static FormattedText Label(double value, Brush brush, double pixelsPerDip) => new(
        value.ToString("G4", CultureInfo.CurrentCulture), CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
        new Typeface("Segoe UI"), 9, brush, pixelsPerDip);
}
