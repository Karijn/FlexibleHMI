using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace PlaneControls;

/// <summary>Scalable, purely visual representation of a flight instrument.</summary>
public sealed class FlightDisplay : UserControl
{
    private FlightInstrumentViewModel? _model;
    private readonly Canvas _surface = new() { Width = 300, Height = 300, Background = Brushes.Black, ClipToBounds = true };
    public FlightDisplay()
    {
        Content = new Viewbox { Stretch = Stretch.Uniform, Child = _surface };
        Loaded += (_, _) => Attach(DataContext as FlightInstrumentViewModel);
        Unloaded += (_, _) => Attach(null);
        DataContextChanged += (_, e) => { if (IsLoaded) Attach(e.NewValue as FlightInstrumentViewModel); };
    }
    private void Attach(FlightInstrumentViewModel? model)
    {
        if (_model is not null) foreach (var field in _model.Values) field.PropertyChanged -= FieldChanged;
        _model = model;
        if (_model is not null) foreach (var field in _model.Values) field.PropertyChanged += FieldChanged;
        Draw();
    }
    private void FieldChanged(object? sender, PropertyChangedEventArgs e) { if (e.PropertyName == nameof(FlightValue.Effective)) Draw(); }
    private static void Put(Canvas parent, UIElement child, double x, double y) { Canvas.SetLeft(child, x); Canvas.SetTop(child, y); parent.Children.Add(child); }
    private static TextBlock Text(string text, double size = 14, Brush? color = null) => new() { Text = text, Foreground = color ?? Brushes.White, FontSize = size, FontWeight = FontWeights.Bold, TextAlignment = TextAlignment.Center };
    private static string Number(double value) => value.ToString("0.##", CultureInfo.CurrentCulture).Length > 10 ? value.ToString("G4", CultureInfo.CurrentCulture) : value.ToString("0.##", CultureInfo.CurrentCulture);
    private void Draw()
    {
        _surface.Children.Clear();
        if (_model is null) return;
        if (_model is CompassViewModel) { DrawCompass(_surface, 150, 150, 135, _model.Effective("Heading")); return; }
        if (_model is AttitudeViewModel) { DrawAttitude(_surface, 150, 150, 135, _model.Effective("Pitch"), _model.Effective("Roll")); return; }
        DrawAttitude(_surface, 150, 113, 90, _model.Effective("Pitch"), _model.Effective("Roll"));
        DrawCompass(_surface, 150, 245, 48, _model.Effective("Heading"));
        Readout("IAS", _model.Effective("Airspeed"), 4, 86);
        Readout("ALT", _model.Effective("Altitude"), 232, 86);
        Readout("V/S", _model.Effective("VerticalSpeed"), 232, 154);
    }
    private void Readout(string label, double value, double x, double y)
    {
        Put(_surface, new Rectangle { Width = 64, Height = 42, RadiusX = 4, RadiusY = 4,
            Fill = Brushes.Black, Stroke = Brushes.SlateGray, StrokeThickness = 1 }, x, y);
        var block = Text(label + "\n" + Number(value), 12, Brushes.LightGreen); block.Width = 60;
        block.TextTrimming = TextTrimming.CharacterEllipsis;
        Put(_surface, block, x + 2, y + 3);
    }
    private static void RadialTick(Canvas canvas, double radius, double degrees, double outer, double inner, double thickness)
    {
        double radians = degrees * Math.PI / 180;
        canvas.Children.Add(new Line
        {
            X1 = radius + Math.Sin(radians) * radius * inner,
            Y1 = radius - Math.Cos(radians) * radius * inner,
            X2 = radius + Math.Sin(radians) * radius * outer,
            Y2 = radius - Math.Cos(radians) * radius * outer,
            Stroke = Brushes.White, StrokeThickness = thickness, IsHitTestVisible = false
        });
    }
    private static void DrawAttitude(Canvas parent, double cx, double cy, double radius, double pitch, double roll)
    {
        double d = radius * 2;
        var face = new Canvas { Width = d, Height = d, Clip = new EllipseGeometry(new Point(radius, radius), radius, radius), Background = Brushes.Black };
        Put(parent, face, cx - radius, cy - radius);
        var bank = new Canvas { Width = d, Height = d, RenderTransform = new RotateTransform(-roll % 360, radius, radius) };
        Put(face, bank, 0, 0);
        var horizon = new Canvas { Width = d * 4, Height = d * 4 };
        double offset = Math.Clamp(pitch, -90, 90) * radius / 45;
        Put(bank, horizon, -d * 1.5, -d * 1.5 + offset);
        Put(horizon, new Rectangle { Width = d * 4, Height = d * 2, Fill = Brushes.SteelBlue }, 0, 0);
        Put(horizon, new Rectangle { Width = d * 4, Height = d * 2, Fill = Brushes.SaddleBrown }, 0, d * 2);
        Put(horizon, new Rectangle { Width = d * 4, Height = 2, Fill = Brushes.White }, 0, d * 2 - 1);
        for (int angle = -60; angle <= 60; angle += 10)
        {
            if (angle == 0) continue;
            double y = d * 2 - angle * radius / 45;
            bool major = angle % 20 == 0;
            double width = radius * (major ? .55 : .32);
            Put(horizon, new Rectangle { Width = width, Height = 2, Fill = Brushes.White }, d * 2 - width / 2, y);
            if (major)
            {
                var left = Text(Math.Abs(angle).ToString(CultureInfo.InvariantCulture), radius < 100 ? 8 : 11);
                left.Width = radius * .22;
                var right = Text(left.Text, left.FontSize); right.Width = left.Width;
                Put(horizon, left, d * 2 - width / 2 - left.Width - 2, y - left.FontSize * .65);
                Put(horizon, right, d * 2 + width / 2 + 2, y - right.FontSize * .65);
            }
        }
        for (int angle = -60; angle <= 60; angle += 10)
            RadialTick(face, radius, angle, .96, angle % 30 == 0 ? .87 : .91, angle % 30 == 0 ? 2 : 1);
        Put(face, new Polygon { Points = new PointCollection { new(radius, radius - 4), new(radius - radius * .1, radius + radius * .08), new(radius + radius * .1, radius + radius * .08) }, Fill = Brushes.Gold }, 0, 0);
        Put(face, new Rectangle { Width = radius * .28, Height = 4, Fill = Brushes.Gold }, radius * .47, radius - 2);
        Put(face, new Rectangle { Width = radius * .28, Height = 4, Fill = Brushes.Gold }, radius * 1.25, radius - 2);
        Put(parent, new Ellipse { Width = d, Height = d, Stroke = Brushes.LightGray, StrokeThickness = 4, IsHitTestVisible = false }, cx - radius, cy - radius);
        var label = Text($"P {Number(pitch)} deg   R {Number(roll)} deg", radius < 100 ? 10 : 14); label.Width = d; Put(parent, label, cx - radius, cy + radius * .72);
    }
    private static void DrawCompass(Canvas parent, double cx, double cy, double radius, double heading)
    {
        double d = radius * 2;
        var face = new Canvas { Width = d, Height = d, Background = Brushes.Black, Clip = new EllipseGeometry(new Point(radius, radius), radius, radius) };
        Put(parent, face, cx - radius, cy - radius);
        double normalized = ((heading % 360) + 360) % 360;
        var card = new Canvas { Width = d, Height = d, RenderTransform = new RotateTransform(-normalized, radius, radius) };
        Put(face, card, 0, 0);
        for (int angle = 0; angle < 360; angle += 10)
            RadialTick(card, radius, angle, .97, angle % 30 == 0 ? .88 : .92, angle % 30 == 0 ? 2 : 1);
        for (int angle = 0; angle < 360; angle += 30)
        {
            double radians = angle * Math.PI / 180;
            string label = angle switch { 0 => "N", 90 => "E", 180 => "S", 270 => "W", _ => (angle / 10).ToString(CultureInfo.InvariantCulture) };
            var text = Text(label, radius < 60 ? 9 : 16); text.Width = radius * .4;
            text.RenderTransformOrigin = new Point(.5, .5);
            text.RenderTransform = new RotateTransform(normalized);
            Put(card, text, radius + Math.Sin(radians) * radius * .77 - radius * .2, radius - Math.Cos(radians) * radius * .77 - (radius < 60 ? 6 : 10));
        }
        Put(parent, new Ellipse { Width = d, Height = d, Stroke = Brushes.LightGray, StrokeThickness = 3 }, cx - radius, cy - radius);
        var pointer = new Polygon { Points = new PointCollection { new(cx, cy - radius + 3), new(cx - 6, cy - radius + 15), new(cx + 6, cy - radius + 15) }, Fill = Brushes.Yellow }; parent.Children.Add(pointer);
        double displayed = Math.Round(normalized, 2) >= 360 ? 0 : normalized;
        var value = Text(Number(displayed) + " deg", radius < 60 ? 10 : 20, Brushes.Yellow); value.Width = d; Put(parent, value, cx - radius, cy - 10);
    }
}
