using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Controls.UI;
using VariabeleManager.Interfaces;

namespace LedBarControl;

/// <summary>Segmented LED bar using the standard base control appearance.</summary>
public sealed class LedBar : BaseControl
{
    private readonly Display _display;
    public static readonly DependencyProperty ModelProperty = DependencyProperty.Register(nameof(Model), typeof(LedBarViewModel), typeof(LedBar), new PropertyMetadata(null, OnModelChanged));
    public LedBarViewModel? Model { get => (LedBarViewModel?)GetValue(ModelProperty); set => SetValue(ModelProperty, value); }
    public LedBar() => Content = _display = new Display(this);
    private static void OnModelChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var bar = (LedBar)sender;
        if (e.OldValue is LedBarViewModel oldModel) WeakEventManager<LedBarViewModel, EventArgs>.RemoveHandler(oldModel, nameof(LedBarViewModel.DisplayChanged), bar.OnDisplayChanged);
        if (e.NewValue is LedBarViewModel newModel) WeakEventManager<LedBarViewModel, EventArgs>.AddHandler(newModel, nameof(LedBarViewModel.DisplayChanged), bar.OnDisplayChanged);
        bar._display.InvalidateVisual();
    }
    private void OnDisplayChanged(object? sender, EventArgs e) => _display.InvalidateVisual();

    private sealed class Display(LedBar owner) : FrameworkElement
    {
        protected override Size MeasureOverride(Size available) => new(double.IsFinite(available.Width) ? available.Width : 240, double.IsFinite(available.Height) ? available.Height : 240);
        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            if (ActualWidth <= 0 || ActualHeight <= 0) return;
            dc.DrawRectangle(Brushes.Black, null, new Rect(0, 0, ActualWidth, ActualHeight));
            var model = owner.Model;
            if (model is null || model.Channels.Count == 0) return;
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight)));
            int segments = model.EffectiveSegments;
            double columnWidth = ActualWidth / model.Channels.Count;
            double labelHeight = Math.Min(18, ActualHeight / 4);
            double height = (ActualHeight - labelHeight) / segments;
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            for (int c = 0; c < model.Channels.Count; c++)
            {
                var channel = model.Channels[c];
                if (!ColorValue.TryParse(channel.Color.Effective, out var parsed)) throw new InvalidOperationException("Invalid effective channel color.");
                var color = Color.FromArgb(parsed.A, parsed.R, parsed.G, parsed.B);
                var suppliedBrush = channel.Color.EffectivePaint as Brush;
                var labelBrush = suppliedBrush ?? new SolidColorBrush(color);
                var onBrush = suppliedBrush ?? SegmentBrush(color, true);
                var offBrush = suppliedBrush ?? SegmentBrush(Color.FromArgb(255, (byte)(color.R / 5), (byte)(color.G / 5), (byte)(color.B / 5)), false);
                int level = Math.Clamp((int)Math.Ceiling(channel.Level * segments), 0, segments);
                int band = Math.Min(model.EffectiveLitRows, segments);
                int start = band == 0 ? 1 : Math.Clamp(level - (band - 1) / 2, 1, segments - band + 1);
                int end = band == 0 ? level : start + band - 1;
                int peakRow = model.PeakRow.BooleanValue ? Math.Clamp((int)Math.Ceiling(channel.Peak * segments), 0, segments) : 0;
                for (int row = 1; row <= segments; row++)
                {
                    bool on = level > 0 && row >= start && row <= end || row == peakRow;
                    double gapX = Math.Min(2, columnWidth / 4), gapY = Math.Min(2, height / 4);
                    var rect = new Rect(c * columnWidth + gapX / 2, (segments - row) * height + gapY / 2, Math.Max(0, columnWidth - gapX), Math.Max(0, height - gapY));
                    double radius = Math.Min(2, Math.Min(rect.Width, rect.Height) / 2);
                    if (!on && suppliedBrush is not null) dc.PushOpacity(0.2);
                    dc.DrawRoundedRectangle(on ? onBrush : offBrush, null, rect, radius, radius);
                    if (!on && suppliedBrush is not null) dc.Pop();
                }
                if (channel.ShowName.BooleanValue && channel.Name.Effective.Length > 0 && columnWidth > 1 && labelHeight > 1)
                {
                    var label = new FormattedText(channel.Name.Effective, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(SystemFonts.MessageFontFamily.Source), Math.Min(11, labelHeight), labelBrush, dpi) { MaxTextWidth = columnWidth, MaxTextHeight = labelHeight, Trimming = TextTrimming.CharacterEllipsis };
                    dc.DrawText(label, new Point(c * columnWidth, ActualHeight - labelHeight));
                }
            }
            dc.Pop();
        }

        private static LinearGradientBrush SegmentBrush(Color color, bool illuminated)
        {
            byte Blend(byte a, byte b, double amount) => (byte)Math.Round(a + (b - a) * amount);
            Color Shade(byte target, double amount) => Color.FromArgb(color.A, Blend(color.R, target, amount), Blend(color.G, target, amount), Blend(color.B, target, amount));
            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0), EndPoint = new Point(0, 1),
                GradientStops = new GradientStopCollection
                {
                    new(Shade(255, illuminated ? .32 : .04), 0),
                    new(color, .42),
                    new(Shade(0, illuminated ? .42 : .3), 1)
                }
            };
            brush.Freeze();
            return brush;
        }
    }
}
