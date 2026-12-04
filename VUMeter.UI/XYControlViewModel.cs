using CommunityToolkit.Mvvm.Input;
using Controls.UI;
using FlexibleHMI.Interfaces;
using VariabeleManager.Interfaces;
using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Windows.Threading;

namespace VUMeter.UI;

internal sealed partial class XYControlViewModel : BaseControlViewModel, IPlotSizeSettings
{
    private const double FallbackWidth = 450;
    private const double FallbackHeight = 300;
    private readonly IVariableHandler _variables;
    private readonly Dispatcher _dispatcher;
    private bool _detached = true;
    private int _subscriptionVersion;
    private double _minimumX = -100;
    private double _maximumX = 100;
    private double _minimumY = -100;
    private double _maximumY = 100;
    private bool _showLegend;
    private string _showLegendProperty = "";
    /// <summary>
    /// Initializes a new instance of XYControlViewModel.
    /// </summary>
    public XYControlViewModel(IVariableHandler variables) : base(variables ?? throw new ArgumentNullException(nameof(variables)), true)
    {
        _variables = variables;
        _dispatcher = Dispatcher.CurrentDispatcher;
        Title = "XY Control";
        SubTitle = "";
        Name = "XY Control";
        Description = "Plot colored points from numeric properties.";
        Image = XYControlCreator.Icon();
        Bindings[nameof(Width)].PropertyChanged += (_, _) => NotifySizeChanged();
        Bindings[nameof(Height)].PropertyChanged += (_, _) => NotifySizeChanged();
        RefreshPropertyNames();
        Points.Add(new XYPointViewModel(OnPointChanged));
    }
    /// <summary>
    /// Occurs when point positions or plot settings change and the plot should redraw.
    /// </summary>
    public event EventHandler<EventArgs>? PlotChanged;
    /// <summary>
    /// Gets the available numeric variable names for point coordinates.
    /// </summary>
    public ObservableCollection<string> NumericPropertyNames { get; } = [];
    /// <summary>
    /// Gets the available Boolean variable names used for conditional visibility settings.
    /// </summary>
    public ObservableCollection<string> BooleanPropertyNames { get; } = [];
    /// <summary>
    /// Gets the available color variable names for point bindings.
    /// </summary>
    public ObservableCollection<string> ColorPropertyNames { get; } = [];
    /// <summary>
    /// Gets the editable XY points.
    /// </summary>
    public ObservableCollection<XYPointViewModel> Points { get; } = [];
    public override IEnumerable<VariabeleReference> GetPropertyReferences() => VariabeleReference.WithRoots(
        GetBindingReferences()
            .Concat(VariabeleReference.From((ShowLegendProperty, "Legend visibility")))
            .Concat(Points.SelectMany((point, index) => VariabeleReference.From(
                (point.XProperty, $"Point {index + 1} X"), (point.YProperty, $"Point {index + 1} Y"),
                (point.ColorProperty, $"Point {index + 1} color"), (point.SizeProperty, $"Point {index + 1} size"),
                (point.TrailProperty, $"Point {index + 1} trail"), (point.TrailLengthProperty, $"Point {index + 1} trail length")))),
        name => VariabeleBinding.GetRootName(_variables, name));
    /// <summary>
    /// Gets the supported colors offered for XY points.
    /// </summary>
    public IReadOnlyList<string> PointColors => XYPointViewModel.Colors;
    /// <summary>Gets the width used for rendering, falling back to a default when the base width is not a valid size.</summary>
    public double EffectiveWidth => ResolveSize(nameof(Width), FallbackWidth);
    /// <summary>Gets the height used for rendering, falling back to a default when the base height is not a valid size.</summary>
    public double EffectiveHeight => ResolveSize(nameof(Height), FallbackHeight);
    /// <summary>Gets whether the plot can be resized by dragging.</summary>
    public bool CanResize => Bindings[nameof(Width)].PropertyName.Length == 0 && Bindings[nameof(Height)].PropertyName.Length == 0;
    private static bool ValidPlotSize(double value) => double.IsFinite(value) && value >= 1 && value <= 10000;
    private double ResolveSize(string name, double fallback) => Bindings[name].Effective is double size && ValidPlotSize(size) ? size : fallback;
    double IPlotSizeSettings.PlotWidth => EffectiveWidth;
    double IPlotSizeSettings.PlotHeight => EffectiveHeight;
    bool IPlotSizeSettings.KeepAspectRatio => Bindings[nameof(KeepAspectRatio)].Effective is true;
    void IPlotSizeSettings.SetPlotSize(double width, double height)
    {
        if (!ValidPlotSize(width) || !ValidPlotSize(height))
            throw new ArgumentOutOfRangeException(nameof(width), "Plot size must be between 1 and 10000 device-independent pixels.");
        SetSizeDirect(width, height);
    }
    private void NotifySizeChanged()
    {
        OnPropertyChanged(nameof(EffectiveWidth));
        OnPropertyChanged(nameof(EffectiveHeight));
        OnPropertyChanged(nameof(CanResize));
    }
    /// <summary>
    /// Gets or sets the manual legend visibility used when no visibility variable is selected.
    /// </summary>
    public bool ShowLegend { get => _showLegend; set { if (SetProperty(ref _showLegend, value)) { NotifyLegendChanged(); RaiseDocumentDataChanged(); } } }
    /// <summary>
    /// Gets or sets the optional Boolean variable name that controls legend visibility.
    /// </summary>
    public string ShowLegendProperty { get => _showLegendProperty; set { if (SetProperty(ref _showLegendProperty, value ?? "")) { NotifyLegendChanged(); RaiseDocumentDataChanged(); } } }
    /// <summary>
    /// Gets whether the legend is visible after applying the optional variable binding.
    /// </summary>
    public bool EffectiveShowLegend => LegendVisibility.Evaluate(_variables, ShowLegendProperty, ShowLegend).Visible;
    /// <summary>
    /// Gets the status message for the optional legend visibility binding.
    /// </summary>
    public string LegendStatus => LegendVisibility.Evaluate(_variables, ShowLegendProperty, ShowLegend).Status;
    private void NotifyLegendChanged()
    {
        OnPropertyChanged(nameof(EffectiveShowLegend));
        OnPropertyChanged(nameof(LegendStatus));
    }
    /// <summary>
    /// Gets or sets the minimum X coordinate shown by the plot.
    /// </summary>
    public double MinimumX { get => _minimumX; set => SetBound(ref _minimumX, value, nameof(MinimumX)); }
    /// <summary>
    /// Gets or sets the maximum X coordinate shown by the plot.
    /// </summary>
    public double MaximumX { get => _maximumX; set => SetBound(ref _maximumX, value, nameof(MaximumX)); }
    /// <summary>
    /// Gets or sets the minimum Y coordinate shown by the plot.
    /// </summary>
    public double MinimumY { get => _minimumY; set => SetBound(ref _minimumY, value, nameof(MinimumY)); }
    /// <summary>
    /// Gets or sets the maximum Y coordinate shown by the plot.
    /// </summary>
    public double MaximumY { get => _maximumY; set => SetBound(ref _maximumY, value, nameof(MaximumY)); }
    /// <summary>
    /// Gets whether both plot axes have finite, increasing bounds.
    /// </summary>
    public bool HasValidBounds => MinimumX < MaximumX && MinimumY < MaximumY &&
        double.IsFinite(MaximumX - MinimumX) && double.IsFinite(MaximumY - MinimumY);
    /// <summary>
    /// Gets an explanation when the configured plot bounds are invalid.
    /// </summary>
    public string BoundsStatus => HasValidBounds ? "" : "Each axis minimum must be less than its maximum and the range must be finite.";
    /// <summary>
    /// Gets the kind.
    /// </summary>
    public override string Kind => XYControlCreator.KindName;
    /// <summary>
    /// Gets the max children.
    /// </summary>
    public override int MaxChildren => 0;
    /// <summary>
    /// Gets the child rule.
    /// </summary>
    public override string ChildRule => "No Children here";
    /// <summary>
    /// Gets the can accept children.
    /// </summary>
    public override bool CanAcceptChildren => false;

    [RelayCommand]
    private void AddPoint()
    {
        var point = new XYPointViewModel(OnPointChanged) { Color = XYPointViewModel.Colors[Points.Count % XYPointViewModel.Colors.Count] };
        Points.Add(point);
        RaiseDocumentDataChanged();
        PlotChanged?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void RemovePoint(XYPointViewModel? point)
    {
        if (point is not null && Points.Remove(point))
        {
            RaiseDocumentDataChanged();
            PlotChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    [RelayCommand]
    private void ClearTrails()
    {
        foreach (var point in Points)
        {
            point.ResetPosition();
            UpdatePoint(point);
        }
        PlotChanged?.Invoke(this, EventArgs.Empty);
    }
    /// <inheritdoc/>
    public override TreeItemNode Copy()
    {
        var copy = new XYControlViewModel(_variables);
        Copy(copy);
        copy.LoadDocumentData(SaveDocumentData());
        return copy;
    }
    /// <summary>
    /// Saves document data.
    /// </summary>
    public override JsonElement SaveDocumentData() => JsonSerializer.SerializeToElement(new Settings(base.SaveDocumentData(),
        MinimumX, MaximumX, MinimumY, MaximumY,
        Points.Select(point => new PointSettings(point.XProperty, point.YProperty, point.Color, point.Size, point.ShowTrail,
            point.TrailLength, point.ColorProperty, point.SizeProperty, point.TrailProperty, point.TrailLengthProperty)).ToList(), ShowLegend, ShowLegendProperty));
    /// <summary>
    /// Loads document data.
    /// </summary>
    public override void LoadDocumentData(JsonElement data)
    {
        var settings = data.Deserialize<Settings>() ?? throw new InvalidDataException("Invalid XY control settings.");
        if (settings.Base.ValueKind != JsonValueKind.Object) throw new InvalidDataException("Missing base control settings.");
        if (!double.IsFinite(settings.MinimumX) || !double.IsFinite(settings.MaximumX) ||
            !double.IsFinite(settings.MinimumY) || !double.IsFinite(settings.MaximumY) ||
            settings.ShowLegendProperty is null || settings.Points is null || settings.Points.Any(point => point is null || point.XProperty is null || point.YProperty is null ||
                !XYPointViewModel.Colors.Contains(point.Color, StringComparer.Ordinal) || !double.IsFinite(point.Size) || point.Size is < 1 or > 100 ||
                point.TrailLength is < 1 or > XYPointViewModel.MaximumTrailPoints || point.ColorProperty is null || point.SizeProperty is null ||
                point.TrailProperty is null || point.TrailLengthProperty is null))
        {
            throw new InvalidDataException("Invalid XY control bounds or point settings.");
        }

        base.LoadDocumentData(settings.Base);
        NotifySizeChanged();
        ShowLegend = settings.ShowLegend;
        ShowLegendProperty = settings.ShowLegendProperty;
        MinimumX = settings.MinimumX;
        MaximumX = settings.MaximumX;
        MinimumY = settings.MinimumY;
        MaximumY = settings.MaximumY;
        Points.Clear();
        foreach (var saved in settings.Points)
        {
            var point = new XYPointViewModel(OnPointChanged)
            {
                XProperty = saved.XProperty,
                YProperty = saved.YProperty,
                Color = saved.Color,
                Size = saved.Size,
                ShowTrail = saved.ShowTrail,
                TrailLength = saved.TrailLength,
                ColorProperty = saved.ColorProperty,
                SizeProperty = saved.SizeProperty,
                TrailProperty = saved.TrailProperty,
                TrailLengthProperty = saved.TrailLengthProperty
            };
            Points.Add(point);
            UpdateAppearance(point);
            UpdatePoint(point);
        }
        PlotChanged?.Invoke(this, EventArgs.Empty);
    }
    /// <summary>
    /// Handles the document item detached notification.
    /// </summary>
    public override void OnDocumentItemDetached()
    {
        base.OnDocumentItemDetached();
        _detached = true;
        Interlocked.Increment(ref _subscriptionVersion);
        _variables.VariableChanged -= OnVariableChanged;
    }
    /// <summary>
    /// Handles the document item reattached notification.
    /// </summary>
    public override void OnDocumentItemReattached()
    {
        base.OnDocumentItemReattached();
        if (_detached)
        {
            _detached = false;
            Interlocked.Increment(ref _subscriptionVersion);
            _variables.VariableChanged += OnVariableChanged;
            RefreshPropertyNames();
            NotifyLegendChanged();
            NotifySizeChanged();
            foreach (var point in Points)
            {
                UpdateAppearance(point);
                UpdatePoint(point);
            }
            PlotChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void SetBound(ref double field, double value, string name)
    {
        if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(name, "Axis limits must be finite.");
        if (SetProperty(ref field, value, name))
        {
            OnPropertyChanged(nameof(HasValidBounds));
            OnPropertyChanged(nameof(BoundsStatus));
            RaiseDocumentDataChanged();
            PlotChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnPointChanged(XYPointViewModel point, bool reset)
    {
        UpdateAppearance(point);
        if (reset)
        {
            point.ResetPosition();
            UpdatePoint(point);
        }
        RaiseDocumentDataChanged();
        PlotChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnVariableChanged(object? sender, VariableChanged change)
    {
        var version = Volatile.Read(ref _subscriptionVersion);
        void Apply()
        {
            if (_detached || version != Volatile.Read(ref _subscriptionVersion)) return;
            if (change.OldValue is null || change.NewValue is null || change.OldValue.GetType() != change.NewValue.GetType() || change.OldValue is StructValue || change.NewValue is StructValue)
                RefreshPropertyNames();
            if (VariabeleBinding.IsAffected(ShowLegendProperty, change.Name)) NotifyLegendChanged();
            foreach (var point in Points)
            {
                if (VariabeleBinding.IsAffected(point.ColorProperty, change.Name) ||
                    VariabeleBinding.IsAffected(point.SizeProperty, change.Name) ||
                    VariabeleBinding.IsAffected(point.TrailProperty, change.Name) ||
                    VariabeleBinding.IsAffected(point.TrailLengthProperty, change.Name))
                    UpdateAppearance(point, change);
                var xChanged = VariabeleBinding.IsAffected(point.XProperty, change.Name);
                var yChanged = VariabeleBinding.IsAffected(point.YProperty, change.Name);
                if (xChanged || yChanged)
                {
                    var previous = point.Position;
                    var x = xChanged ? ReadChangedNumber(point.XProperty, change) : previous?.X ?? ReadNumber(point.XProperty);
                    var y = yChanged ? ReadChangedNumber(point.YProperty, change) : previous?.Y ?? ReadNumber(point.YProperty);
                    point.UpdatePosition(x, y);
                }
            }
            PlotChanged?.Invoke(this, EventArgs.Empty);
        }

        if (_dispatcher.CheckAccess()) Apply();
        else _dispatcher.BeginInvoke(new Action(Apply));
    }

    private void RefreshPropertyNames()
    {
        RefreshNames(NumericPropertyNames, VariabeleBinding.GetNames<double>(_variables).Concat(VariabeleBinding.GetNames<int>(_variables)));
        RefreshNames(BooleanPropertyNames, VariabeleBinding.GetNames<bool>(_variables));
        RefreshNames(ColorPropertyNames, VariabeleBinding.GetNames<System.Drawing.Color>(_variables));
    }

    private static void RefreshNames(ObservableCollection<string> target, IEnumerable<string> values)
    {
        var names = values.Distinct(StringComparer.Ordinal).OrderBy(name => name, StringComparer.Ordinal).ToArray();
        for (var index = target.Count - 1; index >= 0; index--)
            if (!names.Contains(target[index], StringComparer.Ordinal)) target.RemoveAt(index);
        foreach (var name in names)
            if (!target.Contains(name, StringComparer.Ordinal)) target.Add(name);
    }

    private void UpdateAppearance(XYPointViewModel point, VariableChanged? change = null)
    {
        object? Read(string name)
        {
            if (change is not null && string.Equals(name, change.Name, StringComparison.Ordinal)) return change.NewValue;
            if (VariabeleBinding.TryGet<System.Drawing.Color>(_variables, name, out var color)) return color;
            if (VariabeleBinding.TryGet<bool>(_variables, name, out var boolean)) return boolean;
            if (VariabeleBinding.TryGet<double>(_variables, name, out var number)) return number;
            if (VariabeleBinding.TryGet<int>(_variables, name, out var integer)) return integer;
            return null;
        }

        var errors = new List<string>();
        System.Drawing.Color? color = null;
        if (string.IsNullOrWhiteSpace(point.ColorProperty))
        {
            if (ColorValue.TryParse(point.Color, out var parsed)) color = parsed;
        }
        else if (Read(point.ColorProperty) is System.Drawing.Color boundColor) color = boundColor;
        else errors.Add($"Color property '{point.ColorProperty}' must be an available Color.");

        double? size = string.IsNullOrWhiteSpace(point.SizeProperty) ? point.Size : ToNumber(Read(point.SizeProperty));
        if (size is null or < 1 or > 100)
        {
            errors.Add($"Size property '{point.SizeProperty}' must be numeric and between 1 and 100.");
            size = null;
        }

        bool? trail = string.IsNullOrWhiteSpace(point.TrailProperty) ? point.ShowTrail : Read(point.TrailProperty) as bool?;
        if (trail is null) errors.Add($"Trail property '{point.TrailProperty}' must be an available Boolean.");

        var lengthValue = string.IsNullOrWhiteSpace(point.TrailLengthProperty) ? point.TrailLength : ToNumber(Read(point.TrailLengthProperty));
        int? length = null;
        if (lengthValue is >= 1 and <= XYPointViewModel.MaximumTrailPoints && lengthValue == Math.Truncate(lengthValue.Value))
            length = (int)lengthValue.Value;
        else errors.Add($"Trail length property '{point.TrailLengthProperty}' must be an integer from 1 to {XYPointViewModel.MaximumTrailPoints}.");
        point.UpdateAppearance(color, size, trail, length, string.Join(" ", errors));
    }

    private void UpdatePoint(XYPointViewModel point) => point.UpdatePosition(ReadNumber(point.XProperty), ReadNumber(point.YProperty));

    private double? ReadChangedNumber(string name, VariableChanged change)
    {
        if (name == change.Name) return ToNumber(change.NewValue);
        if (change.NewValue is StructValue structure && VariabeleBinding.GetRootName(_variables, name) == change.Name &&
            VariabeleBinding.TryResolveField(structure, name[(change.Name.Length + 1)..], out var field))
            return ToNumber(field);
        return ReadNumber(name);
    }

    private double? ReadNumber(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        if (VariabeleBinding.TryGet<double>(_variables, name, out var number) && double.IsFinite(number)) return number;
        if (VariabeleBinding.TryGet<int>(_variables, name, out var integer)) return integer;
        return null;
    }

    private static double? ToNumber(object? value) => value switch
    {
        double number when double.IsFinite(number) => number,
        int integer => integer,
        _ => null
    };

    private sealed record Settings(JsonElement Base, double MinimumX, double MaximumX, double MinimumY, double MaximumY, List<PointSettings>? Points, bool ShowLegend = false, string ShowLegendProperty = "");
    private sealed record PointSettings(string XProperty, string YProperty, string Color, double Size, bool ShowTrail,
        int TrailLength = 200, string ColorProperty = "", string SizeProperty = "", string TrailProperty = "", string TrailLengthProperty = "");
}
