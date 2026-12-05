using System.Windows;
using System.Windows.Media;
using VariabeleManager.Interfaces;

namespace Calculator.UI;

internal static class GradientFunctions
{
    public static ExpressionValue Evaluate(string name, IReadOnlyList<ExpressionValue> args)
    {
        if (name == "solidbrush")
        {
            if (args.Count != 1) throw new FormatException("solidbrush requires one color.");
            var solid = new SolidColorBrush(Color(args[0]));
            solid.Freeze();
            return ExpressionValue.FromBrush(solid);
        }

        var geometryCount = name == "radialgradient" ? 6 : 4;
        var firstStop = 1 + geometryCount;
        if (args.Count < firstStop + 4 || (args.Count - firstStop) % 2 != 0)
            throw new FormatException($"{name} requires a coordinate mode, geometry, and at least two color/offset pairs.");
        if (!args[0].IsString) throw new FormatException("Gradient coordinate mode must be 'relative' or 'absolute'.");
        var mode = args[0].Text.ToLowerInvariant() switch
        {
            "relative" => BrushMappingMode.RelativeToBoundingBox,
            "absolute" => BrushMappingMode.Absolute,
            _ => throw new FormatException("Gradient coordinate mode must be 'relative' or 'absolute'.")
        };
        var scale = mode == BrushMappingMode.RelativeToBoundingBox ? 100d : 1d;
        double Coordinate(int index) => Finite(args[index]) / scale;
        GradientBrush brush;
        if (name == "radialgradient")
        {
            var rx = Coordinate(5); var ry = Coordinate(6);
            if (rx < 0 || ry < 0) throw new FormatException("Gradient radii must be nonnegative.");
            brush = new RadialGradientBrush { Center = new Point(Coordinate(1), Coordinate(2)), GradientOrigin = new Point(Coordinate(3), Coordinate(4)), RadiusX = rx, RadiusY = ry };
        }
        else if (name == "lineargradientangle")
        {
            var angle = Finite(args[1]);
            var cx = Coordinate(2); var cy = Coordinate(3); var length = Coordinate(4);
            if (angle < 0 || angle > 360) throw new FormatException("Gradient direction must be between 0 and 360 degrees.");
            if (length <= 0) throw new FormatException("Gradient length must be positive.");
            var radians = (angle % 360) * Math.PI / 180;
            var dx = length / 2 * Math.Cos(radians); var dy = length / 2 * Math.Sin(radians);
            var start = new Point(cx - dx, cy - dy); var end = new Point(cx + dx, cy + dy);
            if (!double.IsFinite(start.X) || !double.IsFinite(start.Y) || !double.IsFinite(end.X) || !double.IsFinite(end.Y))
                throw new FormatException("Gradient positions must be finite.");
            brush = new LinearGradientBrush { StartPoint = start, EndPoint = end };
        }
        else
        {
            brush = new LinearGradientBrush { StartPoint = new Point(Coordinate(1), Coordinate(2)), EndPoint = new Point(Coordinate(3), Coordinate(4)) };
        }
        brush.MappingMode = mode;
        for (var index = firstStop; index < args.Count; index += 2)
            brush.GradientStops.Add(new GradientStop(Color(args[index]), Finite(args[index + 1])));
        brush.Freeze();
        return ExpressionValue.FromBrush(brush);
    }

    private static double Finite(ExpressionValue value)
    {
        var number = value.AsNumber();
        return double.IsFinite(number) ? number : throw new FormatException("Gradient coordinates and offsets must be finite numbers.");
    }

    private static System.Windows.Media.Color Color(ExpressionValue value)
    {
        var color = value.IsColor ? value.Color : value.IsString && ColorValue.TryParse(value.Text, out var parsed)
            ? parsed : throw new FormatException("Gradient stops require Color values or color names/hex strings.");
        return System.Windows.Media.Color.FromArgb(color.A, color.R, color.G, color.B);
    }

    public static bool Equivalent(Brush left, Brush right)
    {
        if (!left.CheckAccess() || !right.CheckAccess() || left.GetType() != right.GetType() || left.Opacity != right.Opacity ||
            left.Transform.Value != right.Transform.Value || left.RelativeTransform.Value != right.RelativeTransform.Value) return false;
        if (left is SolidColorBrush solidLeft && right is SolidColorBrush solidRight) return solidLeft.Color == solidRight.Color;
        if (left is not GradientBrush x || right is not GradientBrush y || x.MappingMode != y.MappingMode ||
            x.SpreadMethod != y.SpreadMethod || x.ColorInterpolationMode != y.ColorInterpolationMode || x.GradientStops.Count != y.GradientStops.Count) return false;
        for (var index = 0; index < x.GradientStops.Count; index++)
            if (x.GradientStops[index].Color != y.GradientStops[index].Color || x.GradientStops[index].Offset != y.GradientStops[index].Offset) return false;
        return (x, y) switch
        {
            (LinearGradientBrush a, LinearGradientBrush b) => a.StartPoint == b.StartPoint && a.EndPoint == b.EndPoint,
            (RadialGradientBrush a, RadialGradientBrush b) => a.Center == b.Center && a.GradientOrigin == b.GradientOrigin && a.RadiusX == b.RadiusX && a.RadiusY == b.RadiusY,
            _ => false
        };
    }
}
