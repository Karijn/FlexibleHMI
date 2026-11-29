using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace VUMeter.UI;
/// <summary>
/// Provides the WPF view used to display a VU meter.
/// </summary>
public partial class VUMeterView
{
    private static readonly Point Pivot = new(250, 280);
    private const double SweepAngle = 50;
    private const double ScaleRadius = 195;

    private void VUMeterView_Loaded(object sender, RoutedEventArgs e)
    {
        DrawScale();
    }

    private void DrawScale()
    {
        MeterCanvas.Children.Clear();
        ScaleLabels.Children.Clear();
        DrawArc();

        for (var angle = -SweepAngle; angle <= SweepAngle; angle += 5)
        {
            var major = angle % 25 == 0;
            var redZone = angle >= 30;
            var innerRadius = ScaleRadius - (major ? 24 : 12);
            var start = GetPoint(angle, innerRadius);
            var end = GetPoint(angle, ScaleRadius);
            MeterCanvas.Children.Add(new Line
            {
                X1 = start.X,
                Y1 = start.Y,
                X2 = end.X,
                Y2 = end.Y,
                Stroke = redZone ? Brushes.Firebrick : Brushes.Black,
                StrokeThickness = major ? 2 : 1
            });

            if (major)
            {
                var label = new TextBlock
                {
                    Text = $"{angle:+#;-#;0}°",
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = redZone ? Brushes.Firebrick : Brushes.Black
                };
                AddLabel(label, GetPoint(angle, ScaleRadius - 43));
            }
        }

        AddLabelAtTopLeft(new TextBlock
        {
            Text = "VU",
            FontSize = 26,
            FontWeight = FontWeights.Bold,
            FontFamily = new FontFamily("Times New Roman")
        }, new Point(230, 185));

        AddLabelAtTopLeft(new TextBlock
        {
            Text = "NEEDLE ANGLE",
            FontSize = 10,
            FontWeight = FontWeights.SemiBold
        }, new Point(211, 218));

        MeterCanvas.Children.Add(Needles);
        MeterCanvas.Children.Add(PivotCover);
        PositionLabels();
    }

    private void AddLabelAtTopLeft(TextBlock label, Point position)
    {
        label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        AddLabel(label, new Point(position.X + label.DesiredSize.Width / 2, position.Y + label.DesiredSize.Height / 2));
    }

    private void AddLabel(TextBlock label, Point center)
    {
        label.Tag = center;
        label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        ScaleLabels.Children.Add(label);
    }

    private void ScaleLabels_SizeChanged(object sender, SizeChangedEventArgs e) => PositionLabels();

    private void PositionLabels()
    {
        foreach (TextBlock label in ScaleLabels.Children)
        {
            var center = (Point)label.Tag;
            Canvas.SetLeft(label, center.X * ScaleLabels.ActualWidth / 480 - label.DesiredSize.Width / 2);
            Canvas.SetTop(label, center.Y * ScaleLabels.ActualHeight / 280 - label.DesiredSize.Height / 2);
        }
    }

    private void DrawArc()
    {
        var figure = new PathFigure
        {
            StartPoint = GetPoint(-SweepAngle, ScaleRadius),
            IsClosed = false
        };
        figure.Segments.Add(new ArcSegment(
            GetPoint(SweepAngle, ScaleRadius),
            new Size(ScaleRadius, ScaleRadius),
            0,
            false,
            SweepDirection.Clockwise,
            true));
        var geometry = new PathGeometry([figure]);
        MeterCanvas.Children.Add(new Path
        {
            Data = geometry,
            Stroke = Brushes.Black,
            StrokeThickness = 2
        });
    }

    private static Point GetPoint(double angle, double radius)
    {
        var radians = angle * Math.PI / 180;
        return new Point(
            Pivot.X + radius * Math.Sin(radians),
            Pivot.Y - radius * Math.Cos(radians));
    }
}
