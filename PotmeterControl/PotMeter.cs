using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Controls.UI;

namespace PotmeterControl;

/// <summary>A dial-style numeric input with the appearance and captions of <see cref="BaseControl"/>.</summary>
public class PotMeter : BaseControl
{
    private readonly Dial _dial;

    /// <summary>Angle in degrees (0-360, clockwise from the top) where the minimum value sits.</summary>
    public static readonly DependencyProperty MinimumAngleProperty = DependencyProperty.Register(nameof(MinimumAngle), typeof(double), typeof(PotMeter), new PropertyMetadata(225d, OnDialChanged), IsAngle);
    /// <summary>Angle in degrees (0-360, clockwise from the top) where the maximum value sits; the needle sweeps clockwise from the minimum angle.</summary>
    public static readonly DependencyProperty MaximumAngleProperty = DependencyProperty.Register(nameof(MaximumAngle), typeof(double), typeof(PotMeter), new PropertyMetadata(135d, OnDialChanged), IsAngle);
    public double MinimumAngle { get => (double)GetValue(MinimumAngleProperty); set => SetValue(MinimumAngleProperty, value); }
    public double MaximumAngle { get => (double)GetValue(MaximumAngleProperty); set => SetValue(MaximumAngleProperty, value); }
    private static bool IsAngle(object value) => value is double angle && double.IsFinite(angle) && angle is >= 0 and <= 360;
    private double StartAngle => MinimumAngle;
    private double Sweep
    {
        get
        {
            var sweep = ((MaximumAngle - MinimumAngle) % 360 + 360) % 360;
            return sweep == 0 ? 360 : sweep;
        }
    }

    public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register(nameof(Minimum), typeof(double), typeof(PotMeter), new FrameworkPropertyMetadata(0d, OnRangeChanged), IsFinite);
    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(nameof(Maximum), typeof(double), typeof(PotMeter), new FrameworkPropertyMetadata(100d, OnRangeChanged, CoerceMaximum), IsFinite);
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(double), typeof(PotMeter), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnDialChanged, CoerceValue), IsFinite);
    public static readonly DependencyProperty StepProperty = DependencyProperty.Register(nameof(Step), typeof(double), typeof(PotMeter), new PropertyMetadata(1d), value => value is double number && double.IsFinite(number) && number > 0);
    public static readonly DependencyProperty ShowScaleProperty = DependencyProperty.Register(nameof(ShowScale), typeof(bool), typeof(PotMeter), new PropertyMetadata(false, OnDialChanged));
    public static readonly DependencyProperty ScaleStepsProperty = DependencyProperty.Register(nameof(ScaleSteps), typeof(int), typeof(PotMeter), new PropertyMetadata(10, OnDialChanged), value => value is int steps && steps is >= 1 and <= 50);
    public static readonly DependencyProperty NeedleColorProperty = DependencyProperty.Register(nameof(NeedleColor), typeof(Color), typeof(PotMeter), new PropertyMetadata(Colors.Red, OnDialChanged));
    public static readonly DependencyProperty ScaleColorProperty = DependencyProperty.Register(nameof(ScaleColor), typeof(Color), typeof(PotMeter), new PropertyMetadata(Colors.Black, OnDialChanged));
    public static readonly DependencyProperty ClockfaceColorProperty = DependencyProperty.Register(nameof(ClockfaceColor), typeof(Color), typeof(PotMeter), new PropertyMetadata(Colors.Transparent, OnDialChanged));
    public static readonly DependencyProperty NeedleBrushProperty = DependencyProperty.Register(nameof(NeedleBrush), typeof(Brush), typeof(PotMeter), new PropertyMetadata(null, OnDialChanged));
    public static readonly DependencyProperty ScaleBrushProperty = DependencyProperty.Register(nameof(ScaleBrush), typeof(Brush), typeof(PotMeter), new PropertyMetadata(null, OnDialChanged));
    public static readonly DependencyProperty ClockfaceBrushProperty = DependencyProperty.Register(nameof(ClockfaceBrush), typeof(Brush), typeof(PotMeter), new PropertyMetadata(null, OnDialChanged));

    public static readonly DependencyProperty CenterProperty = DependencyProperty.Register(nameof(Center), typeof(double), typeof(PotMeter), new PropertyMetadata(50d), IsFinite);
    public static readonly DependencyProperty ReturnToCenterProperty = DependencyProperty.Register(nameof(ReturnToCenter), typeof(bool), typeof(PotMeter), new PropertyMetadata(false, OnReturnChanged));
    public static readonly DependencyProperty ReturnSpeedProperty = DependencyProperty.Register(nameof(ReturnSpeed), typeof(double), typeof(PotMeter), new PropertyMetadata(100d), value => value is double number && double.IsFinite(number) && number > 0);

    /// <summary>Value the needle returns to after dragging when <see cref="ReturnToCenter"/> is on.</summary>
    public double Center { get => (double)GetValue(CenterProperty); set => SetValue(CenterProperty, value); }
    public bool ReturnToCenter { get => (bool)GetValue(ReturnToCenterProperty); set => SetValue(ReturnToCenterProperty, value); }
    /// <summary>Return speed in value units per second.</summary>
    public double ReturnSpeed { get => (double)GetValue(ReturnSpeedProperty); set => SetValue(ReturnSpeedProperty, value); }

    private System.Windows.Threading.DispatcherTimer? _returnTimer;
    private DateTime _returnTick;

    private static void OnReturnChanged(DependencyObject owner, DependencyPropertyChangedEventArgs e)
    {
        var meter = (PotMeter)owner;
        if (!(bool)e.NewValue) meter.StopReturn();
        else if (!meter.IsMouseCaptured) meter.StartReturn();
    }
    private void StartReturn()
    {
        if (!ReturnToCenter || IsMouseCaptured) return;
        _returnTimer ??= new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Render, Dispatcher) { Interval = TimeSpan.FromMilliseconds(16) };
        _returnTimer.Tick -= OnReturnTick;
        _returnTimer.Tick += OnReturnTick;
        _returnTick = DateTime.UtcNow;
        _returnTimer.Start();
    }
    private void StopReturn() => _returnTimer?.Stop();
    private void OnReturnTick(object? sender, EventArgs e)
    {
        var now = DateTime.UtcNow;
        var seconds = (now - _returnTick).TotalSeconds;
        _returnTick = now;
        if (!ReturnToCenter || IsMouseCaptured || Maximum <= Minimum) { StopReturn(); return; }
        var target = Math.Clamp(Center, Minimum, Maximum);
        var distance = target - Value;
        var move = ReturnSpeed * seconds;
        if (Math.Abs(distance) <= move) { SetCurrentValue(ValueProperty, target); StopReturn(); return; }
        SetCurrentValue(ValueProperty, Value + Math.Sign(distance) * move);
    }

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
    /// <summary>Fill of the dial face; transparent by default.</summary>
    public Color ClockfaceColor { get => (Color)GetValue(ClockfaceColorProperty); set => SetValue(ClockfaceColorProperty, value); }
    /// <summary>Brush that replaces <see cref="NeedleColor"/> when set.</summary>
    public Brush? NeedleBrush { get => (Brush?)GetValue(NeedleBrushProperty); set => SetValue(NeedleBrushProperty, value); }
    /// <summary>Brush that replaces <see cref="ScaleColor"/> when set.</summary>
    public Brush? ScaleBrush { get => (Brush?)GetValue(ScaleBrushProperty); set => SetValue(ScaleBrushProperty, value); }
    /// <summary>Brush that replaces <see cref="ClockfaceColor"/> when set.</summary>
    public Brush? ClockfaceBrush { get => (Brush?)GetValue(ClockfaceBrushProperty); set => SetValue(ClockfaceBrushProperty, value); }

    public PotMeter()
    {
        Focusable = true;
        _dial = new Dial(this);
        Content = _dial;
        IsEnabledChanged += (_, _) => { _dial.Opacity = IsEnabled ? 1 : .5; if (!IsEnabled && IsMouseCaptured) { ReleaseMouseCapture(); StartReturn(); } };
        Unloaded += (_, _) => StopReturn();
        Loaded += (_, _) => StartReturn();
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
            StopReturn();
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
        StartReturn();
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
        else if (e.Key == Key.PageUp) next = Math.Min(Maximum, Value + Step * 10);
        else if (e.Key == Key.PageDown) next = Math.Max(Minimum, Value - Step * 10);
        else return;
        StopReturn();
        SetCurrentValue(ValueProperty, next);
        e.Handled = true;
    }
    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        StartReturn();
    }
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!IsEnabled || !IsKeyboardFocused || Maximum <= Minimum || e.Delta == 0) return;
        StopReturn();
        SetCurrentValue(ValueProperty, Math.Clamp(Value + Math.Sign(e.Delta) * Step, Minimum, Maximum));
        StartReturn();
        e.Handled = true;
    }
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        _dial.InvalidateVisual();
    }
    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        _dial.InvalidateVisual();
    }

    private void UpdateFromPoint(Point point)
    {
        double radius = _dial.Radius;
        if (radius <= 0 || Maximum <= Minimum) return;
        var center = new Point(_dial.ActualWidth / 2, _dial.ActualHeight / 2);
        var dx = point.X - center.X;
        var dy = center.Y - point.Y;
        if (dx == 0 && dy == 0) return;
        var angle = (Math.Atan2(dx, dy) * 180 / Math.PI + 360) % 360;
        var sweep = Sweep;
        var offset = ((angle - StartAngle) % 360 + 360) % 360;
        if (offset > sweep) offset = offset - sweep < 360 - offset ? sweep : 0;
        var fraction = offset / sweep;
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
            var scalePen = new Pen(owner.ScaleBrush ?? new SolidColorBrush(owner.ScaleColor), 1);
            var start = owner.StartAngle;
            var sweep = owner.Sweep;
            dc.DrawEllipse(owner.ClockfaceBrush ?? new SolidColorBrush(owner.ClockfaceColor), scalePen, center, radius, radius);
            if (owner.ShowScale)
            {
                var steps = Math.Max(1, owner.ScaleSteps);
                var count = sweep >= 360 ? steps - 1 : steps;
                for (int i = 0; i <= count; i++)
                {
                    var angle = start + sweep * i / steps;
                    dc.DrawLine(scalePen, PointAt(angle, .85), PointAt(angle, 1));
                }
            }
            var range = owner.Maximum - owner.Minimum;
            var fraction = range <= 0 ? 0 : double.IsFinite(range)
                ? (owner.Value - owner.Minimum) / range
                : (owner.Value / 2 - owner.Minimum / 2) / (owner.Maximum / 2 - owner.Minimum / 2);
            var needleBrush = owner.NeedleBrush ?? new SolidColorBrush(owner.NeedleColor);
            dc.DrawLine(new Pen(needleBrush, 3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, center, PointAt(start + Math.Clamp(fraction, 0, 1) * sweep, .75));
            dc.DrawEllipse(needleBrush, null, center, 4, 4);
            if (owner.IsKeyboardFocused)
                dc.DrawEllipse(null, new Pen(Brushes.DodgerBlue, 1) { DashStyle = DashStyles.Dot }, center, radius + 3, radius + 3);
        }
    }
}
