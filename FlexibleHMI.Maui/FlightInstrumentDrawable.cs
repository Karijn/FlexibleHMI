using System.Globalization;
using FlexibleHMI.DocumentModel;
using Microsoft.Maui.Graphics;

namespace FlexibleHMI.Maui;

/// <summary>Renders a scalable illustration of the attitude indicator, compass, or PFD.</summary>
public sealed class FlightInstrumentDrawable : IDrawable
{
    public FlightInstrumentSnapshot? Snapshot { get; set; }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        if (Snapshot is not { } model || dirtyRect.Width <= 0 || dirtyRect.Height <= 0) return;
        canvas.SaveState();
        float scale = Math.Min(dirtyRect.Width, dirtyRect.Height) / 300f;
        canvas.Translate(dirtyRect.X + (dirtyRect.Width - 300 * scale) / 2, dirtyRect.Y + (dirtyRect.Height - 300 * scale) / 2);
        canvas.Scale(scale, scale);
        canvas.FillColor = Colors.Black;
        canvas.FillRectangle(0, 0, 300, 300);
        if (model.Kind == "compass") Compass(canvas, 150, 150, 135, model.Value("Heading"));
        else if (model.Kind == "attitude-indicator") Attitude(canvas, 150, 150, 135, model.Value("Pitch"), model.Value("Roll"));
        else
        {
            Attitude(canvas, 150, 113, 90, model.Value("Pitch"), model.Value("Roll"));
            Compass(canvas, 150, 245, 48, model.Value("Heading"));
            Readout(canvas, "IAS", model.Value("Airspeed"), 4, 86);
            Readout(canvas, "ALT", model.Value("Altitude"), 232, 86);
            Readout(canvas, "V/S", model.Value("VerticalSpeed"), 232, 154);
        }
        canvas.RestoreState();
    }

    private static void Attitude(ICanvas canvas, float x, float y, float radius, double pitch, double roll)
    {
        canvas.SaveState();
        var clip = new PathF();
        clip.AppendCircle(x, y, radius);
        canvas.ClipPath(clip);
        canvas.Translate(x, y);
        canvas.Rotate((float)(-roll % 360));
        float offset = (float)(Math.Clamp(pitch, -90, 90) * radius / 45);
        canvas.FillColor = Colors.SteelBlue;
        canvas.FillRectangle(-radius * 4, -radius * 4 + offset, radius * 8, radius * 4);
        canvas.FillColor = Colors.SaddleBrown;
        canvas.FillRectangle(-radius * 4, offset, radius * 8, radius * 4);
        canvas.StrokeColor = Colors.White;
        canvas.StrokeSize = 2;
        canvas.DrawLine(-radius * 4, offset, radius * 4, offset);
        for (int angle = -60; angle <= 60; angle += 10)
        {
            if (angle == 0) continue;
            float lineY = offset - angle * radius / 45;
            float width = radius * (angle % 20 == 0 ? .55f : .32f);
            canvas.DrawLine(-width / 2, lineY, width / 2, lineY);
            if (angle % 20 == 0)
            {
                string text = Math.Abs(angle).ToString(CultureInfo.InvariantCulture);
                Text(canvas, text, -width / 2 - radius * .25f, lineY - 6, radius * .22f, 14, radius < 100 ? 8 : 11, Colors.White);
                Text(canvas, text, width / 2 + 2, lineY - 6, radius * .22f, 14, radius < 100 ? 8 : 11, Colors.White);
            }
        }
        canvas.RestoreState();
        for (int angle = -60; angle <= 60; angle += 10) Tick(canvas, x, y, radius, angle, .96f, angle % 30 == 0 ? .87f : .91f, angle % 30 == 0 ? 2 : 1);
        canvas.FillColor = Colors.Gold;
        var pointer = new PathF();
        pointer.MoveTo(x, y - 4); pointer.LineTo(x - radius * .1f, y + radius * .08f); pointer.LineTo(x + radius * .1f, y + radius * .08f); pointer.Close();
        canvas.FillPath(pointer);
        canvas.FillRectangle(x - radius * .53f, y - 2, radius * .28f, 4);
        canvas.FillRectangle(x + radius * .25f, y - 2, radius * .28f, 4);
        canvas.StrokeColor = Colors.LightGray; canvas.StrokeSize = 4; canvas.DrawCircle(x, y, radius);
        Text(canvas, $"P {Number(pitch)} deg   R {Number(roll)} deg", x - radius, y + radius * .72f, radius * 2, 20, radius < 100 ? 10 : 14, Colors.White);
    }

    private static void Compass(ICanvas canvas, float x, float y, float radius, double heading)
    {
        double normalized = ((heading % 360) + 360) % 360;
        canvas.FillColor = Colors.Black; canvas.FillCircle(x, y, radius);
        for (int angle = 0; angle < 360; angle += 10)
            Tick(canvas, x, y, radius, angle - normalized, .97f, angle % 30 == 0 ? .88f : .92f, angle % 30 == 0 ? 2 : 1);
        for (int angle = 0; angle < 360; angle += 30)
        {
            double radians = (angle - normalized) * Math.PI / 180;
            string label = angle switch { 0 => "N", 90 => "E", 180 => "S", 270 => "W", _ => (angle / 10).ToString(CultureInfo.InvariantCulture) };
            float tx = x + (float)Math.Sin(radians) * radius * .77f;
            float ty = y - (float)Math.Cos(radians) * radius * .77f;
            Text(canvas, label, tx - radius * .2f, ty - 10, radius * .4f, 20, radius < 60 ? 9 : 16, Colors.White);
        }
        canvas.StrokeColor = Colors.LightGray; canvas.StrokeSize = 3; canvas.DrawCircle(x, y, radius);
        canvas.FillColor = Colors.Yellow;
        var pointer = new PathF(); pointer.MoveTo(x, y - radius + 3); pointer.LineTo(x - 6, y - radius + 15); pointer.LineTo(x + 6, y - radius + 15); pointer.Close(); canvas.FillPath(pointer);
        double displayed = Math.Round(normalized, 2) >= 360 ? 0 : normalized;
        Text(canvas, Number(displayed) + " deg", x - radius, y - 10, radius * 2, 24, radius < 60 ? 10 : 20, Colors.Yellow);
    }

    private static void Tick(ICanvas canvas, float x, float y, float radius, double degrees, float outer, float inner, float thickness)
    {
        double radians = degrees * Math.PI / 180;
        float sx = (float)Math.Sin(radians), sy = (float)Math.Cos(radians);
        canvas.StrokeColor = Colors.White; canvas.StrokeSize = thickness;
        canvas.DrawLine(x + sx * radius * inner, y - sy * radius * inner, x + sx * radius * outer, y - sy * radius * outer);
    }

    private static void Readout(ICanvas canvas, string label, double value, float x, float y)
    {
        canvas.FillColor = Colors.Black; canvas.FillRoundedRectangle(x, y, 64, 42, 4);
        canvas.StrokeColor = Colors.SlateGray; canvas.StrokeSize = 1; canvas.DrawRoundedRectangle(x, y, 64, 42, 4);
        Text(canvas, label, x + 2, y + 3, 60, 16, 12, Colors.LightGreen);
        Text(canvas, Number(value), x + 2, y + 19, 60, 18, 12, Colors.LightGreen);
    }

    private static void Text(ICanvas canvas, string value, float x, float y, float width, float height, float size, Color color)
    {
        canvas.FontColor = color; canvas.FontSize = size;
        canvas.DrawString(value, x, y, width, height, HorizontalAlignment.Center, VerticalAlignment.Center);
    }
    private static string Number(double value)
    {
        string number = value.ToString("0.##", CultureInfo.CurrentCulture);
        return number.Length > 10 ? value.ToString("G4", CultureInfo.CurrentCulture) : number;
    }
}
