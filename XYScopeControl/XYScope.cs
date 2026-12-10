using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Controls.UI;

namespace OscilloscopeControl;

/// <summary>XY oscilloscope display using the standard base control appearance.</summary>
public sealed class XYScope : BaseControl
{
    private readonly Plot _plot;
    public static readonly DependencyProperty ModelProperty = DependencyProperty.Register(nameof(Model), typeof(XYScopeViewModel), typeof(XYScope), new PropertyMetadata(null, OnModelChanged));
    public XYScopeViewModel? Model { get => (XYScopeViewModel?)GetValue(ModelProperty); set => SetValue(ModelProperty, value); }
    public XYScope() => Content = _plot = new Plot(this);
    private static void OnModelChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var scope = (XYScope)sender;
        if (args.OldValue is XYScopeViewModel oldModel) WeakEventManager<XYScopeViewModel, EventArgs>.RemoveHandler(oldModel, nameof(XYScopeViewModel.PlotChanged), scope.OnPlotChanged);
        if (args.NewValue is XYScopeViewModel newModel) WeakEventManager<XYScopeViewModel, EventArgs>.AddHandler(newModel, nameof(XYScopeViewModel.PlotChanged), scope.OnPlotChanged);
        scope._plot.InvalidateVisual();
    }
    private void OnPlotChanged(object? sender, EventArgs args) => _plot.InvalidateVisual();

    private sealed class Plot(XYScope scope) : FrameworkElement
    {
        protected override Size MeasureOverride(Size availableSize) => new(double.IsFinite(availableSize.Width) ? availableSize.Width : 240, double.IsFinite(availableSize.Height) ? availableSize.Height : 240);
        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            double width = ActualWidth, height = ActualHeight;
            if (width <= 0 || height <= 0) return;
            var bounds = new Rect(0, 0, width, height);
            dc.DrawRectangle(Brushes.Black, null, bounds);
            var model = scope.Model;
            if (model is null) return;
            dc.PushClip(new RectangleGeometry(bounds));
            var grid = new Pen(new SolidColorBrush(Color.FromRgb(70, 70, 70)), 1);
            for (int i = 1; i <= model.EffectiveVerticalLines; i++)
            {
                double x = width * i / (model.EffectiveVerticalLines + 1);
                dc.DrawLine(grid, new Point(x, 0), new Point(x, height));
            }
            for (int i = 1; i <= model.EffectiveHorizontalLines; i++)
            {
                double y = height * i / (model.EffectiveHorizontalLines + 1);
                dc.DrawLine(grid, new Point(0, y), new Point(width, y));
            }
            Point Transform(Point point) => new(width / 2 + point.X * width / (model.EffectiveVerticalLines + 1), height / 2 - point.Y * height / (model.EffectiveHorizontalLines + 1));
            double now = model.Time, legendY = 4;
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            foreach (var channel in model.Channels)
            {
                var paint = channel.EffectiveBrush ?? new SolidColorBrush(channel.EffectiveColor);
                if (channel.EffectiveShowTrail)
                {
                    var trail = channel.Trail;
                    var pen = new Pen(paint, channel.EffectiveStrokeWidth);
                    for (int i = 1; i < trail.Count; i++)
                    {
                        if (trail[i].BreakBefore) continue;
                        double opacity = Math.Clamp(1 - (now - trail[i].Time) / channel.EffectiveTrailSeconds, 0, 1);
                        dc.PushOpacity(opacity);
                        dc.DrawLine(pen, Transform(trail[i - 1].Position), Transform(trail[i].Position));
                        dc.Pop();
                    }
                }
                if (channel.Position is { } position)
                    dc.DrawEllipse(paint, null, Transform(position), 3, 3);
                if (channel.EffectiveName.Length > 0)
                {
                    var text = new FormattedText(channel.EffectiveName, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(SystemFonts.MessageFontFamily.Source), 11, paint, dpi);
                    dc.DrawText(text, new Point(6, legendY)); legendY += text.Height + 1;
                }
            }
            dc.Pop();
        }
    }
}
