using CommunityToolkit.Mvvm.Input;
using FlexibleHMI.Interfaces;
using VariabeleManager.Interfaces;
using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Threading;

namespace VUMeter.UI;

internal sealed partial class LedBarViewModel : TreeItemNode, ITreeItemDocumentData, IDocumentDataChangeNotifier, IDocumentItemDetached, IVariabeleUsageProvider, IPlotSizeSettings
{
    private readonly IVariableHandler _variables;
    private readonly Dispatcher _dispatcher;
    private bool _detached = true;
    private int _version;
    private readonly Dictionary<int, string> _columnProperties = new();
    private readonly Dictionary<int, LedBarColumnExtras> _columnExtras = new();
    private readonly Dictionary<int, int> _levels = new();
    private int _selectedColumn = 1;
    private int _legacyColumnCount;
    private string _legacyPropertyName = "";
    private int _visibleRows;
    private double _fadeMilliseconds = 200;
    private int _displayRevision;
    private int _segmentCount = 10;
    private double _minimum;
    private double _maximum = 100;
    private int _litSegments;
    private string _status = "Select a numeric property.";
    private int _columnCount = 1;
    private const int MaximumColumns = 15;
    private double _plotWidth = 180;
    private double _plotHeight = 300;
    private bool _keepAspectRatio = true;
    private string _aspectProperty = "";
    private bool _showLegend;
    private string _showLegendProperty = "";
    private IReadOnlyList<string> _legendEntries = [];
    private bool _useGradient;
    private LedBarHeightUnit _heightUnit;
    private GradientStopCollection _colorStops = new();

    public LedBarViewModel(IVariableHandler variables)
    {
        _variables = variables ?? throw new ArgumentNullException(nameof(variables));
        _dispatcher = Dispatcher.CurrentDispatcher;
        InitializePlacement();
        Columns = new(this);
        WidthSource = new(_variables, () => PlotWidth, value => PlotWidth = value, ValidPlotSize, "a size between 1 and 10000", SourceChanged);
        HeightSource = new(_variables, () => PlotHeight, value => PlotHeight = value, ValidPlotSize, "a size between 1 and 10000", SourceChanged);
        SegmentSource = new(_variables, () => SegmentCount, value => SegmentCount = (int)value, value => ValidWhole(value, 1), "a whole number from 1 to 2147483647", SourceChanged);
        RowsSource = new(_variables, () => VisibleRows, value => VisibleRows = (int)value, value => ValidWhole(value, 0), "a whole number from 0 to 2147483647", SourceChanged);
        FadeSource = new(_variables, () => FadeMilliseconds, value => FadeMilliseconds = value, value => double.IsFinite(value) && value >= 0, "a non-negative finite duration", SourceChanged);
        MinimumSource = new(_variables, () => Minimum, value => Minimum = value, double.IsFinite, "a finite number", SourceChanged);
        MaximumSource = new(_variables, () => Maximum, value => Maximum = value, double.IsFinite, "a finite number", SourceChanged);
        BorderColor = new(_variables, "#202020", BorderChanged);
        BorderWidth = new(_variables, 6, BorderChanged);
        ForegroundColor = new(_variables, "LimeGreen", SettingsChanged);
        BackgroundColor = new(_variables, "DarkGreen", SettingsChanged);
        Title = new(_variables, 16, BorderChanged);
        Subtitle = new(_variables, 12, BorderChanged);
        Name = "LED Bar VU Meter";
        Description = "Display a numeric property as an LED bar.";
        Image = TreeItemOption.CreateDiamondImage(Colors.LimeGreen);
        AddColorStopCommand = new RelayCommand(AddColorStop, () => HeightUnit != LedBarHeightUnit.PropertyValue || HasValidRange);
        RemoveColorStopCommand = new RelayCommand<LedBarColorStop>(RemoveColorStop);
        AddChannelCommand = new RelayCommand(() => ColumnCount++, () => ColumnCount < MaximumColumns);
        RemoveChannelCommand = new RelayCommand<LedBarColumn>(column => { if (column is not null) RemoveChannel(column.Number); }, _ => ColumnCount > 1);
        RefreshColors();
        RefreshNames();
    }

    public event EventHandler? DocumentDataChanged;
    public IVariableHandler Variables => _variables;
    public LedBarNumberSource WidthSource { get; }
    public LedBarNumberSource HeightSource { get; }
    public LedBarNumberSource SegmentSource { get; }
    public LedBarNumberSource RowsSource { get; }
    public LedBarNumberSource FadeSource { get; }
    public LedBarNumberSource MinimumSource { get; }
    public LedBarNumberSource MaximumSource { get; }
    private IEnumerable<LedBarNumberSource> NumberSources => [WidthSource, HeightSource, SegmentSource, RowsSource, FadeSource, MinimumSource, MaximumSource];
    private static bool ValidWhole(double value, int minimum) => double.IsFinite(value) && value >= minimum && value <= int.MaxValue && Math.Truncate(value) == value;
    public string AspectProperty { get => _aspectProperty; set { if (SetProperty(ref _aspectProperty, value?.Trim() ?? "")) { NotifyAspect(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public bool EffectiveAspectRatio => AspectProperty.Length == 0 ? KeepAspectRatio : VariabeleBinding.TryGet<bool>(_variables, AspectProperty, out var value) && value;
    public string AspectStatus => AspectProperty.Length != 0 && !VariabeleBinding.TryGet<bool>(_variables, AspectProperty, out _) ? $"Property '{AspectProperty}' must be an available Boolean; aspect ratio is unlocked." : "";
    public bool CanResize => WidthSource.PropertyName.Length == 0 && HeightSource.PropertyName.Length == 0;
    private void NotifyAspect() { OnPropertyChanged(nameof(EffectiveAspectRatio)); OnPropertyChanged(nameof(AspectStatus)); }
    private void SourceChanged() { OnPropertyChanged(nameof(CanResize)); SettingsChanged(); }
    private void RefreshNumericSources() { foreach (var source in NumberSources) source.NotifyResolved(); OnPropertyChanged(nameof(CanResize)); NotifyAspect(); }
    public MeterColorSource BorderColor { get; }
    public BorderWidthSource BorderWidth { get; }
    public MeterColorSource ForegroundColor { get; }
    public MeterColorSource BackgroundColor { get; }
    public LedBarCaptionSource Title { get; }
    public LedBarCaptionSource Subtitle { get; }
    public bool ShowLegend { get => _showLegend; set { if (SetProperty(ref _showLegend, value)) { NotifyLegend(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public string ShowLegendProperty { get => _showLegendProperty; set { if (SetProperty(ref _showLegendProperty, value?.Trim() ?? "")) { NotifyLegend(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public bool EffectiveShowLegend => LegendVisibility.Evaluate(_variables, ShowLegendProperty, ShowLegend).Visible;
    public string LegendStatus => LegendVisibility.Evaluate(_variables, ShowLegendProperty, ShowLegend).Status;
    public IReadOnlyList<string> LegendEntries { get => _legendEntries; private set => SetProperty(ref _legendEntries, value); }
    private void NotifyLegend() { OnPropertyChanged(nameof(EffectiveShowLegend)); OnPropertyChanged(nameof(LegendStatus)); }
    private void BorderChanged() => DocumentDataChanged?.Invoke(this, EventArgs.Empty);
    public ObservableCollection<string> NumericPropertyNames { get; } = [];
    public LedBarColumns Columns { get; }
    public ObservableCollection<LedBarColorStop> ColorStops { get; } = [];
    public IReadOnlyList<LedBarHeightUnit> HeightUnits { get; } = Enum.GetValues<LedBarHeightUnit>();
    public IRelayCommand AddColorStopCommand { get; }
    public IRelayCommand<LedBarColorStop> RemoveColorStopCommand { get; }
    public IRelayCommand AddChannelCommand { get; }
    public IRelayCommand<LedBarColumn> RemoveChannelCommand { get; }

    private void RemoveChannel(int number)
    {
        if (ColumnCount <= 1 || number < 1 || number > ColumnCount) return;
        // Make legacy shared assignments explicit so the remaining channels keep their properties after shifting.
        for (var column = 1; column <= ColumnCount; column++)
        {
            var name = GetColumnProperty(column);
            if (name.Length > 0) _columnProperties[column] = name;
        }
        _legacyColumnCount = 0; _legacyPropertyName = "";
        static Dictionary<int, T> Shift<T>(Dictionary<int, T> source, int removed) =>
            source.Where(entry => entry.Key != removed).ToDictionary(entry => entry.Key > removed ? entry.Key - 1 : entry.Key, entry => entry.Value);
        var properties = Shift(_columnProperties, number); _columnProperties.Clear();
        foreach (var entry in properties) _columnProperties[entry.Key] = entry.Value;
        var extras = Shift(_columnExtras, number); _columnExtras.Clear();
        foreach (var entry in extras) _columnExtras[entry.Key] = entry.Value;
        ColumnCount--;
        OnPropertyChanged(nameof(PropertyName));
    }
    public override string Kind => LedBarCreator.KindName;
    public override int MaxChildren => 0;
    public override string ChildRule => "No Children here";
    public override bool CanAcceptChildren => false;

    public int SelectedColumn
    {
        get => _selectedColumn;
        set
        {
            if (value < 1 || value > ColumnCount) throw new ArgumentOutOfRangeException(nameof(value), "Select an existing channel.");
            if (SetProperty(ref _selectedColumn, value))
            {
                OnPropertyChanged(nameof(PropertyName));
                UpdateValue();
            }
        }
    }

    public string PropertyName
    {
        get => GetColumnProperty(SelectedColumn);
        set => SetColumnProperty(SelectedColumn, value);
    }

    internal string GetColumnProperty(int column) => _columnProperties.TryGetValue(column, out var value)
        ? value : column <= _legacyColumnCount ? _legacyPropertyName : "";

    internal void SetColumnProperty(int column, string? value)
    {
        if (column < 1 || column > ColumnCount) throw new ArgumentOutOfRangeException(nameof(column));
        value = value?.Trim() ?? "";
        if (value == GetColumnProperty(column)) return;
        _columnProperties[column] = value;
        if (column == SelectedColumn) OnPropertyChanged(nameof(PropertyName));
        Columns.Refresh(column);
        SettingsChanged();
    }

    internal string GetColumnStatus(int column) => ResolveValue(column).Status;

    internal LedBarColumnExtras GetColumnExtras(int column)
    {
        if (column < 1 || column > MaximumColumns) throw new ArgumentOutOfRangeException(nameof(column));
        if (!_columnExtras.TryGetValue(column, out var extras)) _columnExtras[column] = extras = new LedBarColumnExtras(_variables, ExtrasChanged);
        return extras;
    }
    private bool _loadingExtras;
    private void ExtrasChanged() { if (!_loadingExtras) SettingsChanged(); }
    internal LedBarColumnExtras? PeekColumnExtras(int column) => _columnExtras.GetValueOrDefault(column);
    private double ColumnAmplitude(int column) => PeekColumnExtras(column)?.EffectiveAmplitude ?? 1;
    private double ColumnOffset(int column) => PeekColumnExtras(column)?.EffectiveOffset ?? 0;

    public IEnumerable<VariabeleReference> GetPropertyReferences() => VariabeleReference.WithRoots(
        Enumerable.Range(1, Math.Max(ColumnCount, _legacyColumnCount)).Union(_columnProperties.Keys).Order()
            .SelectMany(column => VariabeleReference.From((GetColumnProperty(column), $"Channel {column}")))
            .Concat(_columnExtras.OrderBy(entry => entry.Key).SelectMany(entry => VariabeleReference.From(entry.Value.References.Select(r => ((string?)r.Property, $"Channel {entry.Key} {r.Label}")).ToArray())))
            .Concat(VariabeleReference.From((BorderColor.PropertyName, "Border color"), (BorderWidth.PropertyName, "Border width"),
                (Title.PropertyName, "Title"), (Title.FontProperty, "Title font"), (Title.SizeProperty, "Title font size"), (Title.Color.PropertyName, "Title color"),
                (Subtitle.PropertyName, "Subtitle"), (Subtitle.FontProperty, "Subtitle font"), (Subtitle.SizeProperty, "Subtitle font size"), (Subtitle.Color.PropertyName, "Subtitle color"), (TitlePlacement.PropertyName, "Title placement"), (SubtitlePlacement.PropertyName, "Subtitle placement"), (ShowLegendProperty, "Legend visibility"),
                (ForegroundColor.PropertyName, "Foreground color"), (BackgroundColor.PropertyName, "Background color"),
                (WidthSource.PropertyName, "Meter width"), (HeightSource.PropertyName, "Meter height"), (AspectProperty, "Meter aspect ratio"),
                (SegmentSource.PropertyName, "Bars per channel"), (RowsSource.PropertyName, "Lit rows"), (FadeSource.PropertyName, "Fade duration"),
                (MinimumSource.PropertyName, "Minimum"), (MaximumSource.PropertyName, "Maximum")))
            .Concat(ColorStops.SelectMany((stop, index) => VariabeleReference.From((stop.HeightProperty, $"Color stop {index + 1} height"), (stop.ColorProperty, $"Color stop {index + 1} color")))),
        name => VariabeleBinding.GetRootName(_variables, name));

    public int VisibleRows
    {
        get => _visibleRows;
        set
        {
            if (value < 0) throw new ArgumentOutOfRangeException(nameof(value), "The number of visible rows cannot be negative.");
            if (SetProperty(ref _visibleRows, value)) { RowsSource.NotifyText(); SettingsChanged(); }
        }
    }

    public double FadeMilliseconds
    {
        get => _fadeMilliseconds;
        set
        {
            if (!double.IsFinite(value) || value < 0) throw new ArgumentOutOfRangeException(nameof(value), "Fade duration must be a non-negative finite number of milliseconds.");
            if (SetProperty(ref _fadeMilliseconds, value)) { FadeSource.NotifyText(); SettingsChanged(); }
        }
    }

    public int DisplayRevision { get => _displayRevision; private set => SetProperty(ref _displayRevision, value); }

    public int SegmentCount
    {
        get => _segmentCount;
        set
        {
            if (value < 1) throw new ArgumentOutOfRangeException(nameof(value), "The segment count must be at least 1.");
            if (SetProperty(ref _segmentCount, value)) { SegmentSource.NotifyText(); SettingsChanged(); }
        }
    }

    public double Minimum
    {
        get => _minimum;
        set
        {
            if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value), "The minimum must be finite.");
            if (SetProperty(ref _minimum, value)) { MinimumSource.NotifyText(); SettingsChanged(); }
        }
    }

    public double Maximum
    {
        get => _maximum;
        set
        {
            if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value), "The maximum must be finite.");
            if (SetProperty(ref _maximum, value)) { MaximumSource.NotifyText(); SettingsChanged(); }
        }
    }

    public int ColumnCount
    {
        get => _columnCount;
        set
        {
            if (value is < 1 or > MaximumColumns) throw new ArgumentOutOfRangeException(nameof(value), $"The channel count must be between 1 and {MaximumColumns}.");
            if (SetProperty(ref _columnCount, value))
            {
                if (SelectedColumn > value) SelectedColumn = value;
                Columns.Reset();
                AddChannelCommand.NotifyCanExecuteChanged(); RemoveChannelCommand.NotifyCanExecuteChanged();
                SettingsChanged();
            }
        }
    }

    public Color BaseColor { get => (Color)ColorConverter.ConvertFromString(ForegroundColor.Value)!; set => ForegroundColor.Value = value.ToString(); }
    public bool UseGradient { get => _useGradient; set { if (SetProperty(ref _useGradient, value)) SettingsChanged(); } }
    public GradientStopCollection DisplayColorStops { get => _colorStops; private set => SetProperty(ref _colorStops, value); }
    public LedBarHeightUnit HeightUnit
    {
        get => _heightUnit;
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            if (_heightUnit == value) return;
            if (!HasValidRange && (value == LedBarHeightUnit.PropertyValue || _heightUnit == LedBarHeightUnit.PropertyValue))
                throw new InvalidOperationException("Set a valid range before switching to or from property-value heights.");
            var heights = ColorStops.Select(stop => FromFraction(ToFraction(stop.Height, _heightUnit), value)).ToArray();
            for (var index = 0; index < heights.Length; index++) ColorStops[index].ConvertHeight(heights[index]);
            SetProperty(ref _heightUnit, value);
            SettingsChanged();
        }
    }

    public double PlotWidth
    {
        get => _plotWidth;
        set => SetPlotSize(value, CanResize && EffectiveAspectRatio ? _plotHeight * (value / _plotWidth) : _plotHeight);
    }
    public double PlotHeight
    {
        get => _plotHeight;
        set => SetPlotSize(CanResize && EffectiveAspectRatio ? _plotWidth * (value / _plotHeight) : _plotWidth, value);
    }
    public bool KeepAspectRatio
    {
        get => _keepAspectRatio;
        set { if (SetProperty(ref _keepAspectRatio, value)) { NotifyAspect(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } }
    }
    bool IPlotSizeSettings.KeepAspectRatio => EffectiveAspectRatio;
    private static bool ValidPlotSize(double value) => double.IsFinite(value) && value >= 1 && value <= 10000;
    void IPlotSizeSettings.SetPlotSize(double width, double height) => SetPlotSize(width, height);
    private void SetPlotSize(double width, double height)
    {
        if (!ValidPlotSize(width) || !ValidPlotSize(height))
            throw new ArgumentOutOfRangeException(nameof(width), "LED bar size must be between 1 and 10000 device-independent pixels.");
        var changed = SetProperty(ref _plotWidth, width, nameof(PlotWidth));
        changed |= SetProperty(ref _plotHeight, height, nameof(PlotHeight));
        if (changed) { WidthSource.NotifyText(); HeightSource.NotifyText(); WidthSource.NotifyResolved(); HeightSource.NotifyResolved(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); }
    }
    public int LitSegments { get => _litSegments; private set => SetProperty(ref _litSegments, value); }
    public string Status { get => _status; private set => SetProperty(ref _status, value); }
    private bool HasValidRange => MinimumSource.Effective < MaximumSource.Effective && double.IsFinite(MaximumSource.Effective - MinimumSource.Effective);
    public string RangeStatus => HasValidRange ? "" : "Minimum must be less than maximum and the range must be finite.";

    private double ToFraction(double height, LedBarHeightUnit unit) => unit switch
    {
        LedBarHeightUnit.Percentage => Math.Clamp(height / 100, 0, 1),
        LedBarHeightUnit.Segment => Math.Clamp(height / SegmentSource.Effective, 0, 1),
        LedBarHeightUnit.PropertyValue => HasValidRange ? (Math.Clamp(height, MinimumSource.Effective, MaximumSource.Effective) - MinimumSource.Effective) / (MaximumSource.Effective - MinimumSource.Effective) : 0,
        _ => throw new ArgumentOutOfRangeException(nameof(unit))
    };

    private double FromFraction(double fraction, LedBarHeightUnit unit) => unit switch
    {
        LedBarHeightUnit.Percentage => fraction * 100,
        LedBarHeightUnit.Segment => fraction * SegmentSource.Effective,
        LedBarHeightUnit.PropertyValue => MinimumSource.Effective + fraction * (MaximumSource.Effective - MinimumSource.Effective),
        _ => throw new ArgumentOutOfRangeException(nameof(unit))
    };

    private bool IsValidHeight(double value) => double.IsFinite(value) && HeightUnit switch
    {
        LedBarHeightUnit.Percentage => value is >= 0 and <= 100,
        LedBarHeightUnit.Segment => value >= 0 && value <= SegmentSource.Effective,
        LedBarHeightUnit.PropertyValue => HasValidRange && value >= MinimumSource.Effective && value <= MaximumSource.Effective,
        _ => false
    };

    private void AddColorStop()
    {
        if (HeightUnit == LedBarHeightUnit.PropertyValue && !HasValidRange)
            throw new InvalidOperationException("Set a valid range before adding a color stop.");
        ColorStops.Add(new LedBarColorStop(FromFraction(1, HeightUnit), Colors.Red, SettingsChanged, IsValidHeight, _variables));
        SettingsChanged();
    }

    private void RemoveColorStop(LedBarColorStop? stop)
    {
        if (stop is not null && ColorStops.Remove(stop)) SettingsChanged();
    }

    private void RefreshColors()
    {
        var stops = new GradientStopCollection { new GradientStop((Color)ColorConverter.ConvertFromString(ForegroundColor.Effective)!, 0) };
        foreach (var stop in ColorStops.OrderBy(stop => stop.EffectiveHeight))
            stops.Add(new GradientStop(stop.EffectiveColor, Math.Clamp(ToFraction(stop.EffectiveHeight, HeightUnit), 0, 1)));
        stops.Freeze();
        DisplayColorStops = stops;
    }

    private void SettingsChanged()
    {
        RefreshSettings();
        DocumentDataChanged?.Invoke(this, EventArgs.Empty);
    }

    private void RefreshSettings()
    {
        RefreshNumericSources();
        OnPropertyChanged(nameof(RangeStatus));
        UpdateValue();
        Columns.RefreshStatuses();
        foreach (var stop in ColorStops) stop.NotifyResolved();
        RefreshLegendEntries();
        RefreshLevels();
        RefreshColors();
        DisplayRevision = unchecked(DisplayRevision + 1);
        AddColorStopCommand.NotifyCanExecuteChanged();
    }

    internal int GetColumnLevel(int column) => _levels.TryGetValue(column, out var level) ? level : 0;

    private void RefreshLegendEntries()
    {
        var entries = new List<string>();
        var previous = 0;
        void AddLegacy(int first, int last)
        {
            last = Math.Min(last, Math.Min(ColumnCount, _legacyColumnCount));
            if (first > last || string.IsNullOrEmpty(_legacyPropertyName)) return;
            entries.Add(first == last ? $"Channel {first}: {_legacyPropertyName}" : $"Channels {first}-{last}: {_legacyPropertyName}");
        }
        var named = _columnExtras.Where(entry => entry.Value.EffectiveName.Length > 0).Select(entry => entry.Key);
        foreach (var column in _columnProperties.Keys.Union(named).Where(column => column <= ColumnCount).Order())
        {
            AddLegacy(previous + 1, column - 1);
            var name = GetColumnProperty(column);
            var caption = PeekColumnExtras(column)?.EffectiveName ?? "";
            var label = caption.Length > 0 ? $"Column {column} ({caption})" : $"Channel {column}";
            if (!string.IsNullOrEmpty(name)) entries.Add($"{label}: {name}");
            else if (caption.Length > 0) entries.Add(label);
            previous = column;
        }
        if (previous < ColumnCount) AddLegacy(previous + 1, ColumnCount);
        LegendEntries = entries;
    }

    private void RefreshLevels()
    {
        _levels.Clear();
        for (var column = 1; column <= ColumnCount; column++) _levels[column] = ResolveLevel(column);
    }

    private int ResolveLevel(int column)
    {
        if (!HasValidRange) return 0;
        var name = GetColumnProperty(column);
        if (string.IsNullOrEmpty(name)) return 0;
        double value;
        if (VariabeleBinding.TryGet<double>(_variables, name, out var number) && double.IsFinite(number)) value = number;
        else if (VariabeleBinding.TryGet<int>(_variables, name, out var integer)) value = integer;
        else return 0;
        value = value * ColumnAmplitude(column) + ColumnOffset(column);
        if (!double.IsFinite(value)) return 0;
        var min = MinimumSource.Effective; var max = MaximumSource.Effective;
        var fraction = (Math.Clamp(value, min, max) - min) / (max - min);
        return (int)Math.Floor(fraction * SegmentSource.Effective);
    }

    private void UpdateValue()
    {
        var result = ResolveValue(SelectedColumn);
        LitSegments = result.Level;
        Status = result.Status;
    }

    private (int Level, string Status) ResolveValue(int column)
    {
        var propertyName = GetColumnProperty(column);
        if (!HasValidRange) return (0, "Minimum must be less than maximum and the range must be finite.");
        if (string.IsNullOrEmpty(propertyName)) return (0, "Select a numeric property.");
        double value;
        if (VariabeleBinding.TryGet<double>(_variables, propertyName, out var number) && double.IsFinite(number)) value = number;
        else if (VariabeleBinding.TryGet<int>(_variables, propertyName, out var integer)) value = integer;
        else return (0, $"Property '{propertyName}' is unavailable or not a finite number.");
        value = value * ColumnAmplitude(column) + ColumnOffset(column);
        if (!double.IsFinite(value)) return (0, $"{propertyName}: the scaled value is not finite.");
        var min = MinimumSource.Effective; var max = MaximumSource.Effective;
        var fraction = (Math.Clamp(value, min, max) - min) / (max - min);
        var status = value < min || value > max ? $"{propertyName}: {value:0.##} (outside range; display clamped)." : $"{propertyName}: {value:0.##}";
        return ((int)Math.Floor(fraction * SegmentSource.Effective), status);
    }

    private bool RefreshNames()
    {
        var names = VariabeleBinding.GetNames<double>(_variables).Concat(VariabeleBinding.GetNames<int>(_variables))
            .Distinct(StringComparer.Ordinal).OrderBy(name => name, StringComparer.Ordinal).ToArray();
        var changed = false;
        for (var index = NumericPropertyNames.Count - 1; index >= 0; index--)
            if (!names.Contains(NumericPropertyNames[index], StringComparer.Ordinal)) { NumericPropertyNames.RemoveAt(index); changed = true; }
        foreach (var name in names)
            if (!NumericPropertyNames.Contains(name, StringComparer.Ordinal)) { NumericPropertyNames.Add(name); changed = true; }
        return changed;
    }

    private void OnVariableChanged(object? sender, VariableChanged change)
    {
        var version = Volatile.Read(ref _version);
        void Apply()
        {
            if (_detached || version != Volatile.Read(ref _version)) return;
            var namesChanged = (change.OldValue is null || change.NewValue is null || change.OldValue.GetType() != change.NewValue.GetType() || change.OldValue is StructValue || change.NewValue is StructValue) && RefreshNames();
            if (NumberSources.Any(source => VariabeleBinding.IsAffected(source.PropertyName, change.Name)) || VariabeleBinding.IsAffected(AspectProperty, change.Name)) RefreshSettings();
            if (VariabeleBinding.IsAffected(PropertyName, change.Name)) UpdateValue();
            if (VariabeleBinding.IsAffected(BorderColor.PropertyName, change.Name)) BorderColor.NotifyResolved();
            if (VariabeleBinding.IsAffected(BorderWidth.PropertyName, change.Name)) BorderWidth.NotifyResolved();
            var colorsChanged = false;
            if (VariabeleBinding.IsAffected(ForegroundColor.PropertyName, change.Name)) { ForegroundColor.NotifyResolved(); colorsChanged = true; }
            if (VariabeleBinding.IsAffected(BackgroundColor.PropertyName, change.Name)) BackgroundColor.NotifyResolved();
            foreach (var stop in ColorStops)
                if (VariabeleBinding.IsAffected(stop.HeightProperty, change.Name) || VariabeleBinding.IsAffected(stop.ColorProperty, change.Name)) { stop.NotifyResolved(); colorsChanged = true; }
            if (colorsChanged) RefreshColors();
            foreach (var caption in new[] { Title, Subtitle })
                if (VariabeleBinding.IsAffected(caption.PropertyName, change.Name) || VariabeleBinding.IsAffected(caption.FontProperty, change.Name) || VariabeleBinding.IsAffected(caption.SizeProperty, change.Name) || VariabeleBinding.IsAffected(caption.Color.PropertyName, change.Name)) caption.NotifyResolved();
            if (TitlePlacement.IsAffected(change.Name)) TitlePlacement.NotifyResolved();
            if (SubtitlePlacement.IsAffected(change.Name)) SubtitlePlacement.NotifyResolved();
            if (VariabeleBinding.IsAffected(ShowLegendProperty, change.Name)) NotifyLegend();
            Columns.RefreshStatuses(namesChanged);
            if (_columnExtras.Values.Any(extras => extras.IsNameAffected(change.Name))) RefreshLegendEntries();
            foreach (var column in _levels.Keys.Where(column => VariabeleBinding.IsAffected(GetColumnProperty(column), change.Name) || (PeekColumnExtras(column)?.IsValueAffected(change.Name) ?? false)).ToArray())
            {
                _levels[column] = ResolveLevel(column);
                if (column == SelectedColumn) UpdateValue();
                DisplayRevision = unchecked(DisplayRevision + 1);
            }
        }
        if (_dispatcher.CheckAccess()) Apply();
        else _dispatcher.BeginInvoke(new Action(Apply));
    }

    public void OnDocumentItemDetached()
    {
        if (_detached) return;
        _detached = true;
        Interlocked.Increment(ref _version);
        _variables.VariableChanged -= OnVariableChanged;
    }

    public void OnDocumentItemReattached()
    {
        if (!_detached) return;
        _detached = false;
        Interlocked.Increment(ref _version);
        _variables.VariableChanged += OnVariableChanged;
        var namesChanged = RefreshNames();
        RefreshSettings();
        BorderColor.NotifyResolved();
        BorderWidth.NotifyResolved();
        ForegroundColor.NotifyResolved(); BackgroundColor.NotifyResolved();
        foreach (var stop in ColorStops) stop.NotifyResolved();
        RefreshColors();
        Title.NotifyResolved(); Subtitle.NotifyResolved(); TitlePlacement.NotifyResolved(); SubtitlePlacement.NotifyResolved(); NotifyLegend(); RefreshLegendEntries();
        Columns.RefreshStatuses(namesChanged);
        DisplayRevision = unchecked(DisplayRevision + 1);
    }

    public override TreeItemNode Copy()
    {
        var copy = new LedBarViewModel(_variables);
        Copy(copy);
        copy.LoadDocumentData(SaveDocumentData());
        return copy;
    }

    public JsonElement SaveDocumentData() => JsonSerializer.SerializeToElement(new Settings(_legacyPropertyName, SegmentCount, Minimum, Maximum,
        ColumnCount, BaseColor.ToString(), UseGradient, HeightUnit, ColorStops.Select(stop => new StopSettings(stop.Height, stop.Color.ToString(), stop.HeightProperty, stop.ColorProperty)).ToList(),
        _columnProperties.Keys.Union(_columnExtras.Where(entry => !entry.Value.IsDefault).Select(entry => entry.Key)).Order().Select(column =>
        {
            var extras = PeekColumnExtras(column);
            return extras is null || extras.IsDefault
                ? new ColumnSettings(column, GetColumnProperty(column))
                : new ColumnSettings(column, GetColumnProperty(column), extras.Name, extras.NameProperty, extras.Offset, extras.OffsetProperty, extras.Amplitude, extras.AmplitudeProperty);
        }).ToList(), _legacyColumnCount, VisibleRows, FadeMilliseconds, PlotWidth, PlotHeight, KeepAspectRatio, BorderColor.Save(), BorderWidth.Save(), Title.Save(), Subtitle.Save(), ShowLegend, ShowLegendProperty, ForegroundColor.PropertyName, BackgroundColor.Save(), WidthSource.PropertyName, HeightSource.PropertyName, AspectProperty, SegmentSource.PropertyName, RowsSource.PropertyName, FadeSource.PropertyName, MinimumSource.PropertyName, MaximumSource.PropertyName, TitlePlacement.Save(), SubtitlePlacement.Save()));

    public void LoadDocumentData(JsonElement data)
    {
        var settings = data.Deserialize<Settings>() ?? throw new InvalidDataException("Invalid LED bar settings.");
        if (settings.ColumnCount is < 1 or > MaximumColumns)
            throw new InvalidDataException($"LED bar channel count must be between 1 and {MaximumColumns}.");
        if (settings.PropertyName is null || settings.SegmentCount < 1 || settings.VisibleRows < 0 ||
            !ValidPlotSize(settings.PlotWidth) || !ValidPlotSize(settings.PlotHeight) || !MeterColorSource.IsValid(settings.BorderColor) || !BorderWidthSource.IsValid(settings.BorderWidth) ||
            settings.ForegroundColorProperty is null || !MeterColorSource.IsValid(settings.BackgroundColor) ||
            settings.WidthProperty is null || settings.HeightProperty is null || settings.AspectProperty is null || settings.SegmentProperty is null || settings.RowsProperty is null || settings.FadeProperty is null || settings.MinimumProperty is null || settings.MaximumProperty is null ||
            !LedBarCaptionSource.IsValid(settings.Title) || !LedBarCaptionSource.IsValid(settings.Subtitle) || !TitlePlacement.IsValid(settings.TitlePlacement) || !SubtitlePlacement.IsValid(settings.SubtitlePlacement) || settings.ShowLegendProperty is null ||
            !double.IsFinite(settings.FadeMilliseconds) || settings.FadeMilliseconds < 0 || settings.LegacyColumnCount < 0 ||
            !double.IsFinite(settings.Minimum) || !double.IsFinite(settings.Maximum) || !Enum.IsDefined(settings.HeightUnit) ||
            settings.Stops?.Any(stop => stop is null || !double.IsFinite(stop.Height) || stop.Color is null || stop.HeightProperty is null || stop.ColorProperty is null) == true ||
            settings.Columns?.Any(column => column is null || column.Column < 1 || column.Column > MaximumColumns || column.PropertyName is null || column.Name is null || column.NameProperty is null || column.OffsetProperty is null || column.AmplitudeProperty is null || !double.IsFinite(column.Offset) || !double.IsFinite(column.Amplitude)) == true ||
            (settings.Columns is not null && settings.Columns.Select(column => column.Column).Distinct().Count() != settings.Columns.Count))
            throw new InvalidDataException("Invalid LED bar settings, including caption, legend, channel, color, fade, size, or range.");
        Color baseColor;
        Color[] colors;
        try
        {
            baseColor = (Color)ColorConverter.ConvertFromString(settings.BaseColor ?? "LimeGreen")!;
            colors = (settings.Stops ?? []).Select(stop => (Color)ColorConverter.ConvertFromString(stop.Color)!).ToArray();
        }
        catch (Exception ex) when (ex is FormatException or NotSupportedException or ArgumentException)
        {
            throw new InvalidDataException("Invalid LED bar color.", ex);
        }
        SetPlotSize(settings.PlotWidth, settings.PlotHeight);
        KeepAspectRatio = settings.KeepAspectRatio;
        BorderColor.Load(settings.BorderColor);
        BorderWidth.Load(settings.BorderWidth);
        Title.Load(settings.Title); Subtitle.Load(settings.Subtitle);
        TitlePlacement.Load(settings.TitlePlacement); SubtitlePlacement.Load(settings.SubtitlePlacement);
        ShowLegend = settings.ShowLegend; ShowLegendProperty = settings.ShowLegendProperty;
        ColorStops.Clear();
        _columnProperties.Clear();
        _columnExtras.Clear();
        _legacyPropertyName = settings.PropertyName;
        _legacyColumnCount = settings.Columns is null ? settings.ColumnCount : settings.LegacyColumnCount;
        if (settings.Columns is not null)
            foreach (var column in settings.Columns)
            {
                _columnProperties.Add(column.Column, column.PropertyName);
                _loadingExtras = true;
                LedBarColumnExtras extras;
                try
                {
                    extras = new LedBarColumnExtras(_variables, ExtrasChanged)
                    { Name = column.Name, NameProperty = column.NameProperty, Offset = column.Offset, OffsetProperty = column.OffsetProperty, Amplitude = column.Amplitude, AmplitudeProperty = column.AmplitudeProperty };
                }
                finally { _loadingExtras = false; }
                if (!extras.IsDefault) _columnExtras[column.Column] = extras;
            }
        _heightUnit = settings.HeightUnit;
        OnPropertyChanged(nameof(HeightUnit));
        OnPropertyChanged(nameof(PropertyName));
        SegmentCount = settings.SegmentCount;
        Minimum = settings.Minimum;
        Maximum = settings.Maximum;
        ColumnCount = settings.ColumnCount;
        VisibleRows = settings.VisibleRows;
        FadeMilliseconds = settings.FadeMilliseconds;
        WidthSource.PropertyName = settings.WidthProperty; HeightSource.PropertyName = settings.HeightProperty; AspectProperty = settings.AspectProperty;
        SegmentSource.PropertyName = settings.SegmentProperty; RowsSource.PropertyName = settings.RowsProperty; FadeSource.PropertyName = settings.FadeProperty;
        MinimumSource.PropertyName = settings.MinimumProperty; MaximumSource.PropertyName = settings.MaximumProperty;
        BaseColor = baseColor;
        ForegroundColor.PropertyName = settings.ForegroundColorProperty;
        BackgroundColor.Load(settings.BackgroundColor);
        UseGradient = settings.UseGradient;
        var savedStops = settings.Stops ?? [];
        for (var index = 0; index < savedStops.Count; index++)
            ColorStops.Add(new LedBarColorStop(savedStops[index].Height, colors[index], SettingsChanged, IsValidHeight, _variables, savedStops[index].HeightProperty, savedStops[index].ColorProperty));
        foreach (var source in NumberSources) source.ResetInputError();
        Columns.Reset();
        RefreshSettings();
    }

    private sealed record Settings(string PropertyName, int SegmentCount, double Minimum, double Maximum,
        int ColumnCount = 1, string? BaseColor = null, bool UseGradient = false, LedBarHeightUnit HeightUnit = LedBarHeightUnit.Percentage, List<StopSettings>? Stops = null,
        List<ColumnSettings>? Columns = null, int LegacyColumnCount = 0, int VisibleRows = 0, double FadeMilliseconds = 200,
        double PlotWidth = 180, double PlotHeight = 300, bool KeepAspectRatio = true, MeterColorSettings? BorderColor = null, BorderWidthSettings? BorderWidth = null,
        LedBarCaptionSettings? Title = null, LedBarCaptionSettings? Subtitle = null, bool ShowLegend = false, string ShowLegendProperty = "",
        string ForegroundColorProperty = "", MeterColorSettings? BackgroundColor = null,
        string WidthProperty = "", string HeightProperty = "", string AspectProperty = "", string SegmentProperty = "", string RowsProperty = "", string FadeProperty = "", string MinimumProperty = "", string MaximumProperty = "", CaptionPlacementSettings? TitlePlacement = null, CaptionPlacementSettings? SubtitlePlacement = null);
    private sealed record StopSettings(double Height, string Color, string HeightProperty = "", string ColorProperty = "");
    private sealed record ColumnSettings(int Column, string PropertyName, string Name = "", string NameProperty = "", double Offset = 0, string OffsetProperty = "", double Amplitude = 1, string AmplitudeProperty = "");
}
