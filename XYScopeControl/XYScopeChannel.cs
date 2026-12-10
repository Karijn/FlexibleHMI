using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using VariabeleManager.Interfaces;

namespace OscilloscopeControl;

/// <summary>One XY signal, its property bindings, display scaling and optional fading history.</summary>
public sealed class XYScopeChannel : ObservableObject
{
    private const int MaxTrailPoints = 5000;
    private readonly IVariableHandler _variables;
    private readonly Action _changed;
    private string _name = "Channel", _nameProperty = "", _colorProperty = "", _xProperty = "", _yProperty = "";
    private string _xOffsetProperty = "", _yOffsetProperty = "", _xAmplitudeProperty = "", _yAmplitudeProperty = "";
    private string _showTrailProperty = "", _trailSecondsProperty = "", _strokeWidthProperty = "";
    private Color _color = Colors.Lime;
    private double _x, _y, _xOffset, _yOffset, _xAmplitude = 1, _yAmplitude = 1, _trailSeconds = 2, _strokeWidth = 1.5;
    private bool _showTrail;
    private readonly List<TrailPoint> _trail = [];
    private bool _breakTrail = true;
    private string _status = "";

    internal XYScopeChannel(IVariableHandler variables, Action changed)
    {
        _variables = variables; _changed = changed;
        XEditor = NumberEditor(nameof(X), () => X, value => X = value, () => XProperty, -1e12, 1e12);
        YEditor = NumberEditor(nameof(Y), () => Y, value => Y = value, () => YProperty, -1e12, 1e12);
        XOffsetEditor = NumberEditor(nameof(XOffset), () => XOffset, value => XOffset = value, () => XOffsetProperty, -1e12, 1e12);
        YOffsetEditor = NumberEditor(nameof(YOffset), () => YOffset, value => YOffset = value, () => YOffsetProperty, -1e12, 1e12);
        XAmplitudeEditor = NumberEditor(nameof(XAmplitude), () => XAmplitude, value => XAmplitude = value, () => XAmplitudeProperty, 1e-9, 1e9);
        YAmplitudeEditor = NumberEditor(nameof(YAmplitude), () => YAmplitude, value => YAmplitude = value, () => YAmplitudeProperty, 1e-9, 1e9);
        TrailSecondsEditor = NumberEditor(nameof(TrailSeconds), () => TrailSeconds, value => TrailSeconds = value, () => TrailSecondsProperty, 0.02, 100);
        StrokeWidthEditor = NumberEditor(nameof(StrokeWidth), () => StrokeWidth, value => StrokeWidth = value, () => StrokeWidthProperty, 0.1, 100);
    }
    private XYScopeNumberEditor NumberEditor(string property, Func<double> get, Action<double> set, Func<string> source, double min, double max) => new(this, property, get, set, source, min, max);
    public XYScopeNumberEditor XEditor { get; }
    public XYScopeNumberEditor YEditor { get; }
    public XYScopeNumberEditor XOffsetEditor { get; }
    public XYScopeNumberEditor YOffsetEditor { get; }
    public XYScopeNumberEditor XAmplitudeEditor { get; }
    public XYScopeNumberEditor YAmplitudeEditor { get; }
    public XYScopeNumberEditor TrailSecondsEditor { get; }
    public XYScopeNumberEditor StrokeWidthEditor { get; }
    public string Name { get => _name; set => Set(ref _name, value ?? throw new ArgumentNullException(nameof(value))); }
    public string NameProperty { get => _nameProperty; set => SetBinding(ref _nameProperty, value); }
    public Color Color { get => _color; set => Set(ref _color, value); }
    public string ColorProperty { get => _colorProperty; set => SetBinding(ref _colorProperty, value); }
    public double X { get => _x; set => SetNumber(ref _x, value, false); }
    public double Y { get => _y; set => SetNumber(ref _y, value, false); }
    public string XProperty { get => _xProperty; set => SetBinding(ref _xProperty, value); }
    public string YProperty { get => _yProperty; set => SetBinding(ref _yProperty, value); }
    public double XOffset { get => _xOffset; set => SetNumber(ref _xOffset, value, false); }
    public double YOffset { get => _yOffset; set => SetNumber(ref _yOffset, value, false); }
    public string XOffsetProperty { get => _xOffsetProperty; set => SetBinding(ref _xOffsetProperty, value); }
    public string YOffsetProperty { get => _yOffsetProperty; set => SetBinding(ref _yOffsetProperty, value); }
    public double XAmplitude { get => _xAmplitude; set => SetNumber(ref _xAmplitude, value, true); }
    public double YAmplitude { get => _yAmplitude; set => SetNumber(ref _yAmplitude, value, true); }
    public string XAmplitudeProperty { get => _xAmplitudeProperty; set => SetBinding(ref _xAmplitudeProperty, value); }
    public string YAmplitudeProperty { get => _yAmplitudeProperty; set => SetBinding(ref _yAmplitudeProperty, value); }
    public bool ShowTrail { get => _showTrail; set { if (SetProperty(ref _showTrail, value)) _changed(); } }
    public string ShowTrailProperty { get => _showTrailProperty; set => SetBinding(ref _showTrailProperty, value); }
    /// <summary>Time in seconds until a trail point has faded completely.</summary>
    public double TrailSeconds { get => _trailSeconds; set { if (!double.IsFinite(value) || value < 0.02 || value > 100) throw new ArgumentOutOfRangeException(nameof(value), "Trail duration must be between 0.02 and 100 seconds."); Set(ref _trailSeconds, value); } }
    public string TrailSecondsProperty { get => _trailSecondsProperty; set => SetBinding(ref _trailSecondsProperty, value); }
    /// <summary>Width of the trail in device-independent pixels.</summary>
    public double StrokeWidth { get => _strokeWidth; set { if (!ValidStrokeWidth(value)) throw new ArgumentOutOfRangeException(nameof(value), "Stroke width must be between 0.1 and 100."); Set(ref _strokeWidth, value); } }
    public string StrokeWidthProperty { get => _strokeWidthProperty; set => SetBinding(ref _strokeWidthProperty, value); }
    public bool EffectiveShowTrail { get; private set; }
    public double EffectiveTrailSeconds { get; private set; } = 2;
    public double EffectiveStrokeWidth { get; private set; } = 1.5;
    public string Status { get => _status; private set => SetProperty(ref _status, value); }
    public string EffectiveName { get; private set; } = "";
    public Color EffectiveColor { get; private set; }
    public Brush? EffectiveBrush { get; private set; }
    public Point? Position { get; private set; }
    internal IReadOnlyList<TrailPoint> Trail => _trail;
    internal readonly record struct TrailPoint(Point Position, double Time, bool BreakBefore);

    internal IEnumerable<(string Name, string Label)> References =>
    [ (XProperty, "X"), (YProperty, "Y"), (XOffsetProperty, "X offset"), (YOffsetProperty, "Y offset"),
      (XAmplitudeProperty, "X amplitude"), (YAmplitudeProperty, "Y amplitude"), (NameProperty, "name"), (ColorProperty, "color"),
      (ShowTrailProperty, "trail"), (TrailSecondsProperty, "trail duration"), (StrokeWidthProperty, "stroke width") ];

    private void Set<T>(ref T field, T value, [CallerMemberName] string? property = null)
    {
        if (SetProperty(ref field, value, property)) _changed();
    }
    private void SetBinding(ref string field, string? value, [CallerMemberName] string? property = null) => Set(ref field, value?.Trim() ?? "", property);
    private void SetNumber(ref double field, double value, bool positive, [CallerMemberName] string? property = null)
    {
        if (!ValidNumber(value, positive)) throw new ArgumentOutOfRangeException(property, positive ? "Amplitude must be between 1e-9 and 1e9." : "Value must be finite and between -1e12 and 1e12.");
        Set(ref field, value, property);
    }
    private static bool ValidNumber(double value, bool positive) => double.IsFinite(value) && (positive ? value is >= 1e-9 and <= 1e9 : value is >= -1e12 and <= 1e12);
    private static bool ValidStrokeWidth(double value) => double.IsFinite(value) && value is >= 0.1 and <= 100;

    private double? ResolveNumber(string property, double direct, string label, bool positive, List<string> errors)
    {
        if (property.Length == 0) return direct;
        double number;
        if (VariabeleBinding.TryGet<double>(_variables, property, out var d)) number = d;
        else if (VariabeleBinding.TryGet<int>(_variables, property, out var i)) number = i;
        else { errors.Add($"{label}: property '{property}' is unavailable or not numeric."); return null; }
        if (!ValidNumber(number, positive)) { errors.Add($"{label}: property '{property}' is outside the valid range."); return null; }
        return number;
    }

    internal void Update(double now, bool sample)
    {
        var errors = new List<string>();
        EffectiveName = Name;
        if (NameProperty.Length > 0)
        {
            if (VariabeleBinding.TryGet<string>(_variables, NameProperty, out var name) && name is not null) EffectiveName = name;
            else errors.Add($"Name: property '{NameProperty}' is unavailable or not a string.");
        }
        EffectiveColor = Color;
        EffectiveBrush = null;
        if (ColorProperty.Length > 0)
        {
            if (Controls.UI.VariableBrush.TryGet(_variables, ColorProperty, out var brush)) EffectiveBrush = brush;
            else if (VariabeleBinding.TryGet<System.Drawing.Color>(_variables, ColorProperty, out var color)) EffectiveColor = Color.FromArgb(color.A, color.R, color.G, color.B);
            else errors.Add($"Color: property '{ColorProperty}' is unavailable or not a color or brush.");
        }
        var x = ResolveNumber(XProperty, X, "X", false, errors);
        var y = ResolveNumber(YProperty, Y, "Y", false, errors);
        var xo = ResolveNumber(XOffsetProperty, XOffset, "X offset", false, errors);
        var yo = ResolveNumber(YOffsetProperty, YOffset, "Y offset", false, errors);
        var xa = ResolveNumber(XAmplitudeProperty, XAmplitude, "X amplitude", true, errors);
        var ya = ResolveNumber(YAmplitudeProperty, YAmplitude, "Y amplitude", true, errors);
        Position = x.HasValue && y.HasValue && xo.HasValue && yo.HasValue && xa.HasValue && ya.HasValue
            ? new Point((x.Value + xo.Value) / xa.Value, (y.Value + yo.Value) / ya.Value) : null;
        bool showTrail = ShowTrail;
        if (ShowTrailProperty.Length > 0 && !VariabeleBinding.TryGet<bool>(_variables, ShowTrailProperty, out showTrail))
        {
            errors.Add($"Trail: property '{ShowTrailProperty}' is unavailable or not Boolean.");
            showTrail = false;
        }
        var duration = ResolveNumber(TrailSecondsProperty, TrailSeconds, "Trail duration", false, errors);
        if (duration.HasValue && (duration.Value < 0.02 || duration.Value > 100))
        {
            errors.Add("Trail duration must be between 0.02 and 100 seconds.");
            duration = null;
        }
        EffectiveTrailSeconds = duration ?? TrailSeconds;
        EffectiveShowTrail = showTrail && duration.HasValue;
        var strokeWidth = ResolveNumber(StrokeWidthProperty, StrokeWidth, "Stroke width", false, errors);
        if (strokeWidth.HasValue && !ValidStrokeWidth(strokeWidth.Value))
        {
            errors.Add("Stroke width must be between 0.1 and 100.");
            strokeWidth = null;
        }
        EffectiveStrokeWidth = strokeWidth ?? StrokeWidth;
        Status = string.Join(" ", errors);
        if (!EffectiveShowTrail) { _trail.Clear(); _breakTrail = true; return; }
        int expired = 0;
        while (expired < _trail.Count && now - _trail[expired].Time >= EffectiveTrailSeconds) expired++;
        if (expired > 0) _trail.RemoveRange(0, expired);
        if (Position is not { } point) { _breakTrail = true; return; }
        if (!sample) return;
        _trail.Add(new TrailPoint(point, now, _breakTrail));
        _breakTrail = false;
        if (_trail.Count > MaxTrailPoints) _trail.RemoveAt(0);
    }

    internal void ResetHistory() { _trail.Clear(); _breakTrail = true; Position = null; }

    internal Settings Save() => new(Name, NameProperty, Color.ToString(), ColorProperty, X, XProperty, Y, YProperty, XOffset, XOffsetProperty, YOffset, YOffsetProperty, XAmplitude, XAmplitudeProperty, YAmplitude, YAmplitudeProperty, ShowTrail, TrailSeconds, ShowTrailProperty, TrailSecondsProperty, StrokeWidth, StrokeWidthProperty);
    internal sealed record Settings(string Name, string NameProperty, string Color, string ColorProperty, double X, string XProperty, double Y, string YProperty,
        double XOffset, string XOffsetProperty, double YOffset, string YOffsetProperty, double XAmplitude, string XAmplitudeProperty, double YAmplitude, string YAmplitudeProperty, bool ShowTrail, double TrailSeconds, string? ShowTrailProperty = "", string? TrailSecondsProperty = "", double StrokeWidth = 1.5, string? StrokeWidthProperty = "");

    internal static XYScopeChannel Restore(Settings? s, IVariableHandler variables, Action changed)
    {
        if (s is null || s.Name is null || s.NameProperty is null || s.ColorProperty is null || s.XProperty is null || s.YProperty is null || s.XOffsetProperty is null || s.YOffsetProperty is null || s.XAmplitudeProperty is null || s.YAmplitudeProperty is null || s.ShowTrailProperty is null || s.TrailSecondsProperty is null || s.StrokeWidthProperty is null || string.IsNullOrWhiteSpace(s.Color) ||
            !ValidNumber(s.X, false) || !ValidNumber(s.Y, false) || !ValidNumber(s.XOffset, false) || !ValidNumber(s.YOffset, false) || !ValidNumber(s.XAmplitude, true) || !ValidNumber(s.YAmplitude, true) || !double.IsFinite(s.TrailSeconds) || s.TrailSeconds < 0.02 || s.TrailSeconds > 100 || !ValidStrokeWidth(s.StrokeWidth))
            throw new InvalidDataException("Invalid XY scope channel settings.");
        Color color;
        try { color = (Color)ColorConverter.ConvertFromString(s.Color); }
        catch (Exception ex) when (ex is ArgumentException or FormatException or NotSupportedException) { throw new InvalidDataException("Invalid XY scope channel color.", ex); }
        return new XYScopeChannel(variables, changed) { Name = s.Name, NameProperty = s.NameProperty, Color = color, ColorProperty = s.ColorProperty,
            X = s.X, XProperty = s.XProperty, Y = s.Y, YProperty = s.YProperty, XOffset = s.XOffset, XOffsetProperty = s.XOffsetProperty,
            YOffset = s.YOffset, YOffsetProperty = s.YOffsetProperty, XAmplitude = s.XAmplitude, XAmplitudeProperty = s.XAmplitudeProperty,
            YAmplitude = s.YAmplitude, YAmplitudeProperty = s.YAmplitudeProperty, ShowTrail = s.ShowTrail, TrailSeconds = s.TrailSeconds,
            ShowTrailProperty = s.ShowTrailProperty, TrailSecondsProperty = s.TrailSecondsProperty, StrokeWidth = s.StrokeWidth, StrokeWidthProperty = s.StrokeWidthProperty };
    }
}
