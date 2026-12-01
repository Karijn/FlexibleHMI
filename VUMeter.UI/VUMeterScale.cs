using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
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
    private VUMeterViewModel? _scaleModel;

    private void VUMeterView_Loaded(object sender, RoutedEventArgs e) => AttachScaleModel();

    private void AttachScaleModel()
    {
        DetachScaleModel();
        _scaleModel = DataContext as VUMeterViewModel;
        if (_scaleModel is not null)
            PropertyChangedEventManager.AddHandler(_scaleModel, ScaleModelChanged, nameof(VUMeterViewModel.EffectiveScaleSteps));
        DrawScale();
    }

    private void DetachScaleModel()
    {
        if (_scaleModel is not null)
            PropertyChangedEventManager.RemoveHandler(_scaleModel, ScaleModelChanged, nameof(VUMeterViewModel.EffectiveScaleSteps));
        _scaleModel = null;
    }

    private void ScaleModelChanged(object? sender, PropertyChangedEventArgs e) => DrawScale();

    private void DrawScale()
    {
        ScaleMarks.Children.Clear();
        ScaleLabels.Children.Clear();
        DrawArc();
        var steps = _scaleModel?.EffectiveScaleSteps ?? 20;
        var majorInterval = Math.Max(1, (int)Math.Ceiling(steps / 4d));
        for (var i = 0; i <= steps; i++)
        {
            var angle = -SweepAngle + 2 * SweepAngle * i / steps;
            var major = i % majorInterval == 0 || i == steps;
            var redZone = angle >= 30;
            var innerRadius = ScaleRadius - (major ? 24 : 12);
            var start = GetPoint(angle, innerRadius);
            var end = GetPoint(angle, ScaleRadius);
            var line = new Line
            {
                X1 = start.X,
                Y1 = start.Y,
                X2 = end.X,
                Y2 = end.Y,
                StrokeThickness = major ? 2 : 1
            };
            if (redZone) line.Stroke = Brushes.Firebrick;
            else line.SetBinding(Shape.StrokeProperty, new Binding("ScaleColor.Effective"));
            ScaleMarks.Children.Add(line);

            if (major)
            {
                var label = new TextBlock
                {
                    Text = $"{angle:+0.##;-0.##;0}°",
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold
                };
                if (redZone) label.Foreground = Brushes.Firebrick;
                else label.SetBinding(TextBlock.ForegroundProperty, new Binding("ScaleColor.Effective"));
                label.Style = (Style)Resources["ScaleLabelStyle"];
                AddLabel(label, GetPoint(angle, ScaleRadius - 43));
            }
        }

        PositionLabels();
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
        var path = new Path { Data = geometry, StrokeThickness = 2 };
        path.SetBinding(Shape.StrokeProperty, new Binding("ScaleColor.Effective"));
        ScaleMarks.Children.Add(path);
    }

    private static Point GetPoint(double angle, double radius)
    {
        var radians = angle * Math.PI / 180;
        return new Point(
            Pivot.X + radius * Math.Sin(radians),
            Pivot.Y - radius * Math.Cos(radians));
    }
}
