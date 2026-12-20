using FlexibleHMI.DocumentModel;
using PointViewers;

namespace FlexibleHMI.Maui;

/// <summary>Renders orthographic 2D and 3D point-set previews.</summary>
public sealed class PointViewerDrawable : IDrawable
{
    public PointViewerSnapshot? Snapshot { get; set; }

    public void Draw(ICanvas canvas, RectF bounds)
    {
        canvas.FillColor = Colors.Black;
        canvas.FillRectangle(bounds);
        if (Snapshot is not { } snapshot || bounds.Width <= 0 || bounds.Height <= 0) return;
        double cx = bounds.Center.X, cy = bounds.Center.Y, scale = Math.Min(bounds.Width, bounds.Height) * .42 * snapshot.Camera.Zoom;
        (float X, float Y, double Depth)? Project(PointSample point)
        {
            var c = snapshot.Camera;
            double x = point.X - c.ViewX, y = point.Y - c.ViewY, z = point.Z - c.ViewZ, depth = 0;
            if (snapshot.Dimensions == 2)
            {
                var angle = c.Rotation % (2 * Math.PI);
                (x, y) = (x * Math.Cos(angle) - y * Math.Sin(angle), x * Math.Sin(angle) + y * Math.Cos(angle));
            }
            else
            {
                double yaw = c.Yaw % 360 * Math.PI / 180, pitch = c.Pitch * Math.PI / 180, roll = c.Roll % 360 * Math.PI / 180;
                double x1 = x * Math.Cos(yaw) + z * Math.Sin(yaw), z1 = -x * Math.Sin(yaw) + z * Math.Cos(yaw);
                double y2 = y * Math.Cos(pitch) - z1 * Math.Sin(pitch);
                depth = y * Math.Sin(pitch) + z1 * Math.Cos(pitch);
                x = x1 * Math.Cos(roll) - y2 * Math.Sin(roll); y = x1 * Math.Sin(roll) + y2 * Math.Cos(roll);
            }
            double px = cx + x * scale, py = cy - y * scale;
            return double.IsFinite(px) && double.IsFinite(py) && Math.Abs(px) < 1e7 && Math.Abs(py) < 1e7 ? ((float)px, (float)py, depth) : null;
        }
        if (snapshot.Camera.ShowAxes)
        {
            var origin = Project(new PointSample(0, 0, 0));
            foreach (var (end, color) in new[] { (new PointSample(1, 0, 0), Colors.Red), (new PointSample(0, 1, 0), Colors.Lime), (new PointSample(0, 0, 1), Colors.CornflowerBlue) }.Take(snapshot.Dimensions))
            {
                var target = Project(end);
                if (origin is { } a && target is { } b) { canvas.StrokeColor = color; canvas.StrokeSize = 1.5f; canvas.DrawLine(a.X, a.Y, b.X, b.Y); }
            }
        }
        foreach (var set in snapshot.Sets)
        {
            var color = Color.FromRgba(set.Color.R, set.Color.G, set.Color.B, set.Color.A);
            canvas.StrokeColor = color; canvas.StrokeSize = (float)set.LineWidth; canvas.FillColor = color;
            var projected = set.Points.Select(Project).ToArray();
            if (set.Connection == PointConnectionMode.Plane && projected.Length >= 3 && projected.All(point => point.HasValue))
            {
                var path = new PathF(); path.MoveTo(projected[0]!.Value.X, projected[0]!.Value.Y);
                foreach (var point in projected.Skip(1)) path.LineTo(point!.Value.X, point.Value.Y);
                path.Close(); canvas.FillColor = color.WithAlpha(color.Alpha * .27f); canvas.FillPath(path); canvas.DrawPath(path); canvas.FillColor = color;
            }
            else if (set.Connection != PointConnectionMode.Points)
                for (int i = 1; i < projected.Length; i++)
                    if (projected[i - 1] is { } a && projected[i] is { } b) canvas.DrawLine(a.X, a.Y, b.X, b.Y);
            var visible = projected.Where(point => point.HasValue).Select(point => point!.Value);
            if (snapshot.Dimensions == 3) visible = visible.OrderBy(point => point.Depth);
            foreach (var point in visible)
            {
                if (point.X < bounds.Left - 100 || point.X > bounds.Right + 100 || point.Y < bounds.Top - 100 || point.Y > bounds.Bottom + 100) continue;
                float size = (float)(set.PointSize * (snapshot.Dimensions == 3 ? Math.Clamp(1.15 - point.Depth * .15, .6, 1.4) : 1));
                canvas.FillCircle(point.X, point.Y, size / 2);
            }
        }
    }
}
