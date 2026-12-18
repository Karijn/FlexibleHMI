using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace PointViewers;

public sealed class PointPlot : FrameworkElement
{
    public static readonly DependencyProperty ModelProperty = DependencyProperty.Register(nameof(Model), typeof(PointViewerViewModel), typeof(PointPlot), new FrameworkPropertyMetadata(null, OnModelChanged));
    private PointViewerViewModel? _model;
    private Point _dragStart;
    private double _startViewX, _startViewY, _startYaw, _startPitch, _startRotation;
    private int _dragMode;

    public PointViewerViewModel? Model { get => (PointViewerViewModel?)GetValue(ModelProperty); set => SetValue(ModelProperty, value); }
    public double Zoom => _model?.EffectiveZoom ?? 1;
    public double Yaw => _model?.EffectiveYaw ?? -35;
    public double Pitch => _model?.EffectivePitch ?? -25;

    public PointPlot()
    {
        Focusable = true;
        Cursor = Cursors.Hand;
    }

    private static void OnModelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var plot = (PointPlot)d;
        if (e.OldValue is PointViewerViewModel oldModel) oldModel.PlotChanged -= plot.ModelChanged;
        plot._model = e.NewValue as PointViewerViewModel;
        if (plot._model is not null) plot._model.PlotChanged += plot.ModelChanged;
        plot.InvalidateVisual();
    }
    private void ModelChanged(object? sender, EventArgs e) => InvalidateVisual();

    public void Reset()
    {
        if (_model is null) return;
        _model.Zoom = 1; _model.ViewX = _model.ViewY = _model.ViewZ = 0;
        _model.Rotation = _model.Roll = 0; _model.Yaw = -35; _model.Pitch = -25;
        InvalidateVisual();
    }

    public void Fit()
    {
        if (_model is null) return;
        var points = _model.Sets.SelectMany(set => set.Points).ToArray();
        _model.Zoom = 1; _model.ViewX = _model.ViewY = _model.ViewZ = 0;
        if (points.Length > 0)
        {
            double range = PointRange(points, axis: 0);
            range = Math.Max(range, PointRange(points, axis: 1));
            if (_model.Dimensions == 3) range = Math.Max(range, PointRange(points, axis: 2));
            _model.Zoom = range <= 0 ? 1 : 1.7 / range;
            _model.ViewX = points.Average(p => p.X);
            _model.ViewY = points.Average(p => p.Y);
            _model.ViewZ = _model.Dimensions == 3 ? points.Average(p => p.Z) : 0;
        }
        InvalidateVisual();
    }

    private static double PointRange(IReadOnlyList<PointSample> points, int axis)
    {
        double min = double.MaxValue, max = double.MinValue;
        foreach (var point in points)
        {
            var value = axis switch { 0 => point.X, 1 => point.Y, _ => point.Z };
            min = Math.Min(min, value); max = Math.Max(max, value);
        }
        return max - min;
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        _dragStart = e.GetPosition(this);
        _startViewX = _model?.ViewX ?? 0; _startViewY = _model?.ViewY ?? 0;
        _startYaw = _model?.Yaw ?? -35; _startPitch = _model?.Pitch ?? -25; _startRotation = _model?.Rotation ?? 0;
        if (e.ClickCount == 2) { Fit(); e.Handled = true; return; }
        _dragMode = e.ChangedButton switch
        {
            MouseButton.Left => _model?.Dimensions == 3 ? 2 : 1,
            MouseButton.Right => 2,
            MouseButton.Middle => 1,
            _ => 0
        };
        if (_dragMode != 0 && CaptureMouse()) e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragMode == 0 || !IsMouseCaptured) return;
        var delta = e.GetPosition(this) - _dragStart;
        if (_dragMode == 1)
        {
            var factor = 1 / Math.Max(Math.Min(ActualWidth, ActualHeight) * .42 * (_model?.EffectiveZoom ?? 1), .000001);
            _model!.ViewX = _startViewX - delta.X * factor;
            _model.ViewY = _startViewY + delta.Y * factor;
        }
        else if (_model?.Dimensions == 3)
        {
            _model.Yaw = _startYaw + delta.X * .6;
            _model.Pitch = Math.Clamp(_startPitch + delta.Y * .6, -89, 89);
        }
        else
        {
            _model!.Rotation = _startRotation + delta.X * .01;
            _model.ViewX = _startViewX; _model.ViewY = _startViewY;
        }
        InvalidateVisual();
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);
        if (IsMouseCaptured) ReleaseMouseCapture();
        _dragMode = 0;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e) { base.OnLostMouseCapture(e); _dragMode = 0; }
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        if (_model is not null) _model.Zoom = Math.Clamp(_model.Zoom * Math.Exp(e.Delta / 900d), .000001, 1_000_000);
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var width = ActualWidth; var height = ActualHeight;
        if (width <= 1 || height <= 1) return;
        dc.DrawRectangle(Brushes.Black, null, new Rect(0, 0, width, height));
        if (_model is null) return;
        var centerX = width / 2; var centerY = height / 2;
        var scale = Math.Min(width, height) * .42 * _model.EffectiveZoom;
        if (_model.EffectiveShowAxes)
        {
            if (_model.Dimensions == 2) Draw2DAxes(dc, centerX, centerY, scale);
            else Draw3DAxes(dc, centerX, centerY, scale);
        }
        if (_model.Dimensions == 3 && _model.Sets.All(set => set.Connection == PointConnectionMode.Points))
            DrawPointCloud3D(dc, centerX, centerY, scale, width, height);
        else foreach (var set in _model.Sets)
        {
            if (set.Points.Count == 0) continue;
            var brush = new SolidColorBrush(set.Color); brush.Freeze();
            var pen = new Pen(brush, set.LineWidth); pen.Freeze();
            if (_model.Dimensions == 2)
            {
                var points = set.Points.Select(point => Project2D(point, centerX, centerY, scale)).ToArray();
                DrawConnections(dc, points, set.Connection, brush, pen);
                foreach (var point in points.Where(point => IsVisiblePoint(point, width, height))) dc.DrawEllipse(brush, new Pen(Brushes.White, .5), point, set.PointSize / 2, set.PointSize / 2);
            }
            else
            {
                var projected = set.Points.Select(point => Project3D(point, centerX, centerY, scale)).ToArray();
                DrawConnections(dc, projected.Select(point => point.Position).ToArray(), set.Connection, brush, pen);
                foreach (var point in projected.OrderBy(point => point.Depth).Where(point => IsVisiblePoint(point.Position, width, height)))
                {
                    var depthScale = Math.Clamp(1.15 - point.Depth * .15, .6, 1.4);
                    dc.DrawEllipse(brush, new Pen(Brushes.White, .5), point.Position, set.PointSize * depthScale / 2, set.PointSize * depthScale / 2);
                }
            }
        }
        var count = _model.Sets.Sum(set => set.Points.Count);
        var label = new FormattedText($"{count} points in {_model.Sets.Count} set(s)  Zoom {_model.EffectiveZoom:G3}", System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), 11, Brushes.LightGray, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(label, new Point(8, 8));
    }

    private void DrawPointCloud3D(DrawingContext dc, double cx, double cy, double scale, double width, double height)
    {
        var points = new List<(Point Position, double Depth, Brush Brush, double Size)>();
        foreach (var set in _model!.Sets)
        {
            var brush = new SolidColorBrush(set.Color); brush.Freeze();
            foreach (var point in set.Points)
            {
                var projected = Project3D(point, cx, cy, scale);
                if (IsVisiblePoint(projected.Position, width, height))
                    points.Add((projected.Position, projected.Depth, brush, set.PointSize));
            }
        }
        var outline = new Pen(Brushes.White, .5); outline.Freeze();
        foreach (var point in points.OrderBy(point => point.Depth))
        {
            var radius = point.Size * Math.Clamp(1.15 - point.Depth * .15, .6, 1.4) / 2;
            dc.DrawEllipse(point.Brush, outline, point.Position, radius, radius);
        }
    }

    private static void DrawConnections(DrawingContext dc, Point[] points, PointConnectionMode mode, Brush brush, Pen pen)
    {
        if (mode == PointConnectionMode.Points) return;
        if (mode == PointConnectionMode.Plane && points.Length >= 3)
        {
            var geometry = new StreamGeometry();
            using (var context = geometry.Open())
            {
                context.BeginFigure(points[0], true, true);
                context.PolyLineTo(points.Skip(1).ToArray(), true, false);
            }
            geometry.Freeze();
            var fill = brush is SolidColorBrush solid ? new SolidColorBrush(Color.FromArgb(70, solid.Color.R, solid.Color.G, solid.Color.B)) : brush;
            dc.DrawGeometry(fill, pen, geometry);
            return;
        }
        for (var index = 1; index < points.Length; index++) dc.DrawLine(pen, points[index - 1], points[index]);
    }

    private Point Project2D(PointSample point, double cx, double cy, double scale)
    {
        var x = point.X - _model!.EffectiveViewX;
        var y = point.Y - _model.EffectiveViewY;
        var angle = _model.EffectiveRotation;
        var rotatedX = x * Math.Cos(angle) - y * Math.Sin(angle);
        var rotatedY = x * Math.Sin(angle) + y * Math.Cos(angle);
        return new Point(cx + rotatedX * scale, cy - rotatedY * scale);
    }

    private (Point Position, double Depth) Project3D(PointSample point, double cx, double cy, double scale)
    {
        double x = point.X - _model!.EffectiveViewX, y = point.Y - _model.EffectiveViewY, z = point.Z - _model.EffectiveViewZ;
        double yaw = _model.EffectiveYaw * Math.PI / 180, pitch = _model.EffectivePitch * Math.PI / 180, roll = _model.EffectiveRoll * Math.PI / 180;
        double x1 = x * Math.Cos(yaw) + z * Math.Sin(yaw);
        double z1 = -x * Math.Sin(yaw) + z * Math.Cos(yaw);
        double y2 = y * Math.Cos(pitch) - z1 * Math.Sin(pitch);
        double z2 = y * Math.Sin(pitch) + z1 * Math.Cos(pitch);
        double x3 = x1 * Math.Cos(roll) - y2 * Math.Sin(roll);
        double y3 = x1 * Math.Sin(roll) + y2 * Math.Cos(roll);
        return (new Point(cx + x3 * scale, cy - y3 * scale), z2);
    }

    private void Draw2DAxes(DrawingContext dc, double cx, double cy, double scale)
    {
        var x = new Pen(Brushes.DarkRed, 1); var y = new Pen(Brushes.DarkGreen, 1);
        var origin = new Point(cx, cy);
        dc.DrawLine(x, origin, Rotate(origin, cx + ActualWidth / 3, cy, _model!.EffectiveRotation));
        dc.DrawLine(y, origin, Rotate(origin, cx, cy - ActualHeight / 3, _model.EffectiveRotation));
    }
    private static Point Rotate(Point origin, double x, double y, double angle) =>
        new(origin.X + (x - origin.X) * Math.Cos(angle) - (y - origin.Y) * Math.Sin(angle), origin.Y + (x - origin.X) * Math.Sin(angle) + (y - origin.Y) * Math.Cos(angle));
    private void Draw3DAxes(DrawingContext dc, double cx, double cy, double scale)
    {
        var origin = Project3D(new(0, 0, 0), cx, cy, scale).Position;
        foreach (var (end, color) in new[] { (new PointSample(1, 0, 0), Brushes.Red), (new PointSample(0, 1, 0), Brushes.Lime), (new PointSample(0, 0, 1), Brushes.CornflowerBlue) })
            dc.DrawLine(new Pen(color, 1.5), origin, Project3D(end, cx, cy, scale).Position);
    }
    private static bool IsVisiblePoint(Point point, double width, double height) => double.IsFinite(point.X) && double.IsFinite(point.Y) && point.X >= -100 && point.X <= width + 100 && point.Y >= -100 && point.Y <= height + 100;
}
