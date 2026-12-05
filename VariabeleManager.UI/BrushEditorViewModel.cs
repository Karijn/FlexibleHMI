using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace VariabeleManager.UI;

/// <summary>Edits a solid, linear, or radial brush without modifying the stored value.</summary>
public partial class BrushEditorViewModel : ObservableObject
{
    private Brush _original = Brushes.Black;
    private bool _loading;
    private bool _updatingDirection;

    /// <summary>Available brush kinds.</summary>
    public IReadOnlyList<string> Kinds { get; } = ["Solid", "Linear", "Radial"];
    /// <summary>The editable colors and offsets.</summary>
    public ObservableCollection<BrushStopViewModel> Stops { get; } = [];
    /// <summary>The selected brush kind.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGradient))]
    [NotifyPropertyChangedFor(nameof(IsLinear))]
    [NotifyPropertyChangedFor(nameof(IsRadial))]
    private string _kind = "Solid";
    /// <summary>Whether the selected kind is a gradient.</summary>
    public bool IsGradient => Kind is "Linear" or "Radial";
    /// <summary>Whether the selected kind is linear.</summary>
    public bool IsLinear => Kind == "Linear";
    /// <summary>Whether the selected kind is radial.</summary>
    public bool IsRadial => Kind == "Radial";
    /// <summary>Coordinate modes supported by WPF gradients.</summary>
    public IReadOnlyList<string> CoordinateModes { get; } = ["Relative (%)", "Absolute (DIP)"];
    /// <summary>The coordinate mode; changing it reinterprets the entered values.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Preview))]
    private string _coordinateMode = "Relative (%)";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Preview))] private string _startX = "0";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Preview))] private string _startY = "50";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Preview))] private string _endX = "100";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Preview))] private string _endY = "50";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Preview))] private string _centerX = "50";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Preview))] private string _centerY = "50";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Preview))] private string _originX = "50";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Preview))] private string _originY = "50";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Preview))] private string _radiusX = "50";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Preview))] private string _radiusY = "50";
    /// <summary>Direction in degrees clockwise from the positive X axis.</summary>
    [ObservableProperty] private string _direction = "0";
    /// <summary>Validation message for the direction command.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Preview))] private string _directionError = string.Empty;
    /// <summary>The current valid brush preview, or null while an input is invalid.</summary>
    public Brush? Preview => TryCreateBrush(out var brush, out _) ? brush : null;

    /// <summary>Initializes a new editor.</summary>
    public BrushEditorViewModel() => Load(Brushes.Black);

    /// <summary>Loads a copy of a brush into the editor.</summary>
    public void Load(Brush brush)
    {
        _loading = true;
        try
        {
            _original = brush.CloneCurrentValue();
            foreach (var stop in Stops) stop.PropertyChanged -= StopChanged;
            Stops.Clear();
            Kind = brush switch { SolidColorBrush => "Solid", LinearGradientBrush => "Linear", RadialGradientBrush => "Radial", _ => "Unsupported" };
            CoordinateMode = brush is GradientBrush { MappingMode: BrushMappingMode.Absolute } ? "Absolute (DIP)" : "Relative (%)";
            var scale = CoordinateMode == "Relative (%)" ? 100d : 1d;
            var linear = brush as LinearGradientBrush;
            var radial = brush as RadialGradientBrush;
            var start = linear?.StartPoint ?? new Point(0, 0.5);
            var end = linear?.EndPoint ?? new Point(1, 0.5);
            var center = radial?.Center ?? new Point(0.5, 0.5);
            var origin = radial?.GradientOrigin ?? new Point(0.5, 0.5);
            string Format(double value) => (value * scale).ToString("R", CultureInfo.CurrentCulture);
            StartX = Format(start.X); StartY = Format(start.Y); EndX = Format(end.X); EndY = Format(end.Y);
            CenterX = Format(center.X); CenterY = Format(center.Y); OriginX = Format(origin.X); OriginY = Format(origin.Y);
            RadiusX = Format(radial?.RadiusX ?? 0.5); RadiusY = Format(radial?.RadiusY ?? 0.5);
            if (brush is SolidColorBrush solid) AddStop(solid.Color, 0);
            else if (brush is GradientBrush gradient)
                foreach (var stop in gradient.GradientStops) AddStop(stop.Color, stop.Offset);
        }
        finally { _loading = false; }
        UpdateDirection();
        OnPropertyChanged(nameof(Preview));
    }

    partial void OnKindChanged(string value)
    {
        if (!_loading && (Kind == "Solid" || IsGradient) && Stops.Count == 0) AddStop(Colors.Black, 0);
        if (!_loading && IsGradient && Stops.Count == 1) AddStop(Colors.White, 1);
        OnPropertyChanged(nameof(Preview));
    }

    private void AddStop(Color color, double offset)
    {
        var stop = new BrushStopViewModel { Color = color, Offset = offset.ToString("R", CultureInfo.CurrentCulture) };
        stop.PropertyChanged += StopChanged;
        Stops.Add(stop);
    }

    private void StopChanged(object? sender, PropertyChangedEventArgs e) => OnPropertyChanged(nameof(Preview));

    partial void OnStartXChanged(string value) => UpdateDirection();
    partial void OnStartYChanged(string value) => UpdateDirection();
    partial void OnEndXChanged(string value) => UpdateDirection();
    partial void OnEndYChanged(string value) => UpdateDirection();
    partial void OnDirectionChanged(string value)
    {
        if (_loading || _updatingDirection) return;
        DirectionError = TryNumber(value, out var angle) && angle >= 0 && angle <= 360
            ? string.Empty : "Enter a finite direction angle between 0 and 360 degrees.";
    }

    private static bool TryNumber(string text, out double value) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value) && double.IsFinite(value);

    private bool TryGetEndpoints(out double startX, out double startY, out double endX, out double endY)
    {
        startX = startY = endX = endY = 0;
        return TryNumber(StartX, out startX) && TryNumber(StartY, out startY) &&
            TryNumber(EndX, out endX) && TryNumber(EndY, out endY);
    }

    private void UpdateDirection()
    {
        if (_loading || _updatingDirection) return;
        DirectionError = string.Empty;
        _updatingDirection = true;
        try
        {
            if (!TryGetEndpoints(out var startX, out var startY, out var endX, out var endY)) { Direction = string.Empty; return; }
            var dx = endX / 2 - startX / 2;
            var dy = endY / 2 - startY / 2;
            Direction = dx == 0 && dy == 0 ? string.Empty :
                ((Math.Atan2(dy, dx) * 180 / Math.PI + 360) % 360).ToString("0.###############", CultureInfo.CurrentCulture);
        }
        finally { _updatingDirection = false; }
    }

    [RelayCommand]
    private void ApplyDirection()
    {
        if (!TryNumber(Direction, out var angle) || angle < 0 || angle > 360) { DirectionError = "Enter a finite direction angle between 0 and 360 degrees."; return; }
        if (!TryGetEndpoints(out var startX, out var startY, out var endX, out var endY)) { DirectionError = "Enter valid start and end positions first."; return; }
        var dx = endX / 2 - startX / 2;
        var dy = endY / 2 - startY / 2;
        var largest = Math.Max(Math.Abs(dx), Math.Abs(dy));
        if (largest == 0) { DirectionError = "Start and end positions must differ to set a direction."; return; }
        var halfLength = largest * Math.Sqrt((dx / largest) * (dx / largest) + (dy / largest) * (dy / largest));
        var radians = (angle % 360) * Math.PI / 180;
        var x = halfLength * Math.Cos(radians);
        var y = halfLength * Math.Sin(radians);
        var middleX = startX / 2 + endX / 2;
        var middleY = startY / 2 + endY / 2;
        var newStartX = middleX - x; var newStartY = middleY - y;
        var newEndX = middleX + x; var newEndY = middleY + y;
        if (!double.IsFinite(newStartX) || !double.IsFinite(newStartY) || !double.IsFinite(newEndX) || !double.IsFinite(newEndY))
        {
            DirectionError = "The rotated positions are outside the supported range.";
            return;
        }
        _updatingDirection = true;
        try
        {
            StartX = newStartX.ToString("R", CultureInfo.CurrentCulture); StartY = newStartY.ToString("R", CultureInfo.CurrentCulture);
            EndX = newEndX.ToString("R", CultureInfo.CurrentCulture); EndY = newEndY.ToString("R", CultureInfo.CurrentCulture);
        }
        finally { _updatingDirection = false; }
        UpdateDirection();
    }

    [RelayCommand]
    private void AddGradientStop()
    {
        AddStop(Colors.White, 0.5);
        OnPropertyChanged(nameof(Preview));
    }

    [RelayCommand]
    private void RemoveGradientStop(BrushStopViewModel? stop)
    {
        if (stop is null || Stops.Count <= 1) return;
        stop.PropertyChanged -= StopChanged;
        Stops.Remove(stop);
        OnPropertyChanged(nameof(Preview));
    }

    /// <summary>Builds a frozen brush from the current input.</summary>
    public bool TryCreateBrush(out Brush? brush, out string error)
    {
        brush = null;
        error = string.Empty;
        if (Kind == "Solid")
        {
            if (Stops.Count == 0) { error = "Add at least one color."; return false; }
            var solid = _original is SolidColorBrush original ? original.CloneCurrentValue() : new SolidColorBrush();
            solid.Color = Stops[0].Color;
            brush = solid;
        }
        else if (IsGradient)
        {
            var stops = new GradientStopCollection();
            foreach (var stop in Stops)
            {
                if (!double.TryParse(stop.Offset, NumberStyles.Float, CultureInfo.CurrentCulture, out var offset) || !double.IsFinite(offset))
                {
                    error = "Enter a finite number for every gradient stop offset.";
                    return false;
                }
                stops.Add(new GradientStop(stop.Color, offset));
            }
            if (CoordinateMode is not ("Relative (%)" or "Absolute (DIP)"))
            {
                error = "Select a gradient coordinate mode.";
                return false;
            }
            var relative = CoordinateMode == "Relative (%)";
            bool Parse(string text, double? original, out double result)
            {
                if (original is double previous && _original is GradientBrush existing &&
                    (existing.MappingMode == BrushMappingMode.RelativeToBoundingBox) == relative &&
                    text == (previous * (relative ? 100d : 1d)).ToString("R", CultureInfo.CurrentCulture))
                {
                    result = previous;
                    return double.IsFinite(result);
                }
                if (!double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out result) || !double.IsFinite(result)) return false;
                if (relative) result /= 100d;
                return double.IsFinite(result);
            }
            GradientBrush gradient;
            if (Kind == "Linear")
            {
                if (DirectionError.Length != 0) { error = DirectionError; return false; }
                var previous = _original as LinearGradientBrush;
                if (!Parse(StartX, previous?.StartPoint.X, out var startX) || !Parse(StartY, previous?.StartPoint.Y, out var startY) ||
                    !Parse(EndX, previous?.EndPoint.X, out var endX) || !Parse(EndY, previous?.EndPoint.Y, out var endY))
                {
                    error = "Enter finite numbers for the gradient start and end positions.";
                    return false;
                }
                var linear = _original is LinearGradientBrush original ? original.CloneCurrentValue() : new LinearGradientBrush();
                linear.StartPoint = new Point(startX, startY);
                linear.EndPoint = new Point(endX, endY);
                gradient = linear;
            }
            else
            {
                var previous = _original as RadialGradientBrush;
                if (!Parse(CenterX, previous?.Center.X, out var centerX) || !Parse(CenterY, previous?.Center.Y, out var centerY) ||
                    !Parse(OriginX, previous?.GradientOrigin.X, out var originX) || !Parse(OriginY, previous?.GradientOrigin.Y, out var originY) ||
                    !Parse(RadiusX, previous?.RadiusX, out var radiusX) || !Parse(RadiusY, previous?.RadiusY, out var radiusY) || radiusX < 0 || radiusY < 0)
                {
                    error = "Enter finite radial center and origin coordinates and nonnegative finite radii.";
                    return false;
                }
                var radial = _original is RadialGradientBrush original ? original.CloneCurrentValue() : new RadialGradientBrush();
                radial.Center = new Point(centerX, centerY);
                radial.GradientOrigin = new Point(originX, originY);
                radial.RadiusX = radiusX; radial.RadiusY = radiusY;
                gradient = radial;
            }
            gradient.MappingMode = CoordinateMode == "Relative (%)" ? BrushMappingMode.RelativeToBoundingBox : BrushMappingMode.Absolute;
            gradient.GradientStops = stops;
            brush = gradient;
        }
        else { error = "Select a supported brush kind."; return false; }
        brush.Freeze();
        return true;
    }
}

/// <summary>An editable gradient stop.</summary>
public partial class BrushStopViewModel : ObservableObject
{
    /// <summary>The stop color.</summary>
    [ObservableProperty]
    private Color _color;
    /// <summary>The stop offset as text in the current culture.</summary>
    [ObservableProperty]
    private string _offset = "0";
}
