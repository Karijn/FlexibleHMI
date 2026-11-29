using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Inputs.UI.JoyStick;

/// <summary>Provides a two-axis joystick surface with pointer and keyboard input.</summary>
/// <remarks>Pointer and keyboard changes are clamped to <see cref="Minimum"/> and <see cref="Maximum"/>; values assigned directly by callers are not normalized. Arrow keys move each axis by its configured step.</remarks>
public sealed class JoystickControl : FrameworkElement
{
    /// <summary>Identifies the <see cref="Minimum"/> dependency property.</summary>
    public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register(nameof(Minimum), typeof(double), typeof(JoystickControl), new FrameworkPropertyMetadata(-1d, FrameworkPropertyMetadataOptions.AffectsRender));
    /// <summary>Identifies the <see cref="Maximum"/> dependency property.</summary>
    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(nameof(Maximum), typeof(double), typeof(JoystickControl), new FrameworkPropertyMetadata(1d, FrameworkPropertyMetadataOptions.AffectsRender));
    /// <summary>Identifies the <see cref="XValue"/> dependency property.</summary>
    public static readonly DependencyProperty XValueProperty = DependencyProperty.Register(nameof(XValue), typeof(double), typeof(JoystickControl), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));
    /// <summary>Identifies the <see cref="YValue"/> dependency property.</summary>
    public static readonly DependencyProperty YValueProperty = DependencyProperty.Register(nameof(YValue), typeof(double), typeof(JoystickControl), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));
    /// <summary>Identifies the <see cref="XStep"/> dependency property.</summary>
    public static readonly DependencyProperty XStepProperty = DependencyProperty.Register(nameof(XStep), typeof(double), typeof(JoystickControl), new FrameworkPropertyMetadata(0.01d, FrameworkPropertyMetadataOptions.AffectsRender ));
    /// <summary>Identifies the <see cref="YStep"/> dependency property.</summary>
    public static readonly DependencyProperty YStepProperty = DependencyProperty.Register(nameof(YStep), typeof(double), typeof(JoystickControl), new FrameworkPropertyMetadata(0.01d, FrameworkPropertyMetadataOptions.AffectsRender ));
    /// <summary>Identifies the option to return to the configured center after a drag.</summary>
    public static readonly DependencyProperty ReturnToCenterProperty = DependencyProperty.Register(nameof(ReturnToCenter), typeof(bool), typeof(JoystickControl), new PropertyMetadata(false, OnReturnToCenterChanged));
    /// <summary>Identifies the return speed of the faster axis in units per second.</summary>
    public static readonly DependencyProperty ReturnSpeedProperty = DependencyProperty.Register(nameof(ReturnSpeed), typeof(double), typeof(JoystickControl), new PropertyMetadata(1d), value => value is double speed && double.IsFinite(speed) && speed > 0);
    public static readonly DependencyProperty CenterXProperty = DependencyProperty.Register(nameof(CenterX), typeof(double?), typeof(JoystickControl), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty CenterYProperty = DependencyProperty.Register(nameof(CenterY), typeof(double?), typeof(JoystickControl), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public double? CenterX { get => (double?)GetValue(CenterXProperty); set => SetValue(CenterXProperty, value); }
    public double? CenterY { get => (double?)GetValue(CenterYProperty); set => SetValue(CenterYProperty, value); }
    public static readonly DependencyProperty ShowScaleProperty = DependencyProperty.Register(nameof(ShowScale), typeof(bool), typeof(JoystickControl), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ScaleStepsProperty = DependencyProperty.Register(nameof(ScaleSteps), typeof(int), typeof(JoystickControl), new FrameworkPropertyMetadata(10, FrameworkPropertyMetadataOptions.AffectsRender), value => value is int n && n >= 1 && n <= 50);
    public static readonly DependencyProperty YScaleStepsProperty = DependencyProperty.Register(nameof(YScaleSteps), typeof(int), typeof(JoystickControl), new FrameworkPropertyMetadata(10, FrameworkPropertyMetadataOptions.AffectsRender), value => value is int n && n >= 1 && n <= 50);
    public bool ShowScale { get => (bool)GetValue(ShowScaleProperty); set => SetValue(ShowScaleProperty, value); }
    public int ScaleSteps { get => (int)GetValue(ScaleStepsProperty); set => SetValue(ScaleStepsProperty, value); }
    public int YScaleSteps { get => (int)GetValue(YScaleStepsProperty); set => SetValue(YScaleStepsProperty, value); }
    public static readonly DependencyProperty GuideLineModeProperty = DependencyProperty.Register(nameof(GuideLineMode), typeof(JoystickGuideLineMode), typeof(JoystickControl), new FrameworkPropertyMetadata(JoystickGuideLineMode.None, FrameworkPropertyMetadataOptions.AffectsRender), value => value is JoystickGuideLineMode mode && Enum.IsDefined(mode));
    public JoystickGuideLineMode GuideLineMode { get => (JoystickGuideLineMode)GetValue(GuideLineModeProperty); set => SetValue(GuideLineModeProperty, value); }
    /// <summary>Gets or sets the amount by which the X value changes for each horizontal arrow-key press; defaults to 0.01.</summary>
    public static readonly DependencyProperty BackColorProperty = DependencyProperty.Register(nameof(BackColor), typeof(Color), typeof(JoystickControl), new FrameworkPropertyMetadata(Colors.Gainsboro, FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly DispatcherTimer _returnTimer;
    private long _lastReturnTick;
    private double _returnX;
    private double _returnY;
    private bool _dragging;

    /// <summary>Gets or sets whether ending a pointer drag returns both axes to their configured centers.</summary>
    public bool ReturnToCenter
    {
        get => (bool)GetValue(ReturnToCenterProperty);
        set => SetValue(ReturnToCenterProperty, value);
    }

    /// <summary>Gets or sets the positive, finite speed of the faster axis in units per second.</summary>
    public double ReturnSpeed
    {
        get => (double)GetValue(ReturnSpeedProperty);
        set => SetValue(ReturnSpeedProperty, value);
    }

    public Color BackColor
    {
        get => (Color)GetValue(BackColorProperty);
        set => SetValue(BackColorProperty, value);
    }

    // Using a DependencyProperty as the backing store for BackColorDisabled.  This enables animation, styling, binding, etc...
    public static readonly DependencyProperty BackColorDisabledProperty =
        DependencyProperty.Register(nameof(BackColorDisabled), typeof(Color), typeof(JoystickControl), new FrameworkPropertyMetadata(Colors.LightGray, FrameworkPropertyMetadataOptions.AffectsRender));


    public Color BackColorDisabled
    {
        get { return (Color)GetValue(BackColorDisabledProperty); }
        set { SetValue(BackColorDisabledProperty, value); }
    }


    // Using a DependencyProperty as the backing store for BorderColor.  This enables animation, styling, binding, etc...
    public static readonly DependencyProperty BorderColorProperty =
        DependencyProperty.Register(nameof(BorderColor), typeof(Color), typeof(JoystickControl), new FrameworkPropertyMetadata(Colors.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    public Color BorderColor
    {
        get { return (Color)GetValue(BorderColorProperty); }
        set { SetValue(BorderColorProperty, value); }
    }


    // Using a DependencyProperty as the backing store for ForeColor.  This enables animation, styling, binding, etc...
    public static readonly DependencyProperty ForeColorProperty =
        DependencyProperty.Register(nameof(ForeColor), typeof(Color), typeof(JoystickControl), new FrameworkPropertyMetadata(Colors.Plum, FrameworkPropertyMetadataOptions.AffectsRender));

    public Color ForeColor
    {
        get { return (Color)GetValue(ForeColorProperty); }
        set { SetValue(ForeColorProperty, value); }
    }



    public double XStep
    {
        get => (double)GetValue(XStepProperty);
        set => SetValue(XStepProperty, value);
    }
    /// <summary>Gets or sets the amount by which the Y value changes for each vertical arrow-key press; defaults to 0.01.</summary>
    public double YStep
    {
        get => (double)GetValue(YStepProperty);
        set => SetValue(YStepProperty, value);
    }
    /// <summary>Gets or sets the lower bound for both axis values; defaults to -1.</summary>
    public double Minimum
    {
        get => (double)GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }
    /// <summary>Gets or sets the upper bound for both axis values; defaults to 1.</summary>
    public double Maximum
    {
        get => (double)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }
    /// <summary>Gets or sets the horizontal value represented by the joystick handle.</summary>
    public double XValue
    {
        get => (double)GetValue(XValueProperty);
        set => SetValue(XValueProperty, value);
    }
    /// <summary>Gets or sets the vertical value represented by the joystick handle.</summary>
    public double YValue
    {
        get => (double)GetValue(YValueProperty);
        set => SetValue(YValueProperty, value);
    }
    /// <summary>Creates a focusable joystick control.</summary>
    public JoystickControl()
    {
        Focusable = true;
        _returnTimer = new DispatcherTimer(DispatcherPriority.Input, Dispatcher) { Interval = TimeSpan.FromMilliseconds(20) };
        _returnTimer.Tick += ReturnTick;
        Unloaded += (_, _) => StopReturn();
        IsEnabledChanged += (_, _) => { if (!IsEnabled) StopReturn(); };
    }
    /// <inheritdoc />
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var borderBrush = new SolidColorBrush(BorderColor);
        var backgroundBrush = new SolidColorBrush(IsEnabled ? BackColor : BackColorDisabled);
        var pointerBrush = new SolidColorBrush(ForeColor);
        var rect = new Rect(1, 1, Math.Max(0, ActualWidth - 2), Math.Max(0, ActualHeight - 2));
        dc.DrawRectangle(backgroundBrush, new Pen(borderBrush, 1), rect);

        if (Maximum <= Minimum)
            return;
        var midpoint = Minimum + (Maximum - Minimum) / 2;
        var centerX = 8 + Math.Clamp(((CenterX ?? midpoint) - Minimum) / (Maximum - Minimum), 0, 1) * Math.Max(0, ActualWidth - 16);
        var centerY = 8 + (1 - Math.Clamp(((CenterY ?? midpoint) - Minimum) / (Maximum - Minimum), 0, 1)) * Math.Max(0, ActualHeight - 16);
        dc.DrawLine(new Pen(borderBrush, 1), new Point(centerX, 0), new Point(centerX, ActualHeight));
        dc.DrawLine(new Pen(borderBrush, 1), new Point(0, centerY), new Point(ActualWidth, centerY));
        if (ShowScale)
        {
            var pen = new Pen(borderBrush, 1);
            var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            for (var i = 0; i <= ScaleSteps; i++)
            {
                var fraction = (double)i / ScaleSteps;
                var position = 8 + fraction * Math.Max(0, ActualWidth - 16);
                dc.DrawLine(pen, new Point(position, ActualHeight - 7), new Point(position, ActualHeight - 1));
                if (ScaleDrawing.ShowLabel(i, ScaleSteps))
                {
                    var label = ScaleDrawing.Label(Minimum + fraction * (Maximum - Minimum), borderBrush, dpi);
                    dc.DrawText(label, new Point(Math.Clamp(position - label.Width / 2, 0, Math.Max(0, ActualWidth - label.Width)), Math.Max(0, ActualHeight - label.Height - 8)));
                }
            }
            for (var i = 0; i <= YScaleSteps; i++)
            {
                var fraction = (double)i / YScaleSteps;
                var position = 8 + (1 - fraction) * Math.Max(0, ActualHeight - 16);
                dc.DrawLine(pen, new Point(1, position), new Point(7, position));
                if (ScaleDrawing.ShowLabel(i, YScaleSteps))
                {
                    var label = ScaleDrawing.Label(Minimum + fraction * (Maximum - Minimum), borderBrush, dpi);
                    dc.DrawText(label, new Point(8, Math.Clamp(position - label.Height / 2, 0, Math.Max(0, ActualHeight - label.Height))));
                }
            }
        }

        var x = 8 + Math.Clamp((XValue - Minimum) / (Maximum - Minimum), 0, 1) * Math.Max(0, ActualWidth - 16);
        var y = 8 + (1 - Math.Clamp((YValue - Minimum) / (Maximum - Minimum), 0, 1)) * Math.Max(0, ActualHeight - 16);
        if (ShowScale && (GuideLineMode == JoystickGuideLineMode.Always || (GuideLineMode == JoystickGuideLineMode.WhileDragging && _dragging)))
        {
            var guidePen = new Pen(pointerBrush, 1) { DashStyle = DashStyles.Dash };
            dc.DrawLine(guidePen, new Point(x, 0), new Point(x, ActualHeight));
            dc.DrawLine(guidePen, new Point(0, y), new Point(ActualWidth, y));
        }
        dc.DrawEllipse(pointerBrush, new Pen(pointerBrush, 1), new Point(x, y), 7, 7);
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        StopReturn();
        Focus();
        _dragging = CaptureMouse();
        if (_dragging)
        {
            InvalidateVisual();
            Update(e.GetPosition(this));
        }
        e.Handled = true;
    }
    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed)
            Update(e.GetPosition(this));
    }
    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (IsMouseCaptured)
        {
            Update(e.GetPosition(this));
            ReleaseMouseCapture();
            e.Handled = true;
        }
    }
    /// <inheritdoc />
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (!_dragging)
            return;
        _dragging = false;
        InvalidateVisual();
        if (ReturnToCenter && IsEnabled && IsLoaded && Maximum > Minimum && double.IsFinite(Maximum - Minimum))
        {
            _returnX = XValue;
            _returnY = YValue;
            _lastReturnTick = Stopwatch.GetTimestamp();
            _returnTimer.Start();
        }
    }

    private static void OnReturnToCenterChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        if (!(bool)e.NewValue)
            ((JoystickControl)sender).StopReturn();
    }

    private void StopReturn() => _returnTimer.Stop();

    private void ReturnTick(object? sender, EventArgs e)
    {
        if (!IsEnabled || !ReturnToCenter || Maximum <= Minimum || !double.IsFinite(Maximum - Minimum))
        {
            StopReturn();
            return;
        }
        var now = Stopwatch.GetTimestamp();
        var distance = ReturnSpeed * ((now - _lastReturnTick) / (double)Stopwatch.Frequency);
        _lastReturnTick = now;
        var midpoint = Minimum + (Maximum - Minimum) / 2;
        var centerX = CenterX ?? midpoint;
        var centerY = CenterY ?? midpoint;
        if (!double.IsFinite(centerX) || !double.IsFinite(centerY) || centerX < Minimum || centerX > Maximum || centerY < Minimum || centerY > Maximum)
        {
            StopReturn();
            return;
        }
        var dx = centerX - _returnX;
        var dy = centerY - _returnY;
        var remaining = Math.Max(Math.Abs(dx), Math.Abs(dy));
        var progress = remaining == 0 ? 1 : Math.Min(1, distance / remaining);
        _returnX = progress == 1 ? centerX : _returnX + dx * progress;
        _returnY = progress == 1 ? centerY : _returnY + dy * progress;
        SetCurrentValue(XValueProperty, _returnX);
        if (!_returnTimer.IsEnabled || !IsEnabled)
            return;
        SetCurrentValue(YValueProperty, _returnY);
        if (_returnX == centerX && _returnY == centerY)
            StopReturn();
    }

    private void Update(Point point)
    {
        if (Maximum <= Minimum || ActualWidth <= 16 || ActualHeight <= 16)
            return;
        var x = Math.Clamp((point.X - 8) / (ActualWidth - 16), 0, 1);
        var y = 1 - Math.Clamp((point.Y - 8) / (ActualHeight - 16), 0, 1);
        SetCurrentValue(XValueProperty, Minimum + x * (Maximum - Minimum));
        SetCurrentValue(YValueProperty, Minimum + y * (Maximum - Minimum));
    }
    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Maximum <= Minimum)
            return;
        if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down)
            StopReturn();
        switch (e.Key)
        {
            case Key.Left:
                SetCurrentValue(XValueProperty, Math.Clamp(XValue - XStep, Minimum, Maximum));
                break;
            case Key.Right:
                SetCurrentValue(XValueProperty, Math.Clamp(XValue + XStep, Minimum, Maximum));
                break;
            case Key.Down:
                SetCurrentValue(YValueProperty, Math.Clamp(YValue - YStep, Minimum, Maximum));
                break;
            case Key.Up:
                SetCurrentValue(YValueProperty, Math.Clamp(YValue + YStep, Minimum, Maximum));
                break;
            default:
                return;
        }
        e.Handled = true;
    }
}
