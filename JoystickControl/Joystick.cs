using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Controls.UI;

namespace JoystickControl;

/// <summary>How the optional scale is drawn.</summary>
public enum JoystickScaleStyle { Lines, Circles }

/// <summary>A two-axis joystick pad with the appearance and captions of <see cref="BaseControl"/>. Y grows upward.</summary>
public class Joystick : BaseControl
{
    private const double KnobRadius = 11;
    private readonly Pad _pad;
    private DispatcherTimer? _returnTimer;
    private DateTime _returnTick;

    public static readonly DependencyProperty MinimumXProperty = Register(nameof(MinimumX), -100d, OnRangeChanged);
    public static readonly DependencyProperty MaximumXProperty = DependencyProperty.Register(nameof(MaximumX), typeof(double), typeof(Joystick), new FrameworkPropertyMetadata(100d, OnRangeChanged, CoerceMaximumX), IsFinite);
    public static readonly DependencyProperty MinimumYProperty = Register(nameof(MinimumY), -100d, OnRangeChanged);
    public static readonly DependencyProperty MaximumYProperty = DependencyProperty.Register(nameof(MaximumY), typeof(double), typeof(Joystick), new FrameworkPropertyMetadata(100d, OnRangeChanged, CoerceMaximumY), IsFinite);
    public static readonly DependencyProperty ValueXProperty = DependencyProperty.Register(nameof(ValueX), typeof(double), typeof(Joystick), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnVisualChanged, CoerceValueX), IsFinite);
    public static readonly DependencyProperty ValueYProperty = DependencyProperty.Register(nameof(ValueY), typeof(double), typeof(Joystick), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnVisualChanged, CoerceValueY), IsFinite);
    public static readonly DependencyProperty StepProperty = DependencyProperty.Register(nameof(Step), typeof(double), typeof(Joystick), new PropertyMetadata(1d), value => value is double number && double.IsFinite(number) && number > 0);
    public static readonly DependencyProperty CenterXProperty = Register(nameof(CenterX), 0d, OnVisualChanged);
    public static readonly DependencyProperty CenterYProperty = Register(nameof(CenterY), 0d, OnVisualChanged);
    public static readonly DependencyProperty ReturnToCenterProperty = DependencyProperty.Register(nameof(ReturnToCenter), typeof(bool), typeof(Joystick), new PropertyMetadata(false, OnReturnChanged));
    public static readonly DependencyProperty ReturnSpeedProperty = DependencyProperty.Register(nameof(ReturnSpeed), typeof(double), typeof(Joystick), new PropertyMetadata(100d), value => value is double number && double.IsFinite(number) && number > 0);
    public static readonly DependencyProperty ShowScaleProperty = DependencyProperty.Register(nameof(ShowScale), typeof(bool), typeof(Joystick), new PropertyMetadata(false, OnVisualChanged));
    public static readonly DependencyProperty ScaleStyleProperty = DependencyProperty.Register(nameof(ScaleStyle), typeof(JoystickScaleStyle), typeof(Joystick), new PropertyMetadata(JoystickScaleStyle.Lines, OnVisualChanged), value => Enum.IsDefined((JoystickScaleStyle)value));
    public static readonly DependencyProperty ScaleStepsProperty = DependencyProperty.Register(nameof(ScaleSteps), typeof(int), typeof(Joystick), new PropertyMetadata(4, OnVisualChanged), value => value is int steps && steps is >= 1 and <= 50);
    public static readonly DependencyProperty KnobColorProperty = DependencyProperty.Register(nameof(KnobColor), typeof(Color), typeof(Joystick), new PropertyMetadata(Colors.DarkOrange, OnVisualChanged));
    public static readonly DependencyProperty ScaleColorProperty = DependencyProperty.Register(nameof(ScaleColor), typeof(Color), typeof(Joystick), new PropertyMetadata(Colors.Gray, OnVisualChanged));
    public static readonly DependencyProperty KnobBrushProperty = DependencyProperty.Register(nameof(KnobBrush), typeof(Brush), typeof(Joystick), new PropertyMetadata(null, OnVisualChanged));
    public static readonly DependencyProperty ScaleBrushProperty = DependencyProperty.Register(nameof(ScaleBrush), typeof(Brush), typeof(Joystick), new PropertyMetadata(null, OnVisualChanged));

    public double MinimumX { get => (double)GetValue(MinimumXProperty); set => SetValue(MinimumXProperty, value); }
    /// <summary>Upper X bound, coerced to at least <see cref="MinimumX"/>.</summary>
    public double MaximumX { get => (double)GetValue(MaximumXProperty); set => SetValue(MaximumXProperty, value); }
    public double MinimumY { get => (double)GetValue(MinimumYProperty); set => SetValue(MinimumYProperty, value); }
    /// <summary>Upper Y bound, coerced to at least <see cref="MinimumY"/>.</summary>
    public double MaximumY { get => (double)GetValue(MaximumYProperty); set => SetValue(MaximumYProperty, value); }
    public double ValueX { get => (double)GetValue(ValueXProperty); set => SetValue(ValueXProperty, value); }
    public double ValueY { get => (double)GetValue(ValueYProperty); set => SetValue(ValueYProperty, value); }
    /// <summary>Amount an arrow key changes a value.</summary>
    public double Step { get => (double)GetValue(StepProperty); set => SetValue(StepProperty, value); }
    public double CenterX { get => (double)GetValue(CenterXProperty); set => SetValue(CenterXProperty, value); }
    public double CenterY { get => (double)GetValue(CenterYProperty); set => SetValue(CenterYProperty, value); }
    public bool ReturnToCenter { get => (bool)GetValue(ReturnToCenterProperty); set => SetValue(ReturnToCenterProperty, value); }
    /// <summary>Return speed in value units per second, applied to each axis.</summary>
    public double ReturnSpeed { get => (double)GetValue(ReturnSpeedProperty); set => SetValue(ReturnSpeedProperty, value); }
    public bool ShowScale { get => (bool)GetValue(ShowScaleProperty); set => SetValue(ShowScaleProperty, value); }
    public JoystickScaleStyle ScaleStyle { get => (JoystickScaleStyle)GetValue(ScaleStyleProperty); set => SetValue(ScaleStyleProperty, value); }
    public int ScaleSteps { get => (int)GetValue(ScaleStepsProperty); set => SetValue(ScaleStepsProperty, value); }
    public Color KnobColor { get => (Color)GetValue(KnobColorProperty); set => SetValue(KnobColorProperty, value); }
    public Color ScaleColor { get => (Color)GetValue(ScaleColorProperty); set => SetValue(ScaleColorProperty, value); }
    public Brush? KnobBrush { get => (Brush?)GetValue(KnobBrushProperty); set => SetValue(KnobBrushProperty, value); }
    public Brush? ScaleBrush { get => (Brush?)GetValue(ScaleBrushProperty); set => SetValue(ScaleBrushProperty, value); }

    public Joystick()
    {
        Focusable = true;
        _pad = new Pad(this);
        Content = _pad;
        IsEnabledChanged += (_, _) =>
        {
            _pad.Opacity = IsEnabled ? 1 : .5;
            if (!IsEnabled && IsMouseCaptured) { ReleaseMouseCapture(); StartReturn(); }
        };
        Loaded += (_, _) => StartReturn();
        Unloaded += (_, _) => StopReturn();
    }

    private static DependencyProperty Register(string name, double fallback, PropertyChangedCallback changed) =>
        DependencyProperty.Register(name, typeof(double), typeof(Joystick), new FrameworkPropertyMetadata(fallback, changed), IsFinite);
    private static bool IsFinite(object value) => value is double number && double.IsFinite(number);
    private static object CoerceMaximumX(DependencyObject owner, object value) => Math.Max((double)value, ((Joystick)owner).MinimumX);
    private static object CoerceMaximumY(DependencyObject owner, object value) => Math.Max((double)value, ((Joystick)owner).MinimumY);
    private static object CoerceValueX(DependencyObject owner, object value) { var j = (Joystick)owner; return Math.Clamp((double)value, j.MinimumX, j.MaximumX); }
    private static object CoerceValueY(DependencyObject owner, object value) { var j = (Joystick)owner; return Math.Clamp((double)value, j.MinimumY, j.MaximumY); }
    private static void OnRangeChanged(DependencyObject owner, DependencyPropertyChangedEventArgs e)
    {
        var joystick = (Joystick)owner;
        if (e.Property == MinimumXProperty) joystick.CoerceValue(MaximumXProperty);
        if (e.Property == MinimumYProperty) joystick.CoerceValue(MaximumYProperty);
        joystick.CoerceValue(ValueXProperty);
        joystick.CoerceValue(ValueYProperty);
        joystick._pad?.InvalidateVisual();
    }
    private static void OnVisualChanged(DependencyObject owner, DependencyPropertyChangedEventArgs e) => ((Joystick)owner)._pad?.InvalidateVisual();
    private static void OnReturnChanged(DependencyObject owner, DependencyPropertyChangedEventArgs e)
    {
        var joystick = (Joystick)owner;
        if ((bool)e.NewValue) joystick.StartReturn(); else joystick.StopReturn();
    }

    private bool HasRange => MaximumX > MinimumX && MaximumY > MinimumY;

    private void StartReturn()
    {
        if (!ReturnToCenter || IsMouseCaptured || !IsLoaded) return;
        _returnTimer ??= new DispatcherTimer(DispatcherPriority.Render, Dispatcher) { Interval = TimeSpan.FromMilliseconds(16) };
        _returnTimer.Tick -= OnReturnTick;
        _returnTimer.Tick += OnReturnTick;
        _returnTick = DateTime.UtcNow;
        _returnTimer.Start();
    }
    private void StopReturn() => _returnTimer?.Stop();
    private void OnReturnTick(object? sender, EventArgs e)
    {
        var now = DateTime.UtcNow;
        var move = ReturnSpeed * (now - _returnTick).TotalSeconds;
        _returnTick = now;
        if (!ReturnToCenter || IsMouseCaptured || !HasRange) { StopReturn(); return; }
        var targetX = Math.Clamp(CenterX, MinimumX, MaximumX);
        var targetY = Math.Clamp(CenterY, MinimumY, MaximumY);
        // Move along the straight line to the center; the speed applies to the distance travelled.
        double dx = targetX - ValueX, dy = targetY - ValueY;
        var distance = Math.Sqrt(dx * dx + dy * dy);
        if (distance <= move)
        {
            if (dx != 0) SetCurrentValue(ValueXProperty, targetX);
            if (dy != 0) SetCurrentValue(ValueYProperty, targetY);
            StopReturn();
            return;
        }
        var factor = move / distance;
        SetCurrentValue(ValueXProperty, ValueX + dx * factor);
        SetCurrentValue(ValueYProperty, ValueY + dy * factor);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        var point = e.GetPosition(_pad);
        if (!IsEnabled || !_pad.Contains(point) || !HasRange) return;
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
            UpdateFromPoint(e.GetPosition(_pad));
            e.Handled = true;
        }
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (!IsMouseCaptured) return;
        UpdateFromPoint(e.GetPosition(_pad));
        ReleaseMouseCapture();
        StartReturn();
        e.Handled = true;
    }
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        StartReturn();
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!IsEnabled || !HasRange) return;
        double x = ValueX, y = ValueY;
        switch (e.Key)
        {
            case Key.Left: x -= Step; break;
            case Key.Right: x += Step; break;
            case Key.Up: y += Step; break;
            case Key.Down: y -= Step; break;
            case Key.Home: x = CenterX; y = CenterY; break;
            default: return;
        }
        StopReturn();
        SetCurrentValue(ValueXProperty, Math.Clamp(x, MinimumX, MaximumX));
        SetCurrentValue(ValueYProperty, Math.Clamp(y, MinimumY, MaximumY));
        e.Handled = true;
    }
    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        StartReturn();
    }
    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) { base.OnGotKeyboardFocus(e); _pad.InvalidateVisual(); }
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) { base.OnLostKeyboardFocus(e); _pad.InvalidateVisual(); }

    private void UpdateFromPoint(Point point)
    {
        var area = _pad.Area;
        if (area.Width <= 0 || area.Height <= 0) return;
        var fx = Math.Clamp((point.X - area.Left) / area.Width, 0, 1);
        var fy = Math.Clamp((area.Bottom - point.Y) / area.Height, 0, 1);
        SetCurrentValue(ValueXProperty, MinimumX + fx * (MaximumX - MinimumX));
        SetCurrentValue(ValueYProperty, MinimumY + fy * (MaximumY - MinimumY));
    }

    private sealed class Pad(Joystick owner) : FrameworkElement
    {
        public Rect Area => new(KnobRadius, KnobRadius, Math.Max(0, ActualWidth - 2 * KnobRadius), Math.Max(0, ActualHeight - 2 * KnobRadius));
        public bool Contains(Point point) => point.X >= 0 && point.Y >= 0 && point.X <= ActualWidth && point.Y <= ActualHeight;
        protected override Size MeasureOverride(Size availableSize) =>
            new(double.IsFinite(availableSize.Width) ? availableSize.Width : 160, double.IsFinite(availableSize.Height) ? availableSize.Height : 160);

        private Point ToPoint(Rect area, double x, double y)
        {
            var rx = owner.MaximumX > owner.MinimumX ? (x - owner.MinimumX) / (owner.MaximumX - owner.MinimumX) : .5;
            var ry = owner.MaximumY > owner.MinimumY ? (y - owner.MinimumY) / (owner.MaximumY - owner.MinimumY) : .5;
            return new(area.Left + Math.Clamp(rx, 0, 1) * area.Width, area.Bottom - Math.Clamp(ry, 0, 1) * area.Height);
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            var area = Area;
            if (area.Width <= 0 || area.Height <= 0) return;
            var scale = owner.ScaleColor;
            Brush WithOpacity(Brush brush, double opacity) { var copy = brush.CloneCurrentValue(); copy.Opacity *= opacity; return copy; }
            var scaleBrush = owner.ScaleBrush ?? new SolidColorBrush(scale);
            var faint = new Pen(owner.ScaleBrush is null ? new SolidColorBrush(Color.FromArgb(110, scale.R, scale.G, scale.B)) : WithOpacity(scaleBrush, 110d / 255), 1);
            var strong = new Pen(scaleBrush, 1.5);
            var center = ToPoint(area, owner.CenterX, owner.CenterY);

            dc.DrawRoundedRectangle(owner.ScaleBrush is null ? new SolidColorBrush(Color.FromArgb(24, scale.R, scale.G, scale.B)) : WithOpacity(scaleBrush, 24d / 255), faint, area, 6, 6);
            if (owner.ShowScale)
            {
                dc.PushClip(new RectangleGeometry(area, 6, 6));
                var steps = owner.ScaleSteps;
                if (owner.ScaleStyle == JoystickScaleStyle.Lines)
                {
                    for (int i = 1; i < steps; i++)
                    {
                        var x = area.Left + area.Width * i / steps;
                        var y = area.Top + area.Height * i / steps;
                        dc.DrawLine(faint, new Point(x, area.Top), new Point(x, area.Bottom));
                        dc.DrawLine(faint, new Point(area.Left, y), new Point(area.Right, y));
                    }
                }
                else
                {
                    for (int i = 1; i <= steps; i++)
                        dc.DrawEllipse(null, faint, center, area.Width / 2 * i / steps, area.Height / 2 * i / steps);
                }
                dc.DrawLine(strong, new Point(area.Left, center.Y), new Point(area.Right, center.Y));
                dc.DrawLine(strong, new Point(center.X, area.Top), new Point(center.X, area.Bottom));
                dc.Pop();
            }
            else dc.DrawEllipse(scaleBrush, null, center, 2, 2);

            var knob = ToPoint(area, owner.ValueX, owner.ValueY);
            var color = owner.KnobColor;
            var lineBrush = owner.KnobBrush is null ? new SolidColorBrush(Color.FromArgb(160, color.R, color.G, color.B)) : WithOpacity(owner.KnobBrush, 160d / 255);
            dc.DrawLine(new Pen(lineBrush, 3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, center, knob);
            var brush = owner.KnobBrush ?? new RadialGradientBrush(Color.FromRgb((byte)Math.Min(255, color.R + 90), (byte)Math.Min(255, color.G + 90), (byte)Math.Min(255, color.B + 90)), color) { GradientOrigin = new Point(.35, .3) };
            var outline = owner.KnobBrush ?? new SolidColorBrush(Color.FromRgb((byte)(color.R / 2), (byte)(color.G / 2), (byte)(color.B / 2)));
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(64, 0, 0, 0)), null, new Point(knob.X + 1.5, knob.Y + 2), KnobRadius, KnobRadius);
            dc.DrawEllipse(brush, new Pen(outline, 1.2), knob, KnobRadius, KnobRadius);
            if (owner.IsKeyboardFocused)
                dc.DrawRectangle(null, new Pen(Brushes.DodgerBlue, 1) { DashStyle = DashStyles.Dot }, new Rect(1, 1, Math.Max(0, ActualWidth - 2), Math.Max(0, ActualHeight - 2)));
        }
    }
}
