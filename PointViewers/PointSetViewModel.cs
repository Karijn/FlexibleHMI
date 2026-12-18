using System.ComponentModel;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using VariabeleManager.Interfaces;

namespace PointViewers;

public enum PointConnectionMode
{
    Points,
    Lines,
    Plane
}

public partial class PointSetViewModel : ObservableObject
{
    private readonly IVariableHandler _variables;
    private readonly int _dimensions;
    private readonly Action _changed;
    private IReadOnlyList<PointSample> _points = [];
    [ObservableProperty] private string _name = string.Empty;
    [ObservableProperty] private string _sourceProperty = string.Empty;
    [ObservableProperty] private string _directJson = string.Empty;
    [ObservableProperty] private PointConnectionMode _connection = PointConnectionMode.Points;
    [ObservableProperty] private Color _color = Colors.Cyan;
    [ObservableProperty] private double _pointSize = 6;
    [ObservableProperty] private double _lineWidth = 2;
    [ObservableProperty] private string _status = string.Empty;

    public PointSetViewModel(IVariableHandler variables, int dimensions, Action changed)
    {
        _variables = variables;
        _dimensions = dimensions;
        _changed = changed;
        Refresh();
    }

    public IReadOnlyList<PointSample> Points => _points;
    public IReadOnlyList<PointConnectionMode> ConnectionModes { get; } = Enum.GetValues<PointConnectionMode>();
    public IVariableHandler Variables => _variables;

    partial void OnNameChanged(string value) => _changed();
    partial void OnSourcePropertyChanged(string value) { SourceProperty = value?.Trim() ?? string.Empty; Refresh(); }
    partial void OnDirectJsonChanged(string value) => Refresh();
    partial void OnConnectionChanged(PointConnectionMode value) => _changed();
    partial void OnColorChanged(Color value) => _changed();
    partial void OnPointSizeChanged(double value)
    {
        if (!double.IsFinite(value) || value is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(value));
        _changed();
    }
    partial void OnLineWidthChanged(double value)
    {
        if (!double.IsFinite(value) || value is < .25 or > 100) throw new ArgumentOutOfRangeException(nameof(value));
        _changed();
    }

    internal void Refresh()
    {
        PointSample[] points;
        string error;
        if (SourceProperty.Length == 0)
            PointData.TryParseJson(DirectJson, _dimensions, out points, out error);
        else
        {
            object? value = _variables.GetVariableNames().Contains(SourceProperty, StringComparer.Ordinal)
                ? (_variables.TryGet<ArrayValue>(SourceProperty, out var array) ? array : _variables.TryGet<MatrixValue>(SourceProperty, out var matrix) ? matrix : null)
                : null;
            if (!PointData.TryFromValue(value, _dimensions, out points, out error))
                error = $"Property '{SourceProperty}' {char.ToLowerInvariant(error[0])}{error[1..]}";
        }
        Status = error;
        _points = points;
        OnPropertyChanged(nameof(Points));
    }

    internal PointSetSettings Save() => new(Name, SourceProperty, DirectJson, Connection, Color.ToString(), PointSize, LineWidth);
    internal static PointSetViewModel Load(PointSetSettings settings, IVariableHandler variables, int dimensions, Action changed)
    {
        Color color;
        try { color = (Color)ColorConverter.ConvertFromString(settings.Color); }
        catch (Exception ex) when (ex is FormatException or ArgumentException or NotSupportedException) { throw new InvalidOperationException("Invalid point set color.", ex); }
        if (settings.SourceProperty is null || settings.DirectJson is null || !Enum.IsDefined(settings.Connection) ||
            !double.IsFinite(settings.PointSize) || settings.PointSize is < 1 or > 100 ||
            !double.IsFinite(settings.LineWidth) || settings.LineWidth is < .25 or > 100 ||
            (settings.SourceProperty.Length == 0 && !PointData.TryParseJson(settings.DirectJson, dimensions, out _, out _)))
            throw new InvalidOperationException("Invalid point set settings.");
        return new PointSetViewModel(variables, dimensions, changed)
        {
            Name = settings.Name ?? string.Empty,
            SourceProperty = settings.SourceProperty,
            DirectJson = settings.DirectJson,
            Connection = settings.Connection,
            Color = color,
            PointSize = settings.PointSize,
            LineWidth = settings.LineWidth
        };
    }
}

public sealed record PointSetSettings(string? Name, string? SourceProperty, string? DirectJson, PointConnectionMode Connection, string? Color, double PointSize, double LineWidth);
