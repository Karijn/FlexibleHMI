using System.Globalization;
using System.Text.Json;
using PointViewers;
using VariabeleManager.Interfaces;

namespace FlexibleHMI.DocumentModel;

/// <summary>Reads saved 2D and 3D point viewers and resolves their live sources.</summary>
public sealed class PointViewerModel
{
    private readonly Settings _settings;
    private readonly IReadOnlyList<PointSetSettings> _sets;
    private readonly IVariableHandler _variables;
    private readonly Dictionary<string, string> _sources;
    public int Dimensions { get; }
    public static bool Supports(string kind) => kind is "points-2d" or "points-3d";

    private PointViewerModel(int dimensions, Settings settings, IReadOnlyList<PointSetSettings> sets, IVariableHandler variables, Dictionary<string, string> sources)
    { Dimensions = dimensions; _settings = settings; _sets = sets; _variables = variables; _sources = sources; }

    public static PointViewerModel Load(string kind, JsonElement data, IVariableHandler variables)
    {
        ArgumentNullException.ThrowIfNull(variables);
        int dimensions = kind switch { "points-2d" => 2, "points-3d" => 3, _ => throw new ArgumentException("Unknown point viewer kind.", nameof(kind)) };
        Settings settings;
        Dictionary<string, string> sources = new();
        try
        {
            settings = data.Deserialize<Settings>() ?? throw new InvalidDataException("Invalid point viewer settings.");
            if (settings.Base.ValueKind != JsonValueKind.Object) throw new InvalidDataException("Missing point viewer base settings.");
            if (settings.Base.TryGetProperty("PropertySources", out var sourceData) && sourceData.ValueKind != JsonValueKind.Null)
                sources = sourceData.Deserialize<Dictionary<string, string>>() ?? throw new InvalidDataException("Invalid point viewer sources.");
        }
        catch (JsonException exception) { throw new InvalidDataException("Invalid point viewer settings.", exception); }
        if (sources.Any(pair => pair.Value is null)) throw new InvalidDataException("Invalid point viewer source.");
        var sets = settings.Sets;
        if (sets is null || sets.Count == 0)
        {
            if (settings.SourceProperty is null || settings.DirectJson is null || settings.PointSize is null || settings.PointColor is null)
                throw new InvalidDataException("Invalid legacy point viewer settings.");
            sets = [new PointSetSettings("Set 1", settings.SourceProperty, settings.DirectJson, PointConnectionMode.Points, settings.PointColor, settings.PointSize.Value, 2)];
        }
        if (sets.Count > 10000) throw new InvalidDataException("Too many point sets.");
        foreach (var set in sets)
        {
            if (set is null || set.SourceProperty is null || set.DirectJson is null || !Enum.IsDefined(set.Connection) || !ColorValue.TryParse(set.Color, out _) ||
                !double.IsFinite(set.PointSize) || set.PointSize is < 1 or > 100 || !double.IsFinite(set.LineWidth) || set.LineWidth is < .25 or > 100 ||
                (set.SourceProperty.Trim().Length == 0 && !PointData.TryParseJson(set.DirectJson, dimensions, out _, out _)))
                throw new InvalidDataException("Invalid point set settings.");
        }
        var model = new PointViewerModel(dimensions, settings, sets, variables, sources);
        _ = model.Read();
        return model;
    }

    public PointViewerSnapshot Read()
    {
        var status = new List<string>();
        HmiValueSource Source(string name, string text) => new(text, _sources.TryGetValue(name, out var property) ? property.Trim() : "");
        double Number(string name, double value, double min = -double.MaxValue, double max = double.MaxValue)
        {
            var result = Source(name, value.ToString("R", CultureInfo.InvariantCulture)).ResolveNumber(_variables, min, max);
            if (result.Status is not null) status.Add($"{name}: {result.Status}");
            return result.Value;
        }
        bool Flag(string name, bool value)
        {
            var result = Source(name, value.ToString()).ResolveBoolean(_variables);
            if (result.Status is not null) status.Add($"{name}: {result.Status}");
            return result.Value;
        }
        var camera = new PointViewerCamera(Number("Zoom", _settings.Zoom ?? 1, .000001, 1000000), Number("ViewX", _settings.ViewX ?? 0), Number("ViewY", _settings.ViewY ?? 0),
            Number("ViewZ", _settings.ViewZ ?? 0), Number("Rotation", _settings.Rotation ?? 0), Number("Yaw", _settings.Yaw ?? -35), Number("Pitch", _settings.Pitch ?? -25, -89, 89),
            Number("Roll", _settings.Roll ?? 0), Flag("ShowAxes", _settings.ShowAxes ?? true));
        var sets = new List<PointViewerSet>();
        foreach (var set in _sets)
        {
            var source = set.SourceProperty!.Trim();
            PointSample[] points;
            string error;
            if (source.Length == 0) PointData.TryParseJson(set.DirectJson, Dimensions, out points, out error);
            else
            {
                _variables.TryGet<object>(source, out var value);
                PointData.TryFromValue(value, Dimensions, out points, out error);
                if (error.Length > 0) error = $"Property '{source}': {error}";
            }
            if (error.Length > 0) status.Add($"{set.Name}: {error}");
            ColorValue.TryParse(set.Color, out var color);
            sets.Add(new PointViewerSet(set.Name ?? "", set.Connection, color, set.PointSize, set.LineWidth, points));
        }
        return new PointViewerSnapshot(Dimensions, camera, sets, status);
    }

    private sealed class Settings
    {
        public JsonElement Base { get; set; }
        public List<PointSetSettings>? Sets { get; set; }
        public string? SourceProperty { get; set; } public string? DirectJson { get; set; } public double? PointSize { get; set; } public string? PointColor { get; set; }
        public bool? ShowAxes { get; set; } public double? Zoom { get; set; } public double? ViewX { get; set; } public double? ViewY { get; set; } public double? ViewZ { get; set; }
        public double? Rotation { get; set; } public double? Yaw { get; set; } public double? Pitch { get; set; } public double? Roll { get; set; }
    }
}

public sealed record PointViewerCamera(double Zoom, double ViewX, double ViewY, double ViewZ, double Rotation, double Yaw, double Pitch, double Roll, bool ShowAxes);
public sealed record PointViewerSet(string Name, PointConnectionMode Connection, System.Drawing.Color Color, double PointSize, double LineWidth, IReadOnlyList<PointSample> Points);
public sealed record PointViewerSnapshot(int Dimensions, PointViewerCamera Camera, IReadOnlyList<PointViewerSet> Sets, IReadOnlyList<string> Status);
