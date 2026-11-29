using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Inputs.UI.Slider;

public sealed class SliderScale : FrameworkElement
{
    public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register(nameof(Minimum), typeof(double), typeof(SliderScale), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(nameof(Maximum), typeof(double), typeof(SliderScale), new FrameworkPropertyMetadata(100d, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty StepsProperty = DependencyProperty.Register(nameof(Steps), typeof(int), typeof(SliderScale), new FrameworkPropertyMetadata(10, FrameworkPropertyMetadataOptions.AffectsRender), value => value is int n && n >= 1 && n <= 50);
    public static readonly DependencyProperty OrientationProperty = DependencyProperty.Register(nameof(Orientation), typeof(Orientation), typeof(SliderScale), new FrameworkPropertyMetadata(Orientation.Horizontal, FrameworkPropertyMetadataOptions.AffectsRender));
    public double Minimum { get => (double)GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public int Steps { get => (int)GetValue(StepsProperty); set => SetValue(StepsProperty, value); }
    public Orientation Orientation { get => (Orientation)GetValue(OrientationProperty); set => SetValue(OrientationProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (Maximum <= Minimum) return;
        var brush = SystemColors.ControlTextBrush;
        var pen = new Pen(brush, 1);
        var pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        for (var i = 0; i <= Steps; i++)
        {
            var fraction = (double)i / Steps;
            var value = Minimum + (Maximum - Minimum) * fraction;
            if (Orientation == Orientation.Horizontal)
            {
                var x = 8 + fraction * Math.Max(0, ActualWidth - 16);
                dc.DrawLine(pen, new Point(x, 0), new Point(x, 5));
                if (ScaleDrawing.ShowLabel(i, Steps))
                {
                    var text = ScaleDrawing.Label(value, brush, pixelsPerDip);
                    dc.DrawText(text, new Point(Math.Clamp(x - text.Width / 2, 0, Math.Max(0, ActualWidth - text.Width)), 6));
                }
            }
            else
            {
                var y = 8 + (1 - fraction) * Math.Max(0, ActualHeight - 16);
                dc.DrawLine(pen, new Point(0, y), new Point(5, y));
                if (ScaleDrawing.ShowLabel(i, Steps))
                {
                    var text = ScaleDrawing.Label(value, brush, pixelsPerDip);
                    dc.DrawText(text, new Point(6, Math.Clamp(y - text.Height / 2, 0, Math.Max(0, ActualHeight - text.Height))));
                }
            }
        }
    }
}
