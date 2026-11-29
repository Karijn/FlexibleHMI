using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Inputs.UI.Potmeter;

/// <summary>Provides a dial-style numeric input controlled by pointer or arrow keys.</summary>
/// <remarks>Pointer and keyboard changes are clamped to <see cref="Minimum"/> and <see cref="Maximum"/>; values assigned directly by callers are not normalized.</remarks>
public sealed class PotentiometerControl : FrameworkElement
{
    /// <summary>Identifies the <see cref="Minimum"/> dependency property.</summary>
    public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register(nameof(Minimum), typeof(double), typeof(PotentiometerControl), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));
    /// <summary>Identifies the <see cref="Maximum"/> dependency property.</summary>
    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(nameof(Maximum), typeof(double), typeof(PotentiometerControl), new FrameworkPropertyMetadata(100d, FrameworkPropertyMetadataOptions.AffectsRender));
    /// <summary>Identifies the <see cref="Value"/> dependency property.</summary>
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(double), typeof(PotentiometerControl), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));
    /// <summary>Identifies the <see cref="Step"/> dependency property.</summary>
    public static readonly DependencyProperty StepProperty = DependencyProperty.Register(nameof(Step), typeof(double), typeof(PotentiometerControl), new PropertyMetadata(1d));
    /// <summary>Identifies the minimum pointer angle in degrees clockwise from the top.</summary>
    public static readonly DependencyProperty MinimumAngleProperty = DependencyProperty.Register(nameof(MinimumAngle), typeof(double), typeof(PotentiometerControl), new FrameworkPropertyMetadata(-135d, FrameworkPropertyMetadataOptions.AffectsRender), IsValidAngle);
    /// <summary>Identifies the maximum pointer angle in degrees clockwise from the top.</summary>
    public static readonly DependencyProperty MaximumAngleProperty = DependencyProperty.Register(nameof(MaximumAngle), typeof(double), typeof(PotentiometerControl), new FrameworkPropertyMetadata(135d, FrameworkPropertyMetadataOptions.AffectsRender), IsValidAngle);

    public static readonly DependencyProperty ShowScaleProperty = DependencyProperty.Register(nameof(ShowScale), typeof(bool), typeof(PotentiometerControl), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ScaleStepsProperty = DependencyProperty.Register(nameof(ScaleSteps), typeof(int), typeof(PotentiometerControl), new FrameworkPropertyMetadata(10, FrameworkPropertyMetadataOptions.AffectsRender), value => value is int n && n >= 1 && n <= 50);
    public bool ShowScale { get => (bool)GetValue(ShowScaleProperty); set => SetValue(ShowScaleProperty, value); }
    public int ScaleSteps { get => (int)GetValue(ScaleStepsProperty); set => SetValue(ScaleStepsProperty, value); }

    private static bool IsValidAngle(object value) => value is double angle && double.IsFinite(angle) && angle >= -180 && angle <= 180;
    internal static bool IsValidAngleRange(double minimum, double maximum) =>
        double.IsFinite(minimum) && double.IsFinite(maximum) && minimum >= -180 && maximum <= 180 && minimum < maximum && maximum - minimum < 360;

    public static readonly DependencyProperty BackColorProperty = DependencyProperty.Register(nameof(BackColor), typeof(Color), typeof(PotentiometerControl), new FrameworkPropertyMetadata(Colors.Gainsboro, FrameworkPropertyMetadataOptions.AffectsRender));

    public Color BackColor
    {
        get => (Color)GetValue(BackColorProperty);
        set => SetValue(BackColorProperty, value);
    }

    // Using a DependencyProperty as the backing store for BackColorDisabled.  This enables animation, styling, binding, etc...
    public static readonly DependencyProperty BackColorDisabledProperty =
        DependencyProperty.Register(nameof(BackColorDisabled), typeof(Color), typeof(PotentiometerControl), new PropertyMetadata(Colors.LightGray));


    public Color BackColorDisabled
    {
        get { return (Color)GetValue(BackColorDisabledProperty); }
        set { SetValue(BackColorDisabledProperty, value); }
    }


    public Color BorderColor
    {
        get { return (Color)GetValue(BorderColorProperty); }
        set { SetValue(BorderColorProperty, value); }
    }

    // Using a DependencyProperty as the backing store for BorderColor.  This enables animation, styling, binding, etc...
    public static readonly DependencyProperty BorderColorProperty =
        DependencyProperty.Register(nameof(BorderColor), typeof(Color), typeof(PotentiometerControl), new FrameworkPropertyMetadata(Colors.Black, FrameworkPropertyMetadataOptions.AffectsRender));


    // Using a DependencyProperty as the backing store for ForeColor.  This enables animation, styling, binding, etc...
    public static readonly DependencyProperty ForeColorProperty =
        DependencyProperty.Register(nameof(ForeColor), typeof(Color), typeof(PotentiometerControl), new FrameworkPropertyMetadata(Colors.Plum, FrameworkPropertyMetadataOptions.AffectsRender));

    public Color ForeColor
    {
        get { return (Color)GetValue(ForeColorProperty); }
        set { SetValue(ForeColorProperty, value); }
    }


    /// <summary>Gets or sets the minimum pointer angle in degrees clockwise from the top.</summary>
    public double MinimumAngle
    {
        get => (double)GetValue(MinimumAngleProperty);
        set => SetValue(MinimumAngleProperty, value);
    }
    /// <summary>Gets or sets the maximum pointer angle in degrees clockwise from the top.</summary>
    public double MaximumAngle
    {
        get => (double)GetValue(MaximumAngleProperty);
        set => SetValue(MaximumAngleProperty, value);
    }
    /// <summary>Gets or sets the amount by which the value changes for each arrow-key press; defaults to 1.</summary>
    public double Step
    {
        get => (double)GetValue(StepProperty);
        set => SetValue(StepProperty, value);
    }
    /// <summary>Gets or sets the lower bound of the dial value; defaults to 0.</summary>
    public double Minimum
    {
        get => (double)GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }
    /// <summary>Gets or sets the upper bound of the dial value; defaults to 100.</summary>
    public double Maximum
    {
        get => (double)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }
    /// <summary>Gets or sets the numeric value represented by the dial pointer.</summary>
    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }


    /// <summary>Creates a focusable potentiometer control.</summary>
    public PotentiometerControl()
    {
        Focusable = true;
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        var radiusX = Math.Max(0, ActualWidth / 2 - 4);
        var radiusY = Math.Max(0, ActualHeight / 2 - 4);
        Point OnDial(double angle, double fraction) => new(center.X + Math.Sin(angle) * radiusX * fraction, center.Y - Math.Cos(angle) * radiusY * fraction);
        dc.DrawEllipse(new SolidColorBrush(IsEnabled ? BackColor : BackColorDisabled), 
                       new Pen(new SolidColorBrush(BorderColor), 2), center, radiusX, radiusY);
        if (Maximum <= Minimum || !IsValidAngleRange(MinimumAngle, MaximumAngle))
            return;
        if (ShowScale)
        {
            var brush = new SolidColorBrush(BorderColor);
            var pen = new Pen(brush, 1);
            var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            for (var i = 0; i <= ScaleSteps; i++)
            {
                var fraction = (double)i / ScaleSteps;
                var tickAngle = (MinimumAngle + fraction * (MaximumAngle - MinimumAngle)) * Math.PI / 180;
                dc.DrawLine(pen, OnDial(tickAngle, 0.9), OnDial(tickAngle, 1));
                if (ScaleDrawing.ShowLabel(i, ScaleSteps))
                {
                    var label = ScaleDrawing.Label(Minimum + fraction * (Maximum - Minimum), brush, dpi);
                    var point = OnDial(tickAngle, 0.68);
                    dc.DrawText(label, new Point(point.X - label.Width / 2, point.Y - label.Height / 2));
                }
            }
        }
        var neutral = ReturnToCenterBehavior.GetCenter(this) ?? (Minimum + (Maximum - Minimum) / 2);
        if (double.IsFinite(neutral) && neutral >= Minimum && neutral <= Maximum)
        {
            var neutralAngle = (MinimumAngle + (MaximumAngle - MinimumAngle) * (neutral - Minimum) / (Maximum - Minimum)) * Math.PI / 180;
            dc.DrawEllipse(new SolidColorBrush(BorderColor), null, OnDial(neutralAngle, 0.88), 2, 2);
        }
        var angle = (MinimumAngle + (MaximumAngle - MinimumAngle) * Math.Clamp((Value - Minimum) / (Maximum - Minimum), 0, 1)) * Math.PI / 180;
        var end = OnDial(angle, 0.75);
        dc.DrawLine(new Pen(new SolidColorBrush(ForeColor), 4), center, end);
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        CaptureMouse();
        Update(e.GetPosition(this));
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
    private void Update(Point point)
    {
        if (Maximum <= Minimum || !IsValidAngleRange(MinimumAngle, MaximumAngle))
            return;
        var radiusX = Math.Max(0, ActualWidth / 2 - 4);
        var radiusY = Math.Max(0, ActualHeight / 2 - 4);
        if (radiusX == 0 || radiusY == 0) return;
        var angle = Math.Atan2((point.X - ActualWidth / 2) / radiusX, (ActualHeight / 2 - point.Y) / radiusY) * 180 / Math.PI;
        if (angle < MinimumAngle || angle > MaximumAngle)
        {
            var minDistance = Math.Abs(angle - MinimumAngle);
            var maxDistance = Math.Abs(angle - MaximumAngle);
            minDistance = Math.Min(minDistance, 360 - minDistance);
            maxDistance = Math.Min(maxDistance, 360 - maxDistance);
            angle = minDistance <= maxDistance ? MinimumAngle : MaximumAngle;
        }
        SetCurrentValue(ValueProperty, Minimum + (angle - MinimumAngle) / (MaximumAngle - MinimumAngle) * (Maximum - Minimum));
    }
    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Maximum <= Minimum)
            return;
        if (e.Key is Key.Left or Key.Down)
            SetCurrentValue(ValueProperty, Math.Clamp(Value - Step, Minimum, Maximum));
        else if (e.Key is Key.Right or Key.Up)
            SetCurrentValue(ValueProperty, Math.Clamp(Value + Step, Minimum, Maximum));
        else
            return;
        e.Handled = true;
    }
}
