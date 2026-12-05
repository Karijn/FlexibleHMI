using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Controls.UI;
using VariabeleManager.Interfaces;
using VuMeterControl;

namespace AnalogVuMeterControl;

/// <summary>Analog dial display for a multi-channel VU meter.</summary>
public sealed class AnalogVuMeter : BaseControl
{
    private readonly Display _display;
    public static readonly DependencyProperty ModelProperty = DependencyProperty.Register(nameof(Model), typeof(AnalogVuMeterViewModel), typeof(AnalogVuMeter), new PropertyMetadata(null, OnModelChanged));
    public AnalogVuMeterViewModel? Model { get => (AnalogVuMeterViewModel?)GetValue(ModelProperty); set => SetValue(ModelProperty, value); }
    public AnalogVuMeter() => Content = _display = new Display(this);

    private static void OnModelChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var meter = (AnalogVuMeter)sender;
        if (e.OldValue is AnalogVuMeterViewModel oldModel) WeakEventManager<VuMeterViewModel, EventArgs>.RemoveHandler(oldModel, nameof(VuMeterViewModel.DisplayChanged), meter.OnDisplayChanged);
        if (e.NewValue is AnalogVuMeterViewModel newModel) WeakEventManager<VuMeterViewModel, EventArgs>.AddHandler(newModel, nameof(VuMeterViewModel.DisplayChanged), meter.OnDisplayChanged);
        meter._display.InvalidateVisual();
    }
    private void OnDisplayChanged(object? sender, EventArgs e) => _display.InvalidateVisual();

    private sealed class Display(AnalogVuMeter owner) : FrameworkElement
    {
        private static readonly Brush FaceBrush = CreateFaceBrush();
        private static readonly Brush RimBrush = CreateRimBrush();

        protected override Size MeasureOverride(Size availableSize) => new(double.IsFinite(availableSize.Width) ? availableSize.Width : 240, double.IsFinite(availableSize.Height) ? availableSize.Height : 240);
        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            if (owner.Model is not { } model || ActualWidth <= 0 || ActualHeight <= 0) return;
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight)));
            double columnWidth = ActualWidth / model.EffectiveChannelCount;
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            for (int i = 0; i < model.EffectiveChannelCount; i++)
            {
                var channel = model.Channels[i];
                if (!ColorValue.TryParse(channel.Color.Effective, out var parsed)) throw new InvalidOperationException("Invalid effective channel color.");
                var color = Color.FromArgb(parsed.A, parsed.R, parsed.G, parsed.B);
                var brush = channel.Color.EffectivePaint as Brush ?? new SolidColorBrush(color);
                double left = columnWidth * i;
                double labelHeight = channel.Name.Effective.Length == 0 ? 0 : Math.Min(18, ActualHeight * 0.2);
                double dialHeight = ActualHeight - labelHeight;
                double radius = Math.Min(columnWidth * 0.45 / Math.Sin(Math.PI / 3), dialHeight * 0.8);
                if (radius <= 0) continue;
                double inset = Math.Min(2, Math.Min(columnWidth, ActualHeight) * 0.04);
                var face = new Rect(left + inset, inset, columnWidth - 2 * inset, ActualHeight - 2 * inset);
                double corner = Math.Min(8, Math.Min(face.Width, face.Height) * 0.08);
                dc.DrawRoundedRectangle(FaceBrush, new Pen(RimBrush, Math.Min(1, Math.Min(face.Width, face.Height) * 0.04)), face, corner, corner);
                var center = new Point(left + columnWidth / 2, dialHeight * 0.9);
                Point At(double fraction, double length)
                {
                    double angle = (-60 + 120 * fraction) * Math.PI / 180;
                    return new Point(center.X + Math.Sin(angle) * radius * length, center.Y - Math.Cos(angle) * radius * length);
                }
                var scalePen = new Pen(brush, Math.Max(0.7, Math.Min(1.5, radius * 0.02)));
                var arc = new StreamGeometry();
                using (var context = arc.Open())
                {
                    context.BeginFigure(At(0, 1), false, false);
                    context.ArcTo(At(1, 1), new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, false);
                }
                arc.Freeze(); dc.DrawGeometry(null, scalePen, arc);
                for (int tick = 0; tick <= 10; tick++)
                    dc.DrawLine(scalePen, At(tick / 10d, tick % 5 == 0 ? 0.84 : 0.91), At(tick / 10d, 1));
                if (channel.PeakVisible && channel.Peak > 0)
                    dc.DrawLine(new Pen(brush, Math.Max(1.5, Math.Min(4, radius * 0.05))) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, At(channel.Peak, 0.97), At(channel.Peak, 1.08));
                dc.DrawLine(new Pen(brush, Math.Max(1, Math.Min(3, radius * 0.03))) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, center, At(channel.Level, 0.83));
                double hubRadius = Math.Max(1, radius * 0.035);
                dc.DrawEllipse(channel.Color.EffectivePaint is Brush ? brush : CreateHubBrush(color), null, center, hubRadius, hubRadius);
                if (labelHeight > 1 && columnWidth > 1)
                {
                    var text = new FormattedText(channel.Name.Effective, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(SystemFonts.MessageFontFamily.Source), Math.Min(11, labelHeight), brush, dpi)
                    { MaxTextWidth = columnWidth, MaxTextHeight = labelHeight, Trimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Center };
                    dc.DrawText(text, new Point(left, dialHeight));
                }
            }
            dc.Pop();
        }

        private static Brush CreateFaceBrush()
        {
            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0), EndPoint = new Point(0, 1),
                GradientStops = new GradientStopCollection
                {
                    new(Color.FromArgb(150, 65, 69, 74), 0),
                    new(Color.FromArgb(170, 28, 31, 35), 0.45),
                    new(Color.FromArgb(185, 12, 14, 17), 1)
                }
            };
            brush.Freeze();
            return brush;
        }

        private static Brush CreateRimBrush()
        {
            var brush = new SolidColorBrush(Color.FromArgb(110, 200, 205, 210));
            brush.Freeze();
            return brush;
        }

        private static Brush CreateHubBrush(Color color)
        {
            byte Blend(byte value, byte target, double amount) => (byte)Math.Round(value + (target - value) * amount);
            Color Shade(byte target, double amount) => Color.FromArgb(color.A, Blend(color.R, target, amount), Blend(color.G, target, amount), Blend(color.B, target, amount));
            var brush = new RadialGradientBrush
            {
                GradientOrigin = new Point(0.3, 0.25), Center = new Point(0.5, 0.5), RadiusX = 0.7, RadiusY = 0.7,
                GradientStops = new GradientStopCollection { new(Shade(255, 0.5), 0), new(color, 0.5), new(Shade(0, 0.5), 1) }
            };
            brush.Freeze();
            return brush;
        }
    }
}
