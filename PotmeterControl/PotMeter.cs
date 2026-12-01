using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Controls.UI;

namespace PotmeterControl;

/// <summary>A dial-style numeric input with the appearance and captions of <see cref="BaseControl"/>.</summary>
public class PotMeter : BaseControl
{
    private const double StartAngle = -135;
    private const double EndAngle = 135;
    private readonly Dial _dial;

    public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register(
        nameof(Minimum), typeof(double), typeof(PotMeter), new FrameworkPropertyMetadata(0d, OnRangeChanged), IsFinite);
    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(
        nameof(Maximum), typeof(double), typeof(PotMeter), new FrameworkPropertyMetadata(100d, OnRangeChanged, CoerceMaximum), IsFinite);
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(PotMeter), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnDialChanged, CoerceValue), IsFinite);
    public static readonly DependencyProperty StepProperty = DependencyProperty.Register(
        nameof(Step), typeof(double), typeof(PotMeter), new PropertyMetadata(1d), value => value is double number && double.IsFinite(number) && number > 0);
    public static readonly DependencyProperty ShowScaleProperty = DependencyProperty.Register(
        nameof(ShowScale), typeof(bool), typeof(PotMeter), new PropertyMetadata(false, OnDialChanged));
    public static readonly DependencyProperty ScaleStepsProperty = DependencyProperty.Register(
        nameof(ScaleSteps), typeof(int), typeof(PotMeter), new PropertyMetadata(10, OnDialChanged), value => value is int steps && steps is >= 1 and <= 50);
    public static readonly DependencyProperty NeedleColorProperty = DependencyProperty.Register(
        nameof(NeedleColor), typeof(Color), typeof(PotMeter), new PropertyMetadata(Colors.Red, OnDialChanged));
    public static readonly DependencyProperty ScaleColorProperty = DependencyProperty.Register(
        nameof(ScaleColor), typeof(Color), typeof(PotMeter), new PropertyMetadata(Colors.Black, OnDialChanged));

    /// <summary>Lower bound of the range.</summary>
    public double Minimum { get => (double)GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    /// <summary>Upper bound, coerced to at least <see cref="Minimum"/>.</summary>
    public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    /// <summary>Current value, coerced to the configured range and two-way bindable by default.</summary>
    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    /// <summary>Amount by which arrow keys change the value.</summary>
    public double Step { get => (double)GetValue(StepProperty); set => SetValue(StepProperty, value); }
    public bool ShowScale { get => (bool)GetValue(ShowScaleProperty); set => SetValue(ShowScaleProperty, value); }
    public int ScaleSteps { get => (int)GetValue(ScaleStepsProperty); set => SetValue(ScaleStepsProperty, value); }
    public Color NeedleColor { get => (Color)GetValue(NeedleColorProperty); set => SetValue(NeedleColorProperty, value); }
    public Color ScaleColor { get => (Color)GetValue(ScaleColorProperty); set => SetValue(ScaleColorProperty, value); }

    public PotMeter()
    {
        Focusable = true;
        _dial = new Dial(this);
        Content = _dial;
        IsEnabledChanged += (_, _) => { if (!IsEnabled && IsMouseCaptured) ReleaseMouseCapture(); };
    }

    private static bool IsFinite(object value) => value is double number && double.IsFinite(number);
    private static object CoerceMaximum(DependencyObject owner, object value) => Math.Max((double)value, ((PotMeter)owner).Minimum);
    private static object CoerceValue(DependencyObject owner, object value)
    {
        var meter = (PotMeter)owner;
        return Math.Clamp((double)value, meter.Minimum, meter.Maximum);
    }
    private static void OnRangeChanged(DependencyObject owner, DependencyPropertyChangedEventArgs e)
    {
        var meter = (PotMeter)owner;
        if (e.Property == MinimumProperty) meter.CoerceValue(MaximumProperty);
        meter.CoerceValue(ValueProperty);
        meter._dial?.InvalidateVisual();
    }
    private static void OnDialChanged(DependencyObject owner, DependencyPropertyChangedEventArgs e) => ((PotMeter)owner)._dial?.InvalidateVisual();

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        var point = e.GetPosition(_dial);
        if (!IsEnabled || !_dial.IsPointInside(point) || Maximum <= Minimum) return;
        Focus();
        if (CaptureMouse())
        {
            UpdateFromPoint(point);
            e.Handled = true;
        }
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed)
        {
            UpdateFromPoint(e.GetPosition(_dial));
            e.Handled = true;
        }
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (!IsMouseCaptured) return;
        UpdateFromPoint(e.GetPosition(_dial));
        ReleaseMouseCapture();
        e.Handled = true;
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!IsEnabled || Maximum <= Minimum) return;
        double next;
        if (e.Key is Key.Left or Key.Down) next = Math.Max(Minimum, Value - Step);
        else if (e.Key is Key.Right or Key.Up) next = Math.Min(Maximum, Value + Step);
        else if (e.Key == Key.Home) next = Minimum;
        else if (e.Key == Key.End) next = Maximum;
        else return;
        SetCurrentValue(ValueProperty, next);
        e.Handled = true;
    }

    private void UpdateFromPoint(Point point)
    {
        double radius = _dial.Radius;
        if (radius <= 0 || Maximum <= Minimum) return;
        var center = new Point(_dial.ActualWidth / 2, _dial.ActualHeight / 2);
        var dx = point.X - center.X;
        var dy = center.Y - point.Y;
        if (dx == 0 && dy == 0) return;
        var angle = Math.Atan2(dx, dy) * 180 / Math.PI;
        if (angle < StartAngle || angle > EndAngle)
        {
            double startDistance = Math.Min(Math.Abs(angle - StartAngle), 360 - Math.Abs(angle - StartAngle));
            double endDistance = Math.Min(Math.Abs(angle - EndAngle), 360 - Math.Abs(angle - EndAngle));
            angle = startDistance <= endDistance ? StartAngle : EndAngle;
        }
        var fraction = (angle - StartAngle) / (EndAngle - StartAngle);
        var range = Maximum - Minimum;
        var value = double.IsFinite(range) ? Minimum + fraction * range : Minimum * (1 - fraction) + Maximum * fraction;
        SetCurrentValue(ValueProperty, Math.Clamp(value, Minimum, Maximum));
    }

    private sealed class Dial(PotMeter owner) : FrameworkElement
    {
        public double Radius => Math.Max(0, Math.Min(ActualWidth, ActualHeight) / 2 - 5);
        public bool IsPointInside(Point point) => point.X >= 0 && point.Y >= 0 && point.X <= ActualWidth && point.Y <= ActualHeight;
        protected override Size MeasureOverride(Size availableSize) => new(120, 120);
        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            var radius = Radius;
            if (radius <= 0) return;
            var center = new Point(ActualWidth / 2, ActualHeight / 2);
            Point PointAt(double angle, double fraction)
            {
                var radians = angle * Math.PI / 180;
                return new(center.X + Math.Sin(radians) * radius * fraction, center.Y - Math.Cos(radians) * radius * fraction);
            }
            var scalePen = new Pen(new SolidColorBrush(owner.ScaleColor), 1);
            dc.DrawEllipse(null, scalePen, center, radius, radius);
            if (owner.ShowScale)
                for (int i = 0; i <= owner.ScaleSteps; i++)
                {
                    var angle = StartAngle + (EndAngle - StartAngle) * i / owner.ScaleSteps;
                    dc.DrawLine(scalePen, PointAt(angle, .85), PointAt(angle, 1));
                }
            var range = owner.Maximum - owner.Minimum;
            var fraction = range <= 0 ? 0 : double.IsFinite(range)
                ? (owner.Value - owner.Minimum) / range
                : (owner.Value / 2 - owner.Minimum / 2) / (owner.Maximum / 2 - owner.Minimum / 2);
            dc.DrawLine(new Pen(new SolidColorBrush(owner.NeedleColor), 3), center, PointAt(StartAngle + fraction * (EndAngle - StartAngle), .75));
        }
    }
}
