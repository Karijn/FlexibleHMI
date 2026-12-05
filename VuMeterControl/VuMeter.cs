using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Controls.UI;
using VariabeleManager.Interfaces;

namespace VuMeterControl;

/// <summary>Continuously rendered multi-channel VU meter.</summary>
public sealed class VuMeter : BaseControl
{
    private readonly Display _display;
    public static readonly DependencyProperty ModelProperty = DependencyProperty.Register(nameof(Model), typeof(VuMeterViewModel), typeof(VuMeter), new PropertyMetadata(null, OnModelChanged));
    public VuMeterViewModel? Model { get => (VuMeterViewModel?)GetValue(ModelProperty); set => SetValue(ModelProperty, value); }
    public VuMeter() => Content = _display = new Display(this);
    private static void OnModelChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var meter = (VuMeter)sender;
        if (e.OldValue is VuMeterViewModel oldModel) WeakEventManager<VuMeterViewModel, EventArgs>.RemoveHandler(oldModel, nameof(VuMeterViewModel.DisplayChanged), meter.OnDisplayChanged);
        if (e.NewValue is VuMeterViewModel newModel) WeakEventManager<VuMeterViewModel, EventArgs>.AddHandler(newModel, nameof(VuMeterViewModel.DisplayChanged), meter.OnDisplayChanged);
        meter._display.InvalidateVisual();
    }
    private void OnDisplayChanged(object? sender, EventArgs e) => _display.InvalidateVisual();

    private sealed class Display(VuMeter owner) : FrameworkElement
    {
        protected override Size MeasureOverride(Size available) => new(double.IsFinite(available.Width) ? available.Width : 240, double.IsFinite(available.Height) ? available.Height : 240);
        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            if (ActualWidth <= 0 || ActualHeight <= 0 || owner.Model is not { } model) return;
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight)));
            double columnWidth = ActualWidth / model.EffectiveChannelCount;
            double labelHeight = model.Channels.Take(model.EffectiveChannelCount).Any(c => c.Name.Effective.Length > 0) ? Math.Min(18, ActualHeight / 4) : 0;
            double height = ActualHeight - labelHeight;
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            for (int i = 0; i < model.EffectiveChannelCount; i++)
            {
                var channel = model.Channels[i];
                if (!ColorValue.TryParse(channel.Color.Effective, out var parsed)) throw new InvalidOperationException("Invalid effective channel color.");
                var color = Color.FromArgb(parsed.A, parsed.R, parsed.G, parsed.B);
                var suppliedBrush = channel.Color.EffectivePaint as Brush;
                var brush = suppliedBrush ?? new SolidColorBrush(color);
                var stops = channel.UseGradient.BooleanValue
                    ? channel.GradientStops.Select(stop => (Level: stop.Level.NumberValue, Color: ParseColor(stop.Color.Effective))).OrderBy(stop => stop.Level).ToArray()
                    : [];
                double gap = Math.Min(4, columnWidth / 4);
                double x = i * columnWidth + gap / 2, width = Math.Max(0, columnWidth - gap);
                int segments = model.EffectiveSegments;
                double cell = height / segments, ledGap = Math.Min(2, cell / 4);
                int lit = (int)Math.Ceiling(channel.Level * segments - 1e-9);
                var peakRows = channel.PeakLedRows(segments).ToHashSet();
                for (int row = 1; row <= segments; row++)
                {
                    bool on = row <= lit || peakRows.Contains(row);
                    var ledColor = stops.Length == 0 ? color : GradientColor(stops, segments == 1 ? 0 : (double)(row - 1) / (segments - 1));
                    if (!on) ledColor = Color.FromArgb(ledColor.A, (byte)(ledColor.R / 5), (byte)(ledColor.G / 5), (byte)(ledColor.B / 5));
                    var led = new Rect(x, height - row * cell + ledGap / 2, width, Math.Max(0, cell - ledGap));
                    double radius = Math.Min(led.Width, led.Height) / 2;
                    var ledBrush = stops.Length == 0 && suppliedBrush is not null ? suppliedBrush : new SolidColorBrush(ledColor);
                    if (!on && stops.Length == 0 && suppliedBrush is not null) dc.PushOpacity(0.2);
                    dc.DrawRoundedRectangle(ledBrush, null, led, radius, radius);
                    if (!on && stops.Length == 0 && suppliedBrush is not null) dc.Pop();
                }
                if (channel.Name.Effective.Length > 0 && columnWidth > 1 && labelHeight > 1)
                {
                    var text = new FormattedText(channel.Name.Effective, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(SystemFonts.MessageFontFamily.Source), Math.Min(11, labelHeight), brush, dpi)
                    { MaxTextWidth = columnWidth, MaxTextHeight = labelHeight, Trimming = TextTrimming.CharacterEllipsis };
                    dc.DrawText(text, new Point(i * columnWidth, height));
                }
            }
            dc.Pop();
        }

        private static Color ParseColor(string value)
        {
            if (!ColorValue.TryParse(value, out var color)) throw new InvalidOperationException("Invalid effective gradient color.");
            return Color.FromArgb(color.A, color.R, color.G, color.B);
        }

        private static Color GradientColor((double Level, Color Color)[] stops, double position)
        {
            if (position < stops[0].Level) return stops[0].Color;
            int lower = 0;
            while (lower + 1 < stops.Length && stops[lower + 1].Level <= position) lower++;
            if (lower == stops.Length - 1) return stops[lower].Color;
            var start = stops[lower]; var end = stops[lower + 1];
            double fraction = (position - start.Level) / (end.Level - start.Level);
            byte Blend(byte a, byte b) => (byte)Math.Round(a + (b - a) * fraction);
            return Color.FromArgb(Blend(start.Color.A, end.Color.A), Blend(start.Color.R, end.Color.R), Blend(start.Color.G, end.Color.G), Blend(start.Color.B, end.Color.B));
        }
    }
}
