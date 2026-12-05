using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace SevenSegmentControl;

/// <summary>Draws a number as 7-segment digits that scale to fill the available size.</summary>
public sealed class SevenSegmentDisplay : FrameworkElement
{
    private const double CellRatio = 0.6, DigitFill = 1 / 1.3, ItalicSlant = 0.2, UnlitOpacity = 0.09;
    // Segment bits: a(top) b(top right) c(bottom right) d(bottom) e(bottom left) f(top left) g(middle).
    private static readonly byte[] DigitMasks = [0x3F, 0x06, 0x5B, 0x4F, 0x66, 0x6D, 0x7D, 0x07, 0x7F, 0x6F];

    private static DependencyProperty Register<T>(string name, T defaultValue) =>
        DependencyProperty.Register(name, typeof(T), typeof(SevenSegmentDisplay), new FrameworkPropertyMetadata(defaultValue, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ValueProperty = Register(nameof(Value), 0d);
    public static readonly DependencyProperty DigitsProperty = Register(nameof(Digits), 4);
    public static readonly DependencyProperty DecimalsProperty = Register(nameof(Decimals), 0);
    public static readonly DependencyProperty ThicknessProperty = Register(nameof(Thickness), 0.15);
    public static readonly DependencyProperty IsItalicProperty = Register(nameof(IsItalic), false);
    public static readonly DependencyProperty ColorProperty = Register<Brush>(nameof(Color), Brushes.Red);

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public int Digits { get => (int)GetValue(DigitsProperty); set => SetValue(DigitsProperty, value); }
    public int Decimals { get => (int)GetValue(DecimalsProperty); set => SetValue(DecimalsProperty, value); }
    /// <summary>Segment thickness as a fraction of the digit width.</summary>
    public double Thickness { get => (double)GetValue(ThicknessProperty); set => SetValue(ThicknessProperty, value); }
    public bool IsItalic { get => (bool)GetValue(IsItalicProperty); set => SetValue(IsItalicProperty, value); }
    public Brush Color { get => (Brush)GetValue(ColorProperty); set => SetValue(ColorProperty, value); }

    /// <summary>Returns one mask per digit cell (bit 7 is the decimal point), or all dashes when the value does not fit.</summary>
    internal static byte[] Layout(double value, int digits, int decimals)
    {
        digits = Math.Max(1, digits); decimals = Math.Clamp(decimals, 0, Math.Max(0, digits - 1));
        var cells = new byte[digits];
        string text = double.IsFinite(value) ? Math.Abs(value).ToString("F" + decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture) : "";
        bool negative = double.IsFinite(value) && value < 0 && text.Any(c => c is >= '1' and <= '9');
        var glyphs = new List<char>(text.Where(char.IsDigit));
        if (text.Length == 0 || glyphs.Count + (negative ? 1 : 0) > digits) { Array.Fill(cells, (byte)0x40); return cells; }
        int pointAfter = decimals == 0 ? -1 : glyphs.Count - decimals - 1;
        int start = digits - glyphs.Count;
        for (int i = 0; i < glyphs.Count; i++)
            cells[start + i] = (byte)(DigitMasks[glyphs[i] - '0'] | (i == pointAfter ? 0x80 : 0));
        if (negative) cells[start - 1] = 0x40;
        return cells;
    }

    protected override void OnRender(DrawingContext dc)
    {
        double width = ActualWidth, height = ActualHeight;
        if (width <= 0 || height <= 0) return;
        var cells = Layout(Value, Digits, Decimals);
        double slant = IsItalic ? ItalicSlant : 0;
        double cellHeight = Math.Min(height, width / (cells.Length * CellRatio + slant));
        double cellWidth = cellHeight * CellRatio, digitWidth = cellWidth * DigitFill;
        double thickness = Math.Clamp(Thickness, 0.02, 0.4) * digitWidth;
        double left = (width - cells.Length * cellWidth - slant * cellHeight) / 2, top = (height - cellHeight) / 2;
        var brush = Color ?? Brushes.Red;
        if (brush.CanFreeze && !brush.IsFrozen) { brush = brush.CloneCurrentValue(); brush.Freeze(); }

        // Skew about the bottom edge so the digits lean to the right.
        if (IsItalic) dc.PushTransform(new MatrixTransform(1, 0, -slant, 1, slant * (top + cellHeight), 0));
        for (int i = 0; i < cells.Length; i++)
        {
            double x = left + i * cellWidth;
            dc.PushOpacity(UnlitOpacity); DrawDigit(dc, brush, x, top, digitWidth, cellHeight, thickness, 0x7F, false); dc.Pop();
            DrawDigit(dc, brush, x, top, digitWidth, cellHeight, thickness, (byte)(cells[i] & 0x7F), (cells[i] & 0x80) != 0);
        }
        if (IsItalic) dc.Pop();
    }

    private static void DrawDigit(DrawingContext dc, Brush brush, double x, double y, double w, double h, double t, byte mask, bool point)
    {
        double half = t / 2, gap = half + t * 0.08;
        double xl = half, xr = w - half, yt = half, ym = h / 2, yb = h - half;
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            if ((mask & 0x01) != 0) Horizontal(context, yt, xl + gap, xr - gap);
            if ((mask & 0x02) != 0) Vertical(context, xr, yt + gap, ym - gap);
            if ((mask & 0x04) != 0) Vertical(context, xr, ym + gap, yb - gap);
            if ((mask & 0x08) != 0) Horizontal(context, yb, xl + gap, xr - gap);
            if ((mask & 0x10) != 0) Vertical(context, xl, ym + gap, yb - gap);
            if ((mask & 0x20) != 0) Vertical(context, xl, yt + gap, ym - gap);
            if ((mask & 0x40) != 0) Horizontal(context, ym, xl + gap, xr - gap);

            void Horizontal(StreamGeometryContext c, double cy, double x0, double x1) => Polygon(c, new(x0, cy), new(x0 + half, cy - half), new(x1 - half, cy - half), new(x1, cy), new(x1 - half, cy + half), new(x0 + half, cy + half));
            void Vertical(StreamGeometryContext c, double cx, double y0, double y1) => Polygon(c, new(cx, y0), new(cx + half, y0 + half), new(cx + half, y1 - half), new(cx, y1), new(cx - half, y1 - half), new(cx - half, y0 + half));
            if (point) Polygon(context, new Point(w + (w * 1.3 - w) / 2 - half * 0.8, h - half * 1.6), new(w + (w * 1.3 - w) / 2 + half * 0.8, h - half * 1.6), new(w + (w * 1.3 - w) / 2 + half * 0.8, h), new(w + (w * 1.3 - w) / 2 - half * 0.8, h));
        }
        geometry.Transform = new TranslateTransform(x, y);
        geometry.Freeze();
        dc.DrawGeometry(brush, null, geometry);
    }

    private static void Polygon(StreamGeometryContext context, params Point[] points)
    {
        context.BeginFigure(points[0], true, true);
        context.PolyLineTo(points.AsSpan(1).ToArray(), true, false);
    }
}
