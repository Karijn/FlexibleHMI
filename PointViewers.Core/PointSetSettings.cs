namespace PointViewers;

/// <summary>Determines how points in a set are connected.</summary>
public enum PointConnectionMode
{
    Points,
    Lines,
    Plane
}

/// <summary>Serializable configuration for a point set.</summary>
public sealed record PointSetSettings(string? Name, string? SourceProperty, string? DirectJson, PointConnectionMode Connection, string? Color, double PointSize, double LineWidth);
