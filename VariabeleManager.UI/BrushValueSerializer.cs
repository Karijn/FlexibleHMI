using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;

namespace VariabeleManager.UI;

internal static class BrushValueSerializer
{
    private sealed record StopData(string Color, double Offset);
    private sealed record BrushData(string Kind, double Opacity, double[] Transform, double[] RelativeTransform,
        string? Color, StopData[]? Stops, string? MappingMode, string? SpreadMethod, string? ColorInterpolationMode,
        double[]? Start, double[]? End, double[]? Center, double[]? Origin, double? RadiusX, double? RadiusY);

    public static string Serialize(Brush brush)
    {
        var gradient = brush as GradientBrush;
        var linear = brush as LinearGradientBrush;
        var radial = brush as RadialGradientBrush;
        var kind = brush switch { SolidColorBrush => "Solid", LinearGradientBrush => "Linear", RadialGradientBrush => "Radial", _ => throw new InvalidDataException($"Unsupported brush type '{brush.GetType().Name}'.") };
        var data = new BrushData(kind, brush.Opacity, MatrixValues(brush.Transform.Value), MatrixValues(brush.RelativeTransform.Value),
            (brush as SolidColorBrush)?.Color.ToString(System.Globalization.CultureInfo.InvariantCulture),
            gradient?.GradientStops.Select(stop => new StopData(stop.Color.ToString(System.Globalization.CultureInfo.InvariantCulture), stop.Offset)).ToArray(),
            gradient?.MappingMode.ToString(), gradient?.SpreadMethod.ToString(), gradient?.ColorInterpolationMode.ToString(),
            linear is null ? null : PointValues(linear.StartPoint), linear is null ? null : PointValues(linear.EndPoint),
            radial is null ? null : PointValues(radial.Center), radial is null ? null : PointValues(radial.GradientOrigin), radial?.RadiusX, radial?.RadiusY);
        return JsonSerializer.Serialize(data);
    }

    public static Brush Deserialize(string json)
    {
        try
        {
            var data = JsonSerializer.Deserialize<BrushData>(json) ?? throw new InvalidDataException("Brush data is missing.");
            if (!double.IsFinite(data.Opacity) || data.Opacity < 0 || data.Opacity > 1) throw new InvalidDataException("Invalid brush opacity.");
            Brush brush = data.Kind switch
            {
                "Solid" => new SolidColorBrush(ParseColor(data.Color)),
                "Linear" => new LinearGradientBrush { StartPoint = ParsePoint(data.Start), EndPoint = ParsePoint(data.End) },
                "Radial" => new RadialGradientBrush { Center = ParsePoint(data.Center), GradientOrigin = ParsePoint(data.Origin), RadiusX = ParseRadius(data.RadiusX), RadiusY = ParseRadius(data.RadiusY) },
                _ => throw new InvalidDataException("Invalid brush kind.")
            };
            brush.Opacity = data.Opacity;
            brush.Transform = new MatrixTransform(ParseMatrix(data.Transform));
            brush.RelativeTransform = new MatrixTransform(ParseMatrix(data.RelativeTransform));
            if (brush is GradientBrush gradient)
            {
                gradient.MappingMode = ParseEnum<BrushMappingMode>(data.MappingMode);
                gradient.SpreadMethod = ParseEnum<GradientSpreadMethod>(data.SpreadMethod);
                gradient.ColorInterpolationMode = ParseEnum<ColorInterpolationMode>(data.ColorInterpolationMode);
                if (data.Stops is null) throw new InvalidDataException("Gradient stops are missing.");
                foreach (var stop in data.Stops)
                {
                    if (stop is null || !double.IsFinite(stop.Offset)) throw new InvalidDataException("Invalid gradient stop.");
                    gradient.GradientStops.Add(new GradientStop(ParseColor(stop.Color), stop.Offset));
                }
            }
            brush.Freeze();
            return brush;
        }
        catch (Exception exception) when (exception is JsonException or FormatException or ArgumentException or NotSupportedException)
        {
            throw new InvalidDataException("Invalid brush data.", exception);
        }
    }

    private static Color ParseColor(string? value) => value is not null && ColorConverter.ConvertFromString(value) is Color color ? color : throw new InvalidDataException("Invalid brush color.");
    private static T ParseEnum<T>(string? value) where T : struct, Enum => Enum.TryParse<T>(value, out var result) && Enum.IsDefined(result) ? result : throw new InvalidDataException("Invalid brush setting.");
    private static double ParseRadius(double? value) => value is double number && double.IsFinite(number) && number >= 0 ? number : throw new InvalidDataException("Invalid gradient radius.");
    private static double[] PointValues(Point point) => [point.X, point.Y];
    private static Point ParsePoint(double[]? values) => values is { Length: 2 } && values.All(double.IsFinite) ? new Point(values[0], values[1]) : throw new InvalidDataException("Invalid gradient point.");
    private static double[] MatrixValues(Matrix matrix) => [matrix.M11, matrix.M12, matrix.M21, matrix.M22, matrix.OffsetX, matrix.OffsetY];
    private static Matrix ParseMatrix(double[]? values) => values is { Length: 6 } && values.All(double.IsFinite) ? new Matrix(values[0], values[1], values[2], values[3], values[4], values[5]) : throw new InvalidDataException("Invalid brush transform.");
}
