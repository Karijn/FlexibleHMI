using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Controls.UI;

namespace OscilloscopeControl;

/// <summary>A scrolling multi-channel oscilloscope display with the appearance and captions of <see cref="BaseControl"/>.</summary>
public class Scope : BaseControl
{
    private readonly Plot _plot;

    public static readonly DependencyProperty HorizontalDivisionsProperty = DependencyProperty.Register(nameof(HorizontalDivisions), typeof(int), typeof(Scope), new PropertyMetadata(10, OnPlotChanged), value => value is int count && count is >= 1 and <= 100);
    public static readonly DependencyProperty VerticalDivisionsProperty = DependencyProperty.Register(nameof(VerticalDivisions), typeof(int), typeof(Scope), new PropertyMetadata(10, OnPlotChanged), value => value is int count && count is >= 1 and <= 100);
    public static readonly DependencyProperty SpeedProperty = DependencyProperty.Register(nameof(Speed), typeof(double), typeof(Scope), new PropertyMetadata(0.1, OnPlotChanged), value => value is double number && double.IsFinite(number) && number > 0);
    public static readonly DependencyProperty TimeProperty = DependencyProperty.Register(nameof(Time), typeof(double), typeof(Scope), new PropertyMetadata(0d, OnPlotChanged), value => value is double number && double.IsFinite(number));
    public static readonly DependencyProperty TracesProperty = DependencyProperty.Register(nameof(Traces), typeof(IEnumerable<ScopeTrace>), typeof(Scope), new PropertyMetadata(null, OnPlotChanged));
    public static readonly DependencyProperty PlotBackgroundProperty = DependencyProperty.Register(nameof(PlotBackground), typeof(Color), typeof(Scope), new PropertyMetadata(Colors.Black, OnPlotChanged));
    public static readonly DependencyProperty GridColorProperty = DependencyProperty.Register(nameof(GridColor), typeof(Color), typeof(Scope), new PropertyMetadata(Color.FromRgb(70, 70, 70), OnPlotChanged));

    /// <summary>Number of horizontal (time axis) divisions, 1 to 100.</summary>
    public int HorizontalDivisions { get => (int)GetValue(HorizontalDivisionsProperty); set => SetValue(HorizontalDivisionsProperty, value); }
    /// <summary>Number of vertical (signal axis) divisions, 1 to 100.</summary>
    public int VerticalDivisions { get => (int)GetValue(VerticalDivisionsProperty); set => SetValue(VerticalDivisionsProperty, value); }
    /// <summary>Time base in seconds per horizontal division.</summary>
    public double Speed { get => (double)GetValue(SpeedProperty); set => SetValue(SpeedProperty, value); }
    /// <summary>Time in seconds at the right edge of the display; sample times use the same clock.</summary>
    public double Time { get => (double)GetValue(TimeProperty); set => SetValue(TimeProperty, value); }
    public IEnumerable<ScopeTrace>? Traces { get => (IEnumerable<ScopeTrace>?)GetValue(TracesProperty); set => SetValue(TracesProperty, value); }
    public Color PlotBackground { get => (Color)GetValue(PlotBackgroundProperty); set => SetValue(PlotBackgroundProperty, value); }
    public Color GridColor { get => (Color)GetValue(GridColorProperty); set => SetValue(GridColorProperty, value); }

    public Scope() => Content = _plot = new Plot(this);

    private static void OnPlotChanged(DependencyObject owner, DependencyPropertyChangedEventArgs e) => ((Scope)owner)._plot?.InvalidateVisual();

    private sealed class Plot(Scope owner) : FrameworkElement
    {
        private const double DefaultSize = 200;

        protected override Size MeasureOverride(Size availableSize) =>
            new(double.IsFinite(availableSize.Width) ? availableSize.Width : DefaultSize, double.IsFinite(availableSize.Height) ? availableSize.Height : DefaultSize);

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            double width = ActualWidth, height = ActualHeight;
            if (width <= 0 || height <= 0) return;
            var bounds = new Rect(0, 0, width, height);
            dc.DrawRectangle(new SolidColorBrush(owner.PlotBackground), null, bounds);
            dc.PushClip(new RectangleGeometry(bounds));

            int columns = owner.HorizontalDivisions, rows = owner.VerticalDivisions;
            var gridColor = owner.GridColor;
            var gridPen = new Pen(new SolidColorBrush(gridColor), 1);
            var axisPen = new Pen(new SolidColorBrush(Color.FromArgb(255, (byte)Math.Min(255, gridColor.R + 60), (byte)Math.Min(255, gridColor.G + 60), (byte)Math.Min(255, gridColor.B + 60))), 1);
            for (int i = 0; i <= columns; i++)
            {
                double x = Math.Round(width * i / columns) + .5;
                dc.DrawLine(i * 2 == columns ? axisPen : gridPen, new Point(x, 0), new Point(x, height));
            }
            for (int i = 0; i <= rows; i++)
            {
                double y = Math.Round(height * i / rows) + .5;
                dc.DrawLine(i * 2 == rows ? axisPen : gridPen, new Point(0, y), new Point(width, y));
            }

            var traces = owner.Traces?.ToArray() ?? [];
            double window = owner.Speed * columns, end = owner.Time, start = end - window;
            foreach (var trace in traces)
            {
                var samples = trace.Samples;
                if (samples.Count == 0 || !(trace.Amplitude > 0)) continue;
                var geometry = new StreamGeometry();
                using (var context = geometry.Open())
                {
                    bool open = false;
                    for (int i = 0; i < samples.Count; i++)
                    {
                        var (time, value) = samples[i];
                        if (time > end) break;
                        if (i + 1 < samples.Count && samples[i + 1].Time < start) continue;
                        var point = new Point((time - start) / window * width, height / 2 - (value + trace.Offset) / trace.Amplitude * height / rows);
                        if (!double.IsFinite(point.Y)) continue;
                        if (open) context.LineTo(point, true, false); else context.BeginFigure(point, false, false);
                        open = true;
                    }
                }
                geometry.Freeze();
                dc.DrawGeometry(null, new Pen(trace.Brush ?? new SolidColorBrush(trace.Color), 1.5) { LineJoin = PenLineJoin.Round }, geometry);
            }

            double legendY = 4;
            var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            foreach (var trace in traces.Where(trace => trace.Name.Length > 0))
            {
                var text = new FormattedText(trace.Name, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(SystemFonts.MessageFontFamily.Source), 11, trace.Brush ?? new SolidColorBrush(trace.Color), dpi);
                dc.DrawText(text, new Point(6, legendY));
                legendY += text.Height + 1;
            }
            dc.Pop();
        }
    }
}
