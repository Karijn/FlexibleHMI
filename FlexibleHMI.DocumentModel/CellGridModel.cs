using System.Globalization;
using System.Text.Json;
using VariabeleManager.Interfaces;

namespace FlexibleHMI.DocumentModel;

/// <summary>Reads and resolves a saved cell-grid container without modifying its document.</summary>
public sealed class CellGridModel
{
    private readonly Settings _settings;
    private readonly IVariableHandler _variables;
    private readonly IReadOnlyList<HmiItem> _children;
    private readonly Dictionary<string, string> _sources;

    private CellGridModel(Settings settings, IReadOnlyList<HmiItem> children, IVariableHandler variables)
    {
        _settings = settings;
        _children = children;
        _variables = variables;
        _sources = settings.Base.TryGetProperty("PropertySources", out var sources) && sources.ValueKind == JsonValueKind.Object
            ? sources.Deserialize<Dictionary<string, string>>() ?? new() : new();
    }

    public static CellGridModel Load(HmiItem item, IVariableHandler variables)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(variables);
        if (item.Kind != "grid-control" || !item.Raw.TryGetProperty("Data", out var data)) throw new InvalidDataException("Invalid cell grid item.");
        Settings settings;
        try { settings = data.Deserialize<Settings>() ?? throw new InvalidDataException("Missing cell grid settings."); }
        catch (JsonException exception) { throw new InvalidDataException("Invalid cell grid settings.", exception); }
        if (settings.Base.ValueKind != JsonValueKind.Object || settings.RowCount is < 1 or > 100 || settings.ColumnCount is < 1 or > 100 ||
            settings.Rows is null || settings.Columns is null || settings.Cells is null || settings.ChildCells is null ||
            settings.Rows.Count > settings.RowCount || settings.Columns.Count > settings.ColumnCount || settings.Cells.Count > 10000 ||
            settings.Rows.Any(track => track is null || track.Size is null || track.Source is not null && string.IsNullOrWhiteSpace(track.Source)) ||
            settings.Columns.Any(track => track is null || track.Size is null || track.Source is not null && string.IsNullOrWhiteSpace(track.Source)) ||
            settings.Cells.Any(cell => cell is null) || settings.ChildCells.Any(index => index < -1 || index >= settings.Cells.Count))
            throw new InvalidDataException("Invalid cell grid size, tracks, cells or child assignments.");
        if (settings.Base.TryGetProperty("PropertySources", out var sourceData) && sourceData.ValueKind is not (JsonValueKind.Object or JsonValueKind.Null))
            throw new InvalidDataException("Invalid cell grid property sources.");
        CellGridModel model;
        try { model = new CellGridModel(settings, item.Children, variables); }
        catch (JsonException exception) { throw new InvalidDataException("Invalid cell grid property sources.", exception); }
        if (model._sources.Any(pair => pair.Value is null)) throw new InvalidDataException("Invalid cell grid property source.");
        foreach (var track in settings.Rows.Concat(settings.Columns)) _ = ParseTrack(track.Size!);
        _ = model.Read();
        return model;
    }

    public CellGridSnapshot Read()
    {
        var status = new List<string>();
        HmiValueSource Source(string name, string direct, IReadOnlyDictionary<string, string>? sources = null)
        {
            var map = sources ?? _sources;
            return new HmiValueSource(direct, map.TryGetValue(name, out var source) ? source.Trim() : "");
        }
        T Collect<T>(string name, HmiSourceResult<T> result) { if (result.Status is not null) status.Add($"{name}: {result.Status}"); return result.Value; }
        int Number(string name, int value, int min, int max, IReadOnlyDictionary<string, string>? sources = null)
        {
            var source = Source(name, value.ToString(CultureInfo.InvariantCulture), sources);
            if (source.PropertyName.Length == 0) return value;
            var found = VariabeleBinding.TryGet<double>(_variables, source.PropertyName, out var number);
            if (!found && VariabeleBinding.TryGet<int>(_variables, source.PropertyName, out var integer))
            {
                number = integer;
                found = true;
            }
            if (found)
            {
                var rounded = Math.Round(number);
                if (double.IsFinite(rounded) && rounded >= min && rounded <= max) return (int)rounded;
            }
            status.Add($"{name}: property '{source.PropertyName}' has an invalid value; using the direct value.");
            return value;
        }
        double NonNegative(string name, double value, IReadOnlyDictionary<string, string>? sources = null) =>
            Collect(name, Source(name, value.ToString("R", CultureInfo.InvariantCulture), sources).ResolveNumber(_variables, 0, double.MaxValue));
        bool Flag(string name, bool value) => Collect(name, Source(name, value.ToString()).ResolveBoolean(_variables));
        string Choice(string name, string value, string[] choices, IReadOnlyDictionary<string, string> sources)
        {
            var canonical = choices.FirstOrDefault(c => string.Equals(c, value, StringComparison.OrdinalIgnoreCase)) ?? throw new InvalidDataException($"Invalid cell {name}.");
            return Collect(name, Source(name, canonical, sources).ResolveChoice(_variables, choices));
        }
        System.Drawing.Color Color(string name, string value, IReadOnlyDictionary<string, string> sources) => Collect(name, Source(name, value, sources).ResolveColor(_variables));
        int rows = Number("RowCount", _settings.RowCount, 1, 100), columns = Number("ColumnCount", _settings.ColumnCount, 1, 100);
        bool equalRows = Flag("EqualRowHeights", _settings.EqualRowHeights), equalColumns = Flag("EqualColumnWidths", _settings.EqualColumnWidths);
        bool showGrid = Flag("ShowGrid", _settings.ShowGrid), showBorders = Flag("ShowCellBorders", _settings.ShowCellBorders);
        IReadOnlyList<CellGridTrack> Tracks(List<Track> tracks, int count, bool equal, string label)
        {
            var result = new List<CellGridTrack>();
            for (int i = 0; i < count; i++)
            {
                var track = i < tracks.Count ? tracks[i] : new Track { Size = "" };
                var direct = ParseTrack(track.Size!);
                if (equal) { result.Add(new CellGridTrack(CellGridTrackKind.Star, 1)); continue; }
                if (!string.IsNullOrEmpty(track.Source))
                {
                    var bound = new HmiValueSource("0", track.Source).ResolveNumber(_variables, 0, double.MaxValue);
                    if (bound.Status is null) { result.Add(new CellGridTrack(CellGridTrackKind.Pixel, bound.Value)); continue; }
                    status.Add($"{label} {i + 1}: {bound.Status}");
                }
                result.Add(direct);
            }
            return result;
        }
        var rowTracks = Tracks(_settings.Rows!, rows, equalRows, "Row");
        var columnTracks = Tracks(_settings.Columns!, columns, equalColumns, "Column");
        var childrenByCell = Enumerable.Range(0, _settings.Cells!.Count).Select(_ => new List<HmiItem>()).ToArray();
        int defaultCell = _settings.Cells.Count == 0 ? -1 : Enumerable.Range(0, _settings.Cells.Count)
            .OrderBy(index => _settings.Cells[index].Row).ThenBy(index => _settings.Cells[index].Column).First();
        for (int index = 0; index < _children.Count; index++)
        {
            int assignment = index < _settings.ChildCells!.Count ? _settings.ChildCells[index] : defaultCell;
            if (assignment >= 0) childrenByCell[assignment].Add(_children[index]);
        }
        var cells = new List<CellGridCell>();
        for (int i = 0; i < _settings.Cells.Count; i++)
        {
            var cell = _settings.Cells[i];
            if (cell.Row is < 0 or > 99 || cell.Column is < 0 or > 99 || cell.RowSpan is < 1 or > 100 || cell.ColumnSpan is < 1 or > 100 ||
                !double.IsFinite(cell.Padding) || cell.Padding < 0 || !double.IsFinite(cell.Margin) || cell.Margin < 0 || !double.IsFinite(cell.BorderWidth) || cell.BorderWidth < 0)
                throw new InvalidDataException($"Invalid cell {i + 1} placement or dimensions.");
            var sources = cell.Sources ?? new Dictionary<string, string>();
            string[] keys = ["Row", "Column", "RowSpan", "ColumnSpan", "Panel", "Orientation", "HorizontalAlignment", "VerticalAlignment", "Padding", "Margin", "BorderWidth", "BorderColor", "OuterColor", "BackgroundColor"];
            if (sources.Any(pair => !keys.Contains(pair.Key) || string.IsNullOrWhiteSpace(pair.Value))) throw new InvalidDataException($"Invalid cell {i + 1} sources.");
            var children = childrenByCell[i];
            cells.Add(new CellGridCell(Number("Row", cell.Row, 0, 99, sources), Number("Column", cell.Column, 0, 99, sources),
                Number("RowSpan", cell.RowSpan, 1, 100, sources), Number("ColumnSpan", cell.ColumnSpan, 1, 100, sources),
                Choice("Panel", cell.Panel ?? "", ["Stack", "Wrap"], sources), Choice("Orientation", cell.Orientation ?? "", ["Horizontal", "Vertical"], sources),
                Choice("HorizontalAlignment", cell.HorizontalAlignment ?? "Stretch", ["Left", "Center", "Right", "Stretch"], sources),
                Choice("VerticalAlignment", cell.VerticalAlignment ?? "Stretch", ["Top", "Center", "Bottom", "Stretch"], sources),
                NonNegative("Padding", cell.Padding, sources), NonNegative("Margin", cell.Margin, sources), NonNegative("BorderWidth", cell.BorderWidth, sources),
                Color("BorderColor", cell.BorderColor ?? "", sources), Color("OuterColor", cell.OuterColor ?? "", sources), Color("BackgroundColor", cell.BackgroundColor ?? "", sources), children));
        }
        return new CellGridSnapshot(rows, columns, rowTracks, columnTracks, showGrid, showBorders, cells, status);
    }

    private static CellGridTrack ParseTrack(string text)
    {
        text = text.Trim();
        if (text.Length == 0 || text.Equals("Auto", StringComparison.OrdinalIgnoreCase)) return new(CellGridTrackKind.Auto, 0);
        bool star = text.EndsWith('*');
        var number = star ? text[..^1] : text;
        if (star && number.Length == 0) return new(CellGridTrackKind.Star, 1);
        if (!double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) || !double.IsFinite(value) || value < 0)
            throw new InvalidDataException("Invalid cell grid track size.");
        return new(star ? CellGridTrackKind.Star : CellGridTrackKind.Pixel, value);
    }

    private sealed class Settings
    {
        public JsonElement Base { get; set; }
        public int RowCount { get; set; }
        public int ColumnCount { get; set; }
        public bool EqualRowHeights { get; set; }
        public bool EqualColumnWidths { get; set; }
        public bool ShowGrid { get; set; }
        public bool ShowCellBorders { get; set; } = true;
        public List<Track>? Rows { get; set; }
        public List<Track>? Columns { get; set; }
        public List<Cell>? Cells { get; set; }
        public List<int>? ChildCells { get; set; }
    }
    private sealed class Track { public string? Size { get; set; } public string? Source { get; set; } }
    private sealed class Cell
    {
        public int Row { get; set; } public int Column { get; set; } public int RowSpan { get; set; } public int ColumnSpan { get; set; }
        public string? Panel { get; set; } public string? Orientation { get; set; }
        public string? HorizontalAlignment { get; set; } public string? VerticalAlignment { get; set; }
        public double Padding { get; set; } public double Margin { get; set; } public double BorderWidth { get; set; }
        public string? BorderColor { get; set; } public string? OuterColor { get; set; } public string? BackgroundColor { get; set; }
        public Dictionary<string, string>? Sources { get; set; }
    }
}

public enum CellGridTrackKind { Auto, Pixel, Star }
public sealed record CellGridTrack(CellGridTrackKind Kind, double Value);
public sealed record CellGridCell(int Row, int Column, int RowSpan, int ColumnSpan, string Panel, string Orientation, string HorizontalAlignment, string VerticalAlignment,
    double Padding, double Margin, double BorderWidth, System.Drawing.Color BorderColor, System.Drawing.Color OuterColor, System.Drawing.Color BackgroundColor, IReadOnlyList<HmiItem> Children);
public sealed record CellGridSnapshot(int Rows, int Columns, IReadOnlyList<CellGridTrack> RowTracks, IReadOnlyList<CellGridTrack> ColumnTracks,
    bool ShowGrid, bool ShowCellBorders, IReadOnlyList<CellGridCell> Cells, IReadOnlyList<string> Status);
