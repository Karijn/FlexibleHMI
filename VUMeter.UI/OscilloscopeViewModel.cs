using CommunityToolkit.Mvvm.Input;
using Controls.UI;
using FlexibleHMI.Interfaces;
using VariabeleManager.Interfaces;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows.Threading;

namespace VUMeter.UI;

internal sealed partial class OscilloscopeViewModel : BaseControlViewModel, IPlotSizeSettings
{
    private const double FallbackWidth = 500;
    private const double FallbackHeight = 320;
    private readonly IVariableHandler _variables;
    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _timer;
    private bool _detached = true;
    private int _version;
    private double _speed = 0.2;
    private string _speedProperty = "";
    private bool _triggerEnabled;
    private string _triggerEnabledProperty = "";
    private string _triggerSource = "";
    private double _triggerLevel;
    private string _triggerLevelProperty = "";
    private bool _risingEdge = true;
    private string _risingEdgeProperty = "";
    private string _status = "";
    private bool _showLegend;
    private string _showLegendProperty = "";
    private SweepSettings? _sweepSettings;
    private double? _previousTrigger;
    private bool _capturing;
    private double _captureStart;
    /// <summary>
    /// Initializes a new instance of OscilloscopeViewModel.
    /// </summary>
    public OscilloscopeViewModel(IVariableHandler variables) : base(variables ?? throw new ArgumentNullException(nameof(variables)), true)
    {
        _variables = variables;
        _dispatcher = Dispatcher.CurrentDispatcher;
        ScaleColor = new(_variables, "Silver", () => { PlotChanged?.Invoke(this, EventArgs.Empty); RaiseDocumentDataChanged(); });
        _timer = new DispatcherTimer(DispatcherPriority.Background, _dispatcher) { Interval = TimeSpan.FromMilliseconds(20) };
        _timer.Tick += (_, _) => Sample(Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency);
        Title = "Oscilloscope";
        SubTitle = "";
        Name = "Oscilloscope";
        Description = "Sample and display numeric properties over time.";
        Image = TreeItemOption.CreateDiamondImage(System.Windows.Media.Colors.LimeGreen);
        Bindings[nameof(Width)].PropertyChanged += (_, _) => NotifySizeChanged();
        Bindings[nameof(Height)].PropertyChanged += (_, _) => NotifySizeChanged();
        RefreshPropertyNames();
        Channels.Add(new OscilloscopeChannel(ChannelChanged));
    }
    /// <summary>
    /// Occurs when plot data or settings change and the plot should redraw.
    /// </summary>
    public event EventHandler<EventArgs>? PlotChanged;
    /// <summary>
    /// Gets the available numeric variable names for oscilloscope channels.
    /// </summary>
    public ObservableCollection<string> NumericPropertyNames { get; } = [];
    /// <summary>
    /// Gets the available Boolean variable names used for conditional legend visibility.
    /// </summary>
    public ObservableCollection<string> BooleanPropertyNames { get; } = [];
    /// <summary>
    /// Gets the available color variable names for channel bindings.
    /// </summary>
    public ObservableCollection<string> ColorPropertyNames { get; } = [];
    /// <summary>
    /// Gets the editable oscilloscope channels.
    /// </summary>
    public ObservableCollection<OscilloscopeChannel> Channels { get; } = [];
    /// <summary>Gets the color of the grid lines.</summary>
    public MeterColorSource ScaleColor { get; }
    public override IEnumerable<VariabeleReference> GetPropertyReferences() => VariabeleReference.WithRoots(
        GetBindingReferences()
            .Concat(VariabeleReference.From((ShowLegendProperty, "Legend visibility"), (SpeedProperty, "Speed"),
                (TriggerEnabledProperty, "Trigger enabled"), (TriggerSource, "Trigger source"),
                (TriggerLevelProperty, "Trigger level"), (RisingEdgeProperty, "Rising edge"),
                (ScaleColor.PropertyName, "Scale color"), (ShowScaleProperty, "Scale visibility"), (HorizontalDivisionsProperty, "Horizontal divisions"), (VerticalDivisionsProperty, "Vertical divisions")))
            .Concat(Channels.SelectMany((channel, index) => VariabeleReference.From(
                (channel.InputProperty, $"Channel {index + 1} input"), (channel.ColorProperty, $"Channel {index + 1} color"),
                (channel.AmplitudeProperty, $"Channel {index + 1} amplitude"), (channel.OffsetProperty, $"Channel {index + 1} offset"),
                (channel.NameProperty, $"Channel {index + 1} name")))),
        name => VariabeleBinding.GetRootName(_variables, name));
    /// <summary>
    /// Gets the supported colors offered for channels.
    /// </summary>
    public IReadOnlyList<string> Colors => XYPointViewModel.Colors;
    /// <summary>
    /// Gets the start time, in seconds, of the currently displayed sample window.
    /// </summary>
    public double DisplayStart { get; private set; }
    /// <summary>
    /// Gets the duration, in seconds, of the currently displayed sample window.
    /// </summary>
    public double DisplayDuration { get; private set; } = 2;
    /// <summary>
    /// Gets the current oscilloscope configuration or input status.
    /// </summary>
    public string Status { get => _status; private set => SetProperty(ref _status, value); }
    /// <summary>Gets the width used for rendering, falling back to a default when the base width is not a valid size.</summary>
    public double EffectiveWidth => ResolveSize(nameof(Width), FallbackWidth);
    /// <summary>Gets the height used for rendering, falling back to a default when the base height is not a valid size.</summary>
    public double EffectiveHeight => ResolveSize(nameof(Height), FallbackHeight);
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
    /// Gets or sets the horizontal time scale in seconds per division.
    /// </summary>
    public double Speed
    {
        get => _speed;
        set
        {
            if (!ValidSpeed(value)) throw new ArgumentOutOfRangeException(nameof(value), "Speed must be between 0.02 and 6 seconds per division.");
            if (SetProperty(ref _speed, value)) { OnPropertyChanged(nameof(SpeedText)); SettingsChanged(); }
        }
    }
    /// <summary>
    /// Gets or sets the variable name bound to the horizontal time scale.
    /// </summary>
    public string SpeedProperty { get => _speedProperty; set { if (SetProperty(ref _speedProperty, value ?? "")) { OnPropertyChanged(nameof(SpeedInputStatus)); SettingsChanged(); } } }
    /// <summary>
    /// Gets or sets whether oscilloscope triggering is enabled.
    /// </summary>
    public bool TriggerEnabled { get => _triggerEnabled; set { if (SetProperty(ref _triggerEnabled, value)) SettingsChanged(); } }
    /// <summary>
    /// Gets or sets the variable name bound to the trigger-enabled setting.
    /// </summary>
    public string TriggerEnabledProperty { get => _triggerEnabledProperty; set { if (SetProperty(ref _triggerEnabledProperty, value ?? "")) SettingsChanged(); } }
    /// <summary>
    /// Gets or sets the channel input used as the trigger source.
    /// </summary>
    public string TriggerSource { get => _triggerSource; set { if (SetProperty(ref _triggerSource, value ?? "")) SettingsChanged(); } }
    /// <summary>
    /// Gets or sets the trigger threshold; the value must be finite and in the supported range.
    /// </summary>
    public double TriggerLevel
    {
        get => _triggerLevel;
        set
        {
            if (!ValidLevel(value)) throw new ArgumentOutOfRangeException(nameof(value), "Trigger level must be finite and between -1e12 and 1e12.");
            if (SetProperty(ref _triggerLevel, value)) { OnPropertyChanged(nameof(TriggerLevelText)); SettingsChanged(); }
        }
    }
    /// <summary>
    /// Gets or sets the variable name bound to the trigger threshold.
    /// </summary>
    public string TriggerLevelProperty { get => _triggerLevelProperty; set { if (SetProperty(ref _triggerLevelProperty, value ?? "")) { OnPropertyChanged(nameof(TriggerLevelInputStatus)); SettingsChanged(); } } }
    /// <summary>
    /// Gets or sets whether triggering uses a rising edge.
    /// </summary>
    public bool RisingEdge { get => _risingEdge; set { if (SetProperty(ref _risingEdge, value)) SettingsChanged(); } }
    /// <summary>
    /// Gets or sets the variable name bound to the rising-edge setting.
    /// </summary>
    public string RisingEdgeProperty { get => _risingEdgeProperty; set { if (SetProperty(ref _risingEdgeProperty, value ?? "")) SettingsChanged(); } }
    /// <summary>
    /// Gets the kind.
    /// </summary>
    public override string Kind => OscilloscopeCreator.KindName;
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

    internal static bool ValidSpeed(double value) => double.IsFinite(value) && value is >= 0.02 and <= 6;
    internal static bool ValidAmplitude(double value) => double.IsFinite(value) && value is >= 1e-9 and <= 1e9;
    internal static bool ValidLevel(double value) => double.IsFinite(value) && value is >= -1e12 and <= 1e12;

    [RelayCommand]
    private void AddChannel()
    {
        var channel = new OscilloscopeChannel(ChannelChanged) { Color = Colors[Channels.Count % Colors.Count] };
        Channels.Add(channel);
        SettingsChanged();
    }

    [RelayCommand]
    private void RemoveChannel(OscilloscopeChannel? channel)
    {
        if (channel is not null && Channels.Remove(channel)) SettingsChanged();
    }

    [RelayCommand]
    private void Clear() => ResetSweep();
    /// <inheritdoc/>
    public override TreeItemNode Copy()
    {
        var copy = new OscilloscopeViewModel(_variables);
        Copy(copy);
        copy.LoadDocumentData(SaveDocumentData());
        return copy;
    }
    /// <summary>
    /// Saves document data.
    /// </summary>
    public override JsonElement SaveDocumentData() => JsonSerializer.SerializeToElement(new Settings(base.SaveDocumentData(),
        Speed, SpeedProperty, TriggerEnabled, TriggerEnabledProperty, TriggerSource, TriggerLevel, TriggerLevelProperty,
        RisingEdge, RisingEdgeProperty, Channels.Select(c => new ChannelSettings(c.InputProperty, c.Color, c.ColorProperty,
            c.Amplitude, c.AmplitudeProperty, c.Offset, c.OffsetProperty, c.ChannelName, c.NameProperty, c.DirectInput)).ToList(), ShowLegend, ShowLegendProperty, DirectTrigger,
        ScaleColor.Save(), ShowScale, ShowScaleProperty, HorizontalDivisions, HorizontalDivisionsProperty, VerticalDivisions, VerticalDivisionsProperty));
    /// <summary>
    /// Loads document data.
    /// </summary>
    public override void LoadDocumentData(JsonElement data)
    {
        var settings = data.Deserialize<Settings>() ?? throw new InvalidDataException("Invalid oscilloscope settings.");
        if (settings.Base.ValueKind != JsonValueKind.Object) throw new InvalidDataException("Missing base control settings.");
        if (!ValidSpeed(settings.Speed) || !ValidLevel(settings.TriggerLevel) || settings.SpeedProperty is null ||
            settings.TriggerEnabledProperty is null || settings.TriggerSource is null || settings.TriggerLevelProperty is null ||
            settings.RisingEdgeProperty is null || settings.ShowLegendProperty is null ||
            !MeterColorSource.IsValid(settings.ScaleColor) ||
            settings.ShowScaleProperty is null || settings.HorizontalDivisionsProperty is null || settings.VerticalDivisionsProperty is null || !ValidDivisions(settings.HorizontalDivisions) || !ValidDivisions(settings.VerticalDivisions) ||
            (settings.DirectTrigger.HasValue && !double.IsFinite(settings.DirectTrigger.Value)) || settings.Channels is null || settings.Channels.Any(c => c is null ||
                c.InputProperty is null || c.ColorProperty is null || c.AmplitudeProperty is null || c.OffsetProperty is null || c.NameProperty is null ||
                !ColorValue.TryParse(c.Color, out _) || (c.DirectInput.HasValue && !double.IsFinite(c.DirectInput.Value)) || !ValidAmplitude(c.Amplitude) || !ValidLevel(c.Offset)))
            throw new InvalidDataException("Invalid oscilloscope settings.");
        base.LoadDocumentData(settings.Base);
        DirectTrigger = settings.DirectTrigger;
        ScaleColor.Load(settings.ScaleColor);
        ShowScale = settings.ShowScale; ShowScaleProperty = settings.ShowScaleProperty;
        HorizontalDivisions = settings.HorizontalDivisions; HorizontalDivisionsProperty = settings.HorizontalDivisionsProperty;
        VerticalDivisions = settings.VerticalDivisions; VerticalDivisionsProperty = settings.VerticalDivisionsProperty;
        _horizontalDivisionsError = _verticalDivisionsError = ""; NotifyScale();
        _speedError = _levelError = "";
        NotifySizeChanged(); OnPropertyChanged(nameof(SpeedInputStatus)); OnPropertyChanged(nameof(TriggerLevelInputStatus));
        ShowLegend = settings.ShowLegend;
        ShowLegendProperty = settings.ShowLegendProperty;
        Speed = settings.Speed;
        SpeedProperty = settings.SpeedProperty;
        TriggerEnabled = settings.TriggerEnabled;
        TriggerEnabledProperty = settings.TriggerEnabledProperty;
        TriggerSource = settings.TriggerSource;
        TriggerLevel = settings.TriggerLevel;
        TriggerLevelProperty = settings.TriggerLevelProperty;
        RisingEdge = settings.RisingEdge;
        RisingEdgeProperty = settings.RisingEdgeProperty;
        Channels.Clear();
        foreach (var saved in settings.Channels)
            Channels.Add(new OscilloscopeChannel(ChannelChanged) { InputProperty = saved.InputProperty, Color = saved.Color,
                ColorProperty = saved.ColorProperty, Amplitude = saved.Amplitude, AmplitudeProperty = saved.AmplitudeProperty,
                Offset = saved.Offset, OffsetProperty = saved.OffsetProperty, ChannelName = saved.ChannelName, NameProperty = saved.NameProperty, DirectInput = saved.DirectInput });
        foreach (var channel in Channels) UpdateChannelName(channel);
        ResetSweep();
    }
    /// <summary>
    /// Handles the document item detached notification.
    /// </summary>
    public override void OnDocumentItemDetached()
    {
        base.OnDocumentItemDetached();
        _detached = true;
        Interlocked.Increment(ref _version);
        _timer.Stop();
        _variables.VariableChanged -= OnVariableChanged;
    }
    /// <summary>
    /// Handles the document item reattached notification.
    /// </summary>
    public override void OnDocumentItemReattached()
    {
        base.OnDocumentItemReattached();
        if (!_detached) return;
        _detached = false;
        Interlocked.Increment(ref _version);
        _variables.VariableChanged += OnVariableChanged;
        RefreshPropertyNames();
        NotifyLegendChanged();
        NotifySizeChanged();
        ScaleColor.NotifyResolved();
        NotifyScale();
        foreach (var channel in Channels) UpdateChannelName(channel);
        ResetSweep();
        _timer.Start();
    }

    private void ChannelChanged(bool reset)
    {
        foreach (var channel in Channels) UpdateChannelName(channel);
        if (reset) ResetSweep();
        RaiseDocumentDataChanged();
        PlotChanged?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateChannelName(OscilloscopeChannel channel)
    {
        var name = channel.ChannelName;
        var status = "";
        if (channel.NameProperty.Length != 0)
        {
            if (VariabeleBinding.TryGet<string>(_variables, channel.NameProperty, out var value) && value is not null) name = value;
            else status = $"Property '{channel.NameProperty}' must be an available String; using the direct name.";
        }
        channel.UpdateName(name, status);
    }

    private void SettingsChanged()
    {
        ResetSweep();
        RaiseDocumentDataChanged();
    }

    private void ResetSweep()
    {
        _sweepSettings = null;
        _previousTrigger = null;
        _capturing = false;
        foreach (var channel in Channels) channel.Samples.Clear();
        PlotChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnVariableChanged(object? sender, VariableChanged change)
    {
        var namesChanged = change.OldValue is null || change.NewValue is null || change.OldValue.GetType() != change.NewValue.GetType() || change.OldValue is StructValue || change.NewValue is StructValue;
        if (!namesChanged && change.NewValue is not string && change.NewValue is not System.Drawing.Color && !VariabeleBinding.IsAffected(ShowLegendProperty, change.Name) && !VariabeleBinding.IsAffected(ShowScaleProperty, change.Name) && !VariabeleBinding.IsAffected(HorizontalDivisionsProperty, change.Name) && !VariabeleBinding.IsAffected(VerticalDivisionsProperty, change.Name)) return;
        var version = Volatile.Read(ref _version);
        void Apply()
        {
            if (_detached || version != Volatile.Read(ref _version)) return;
            if (namesChanged) RefreshPropertyNames();
            if (VariabeleBinding.IsAffected(ShowLegendProperty, change.Name)) NotifyLegendChanged();
            if (VariabeleBinding.IsAffected(ScaleColor.PropertyName, change.Name)) ScaleColor.NotifyResolved();
            if (VariabeleBinding.IsAffected(ScaleColor.PropertyName, change.Name) || VariabeleBinding.IsAffected(ShowScaleProperty, change.Name) || VariabeleBinding.IsAffected(HorizontalDivisionsProperty, change.Name) || VariabeleBinding.IsAffected(VerticalDivisionsProperty, change.Name)) NotifyScale();
            foreach (var channel in Channels)
                if (VariabeleBinding.IsAffected(channel.NameProperty, change.Name)) UpdateChannelName(channel);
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
        var names = values.Distinct(StringComparer.Ordinal).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        for (var i = target.Count - 1; i >= 0; i--) if (!names.Contains(target[i], StringComparer.Ordinal)) target.RemoveAt(i);
        foreach (var name in names) if (!target.Contains(name, StringComparer.Ordinal)) target.Add(name);
    }

    private double? Number(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        if (VariabeleBinding.TryGet<double>(_variables, name, out var number) && double.IsFinite(number)) return number;
        if (VariabeleBinding.TryGet<int>(_variables, name, out var integer)) return integer;
        return null;
    }

    private double? Number(string binding, double? fallback) => string.IsNullOrWhiteSpace(binding) ? fallback : Number(binding);
    private bool? Boolean(string binding, bool fallback) => string.IsNullOrWhiteSpace(binding) ? fallback :
        VariabeleBinding.TryGet<bool>(_variables, binding, out var value) ? value : null;

    private void Sample(double now)
    {
        var speed = Number(SpeedProperty, Speed);
        var enabled = Boolean(TriggerEnabledProperty, TriggerEnabled);
        var rising = Boolean(RisingEdgeProperty, RisingEdge);
        var level = Number(TriggerLevelProperty, TriggerLevel);
        var errors = new List<string>();
        if (speed is null || !ValidSpeed(speed.Value)) errors.Add("Speed must be numeric, from 0.02 to 6 seconds per division.");
        if (enabled is null) errors.Add("Trigger enabled property must be Boolean.");
        if (enabled == true && rising is null) errors.Add("Trigger edge property must be Boolean.");
        if (enabled == true && (level is null || !ValidLevel(level.Value))) errors.Add("Trigger level must be numeric and finite, between -1e12 and 1e12.");
        var trigger = enabled == true ? Number(TriggerSource, DirectTrigger) : null;
        if (enabled == true && trigger is null) errors.Add("Select an available numeric trigger source or enter a finite direct value.");
        foreach (var channel in Channels) UpdateChannel(channel);
        if (errors.Count != 0)
        {
            if (_sweepSettings is not null) ResetSweep();
            Status = string.Join(" ", errors);
            PlotChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        var divisions = EffectiveHorizontalDivisions;
        var settings = enabled == true
            ? new SweepSettings(speed!.Value, divisions, true, TriggerSource, level!.Value, rising!.Value)
            : new SweepSettings(speed!.Value, divisions, false, "", 0, true);
        if (_sweepSettings != settings)
        {
            ResetSweep();
            _sweepSettings = settings;
        }
        DisplayDuration = settings.Speed * settings.Divisions;
        if (!settings.Enabled)
        {
            DisplayStart = now - DisplayDuration;
            AddSamples(now, DisplayStart);
            Status = "Free running";
        }
        else
        {
            var crossing = _previousTrigger is { } previous && (settings.Rising
                ? previous < settings.Level && trigger >= settings.Level
                : previous > settings.Level && trigger <= settings.Level);
            _previousTrigger = trigger;
            if (!_capturing && crossing)
            {
                foreach (var channel in Channels) channel.Samples.Clear();
                _captureStart = now;
                DisplayStart = now;
                _capturing = true;
            }
            if (_capturing)
            {
                if (now - _captureStart <= DisplayDuration) AddSamples(now, _captureStart);
                else _capturing = false;
            }
            Status = _capturing ? "Triggered sweep" : "Waiting for trigger";
        }
        PlotChanged?.Invoke(this, EventArgs.Empty);
    }

    private void AddSamples(double now, double cutoff)
    {
        foreach (var channel in Channels)
        {
            channel.Samples.Add(new ScopeSample(now, Number(channel.InputProperty, channel.DirectInput)));
            var remove = channel.Samples.FindIndex(sample => sample.Time >= cutoff);
            if (remove < 0) channel.Samples.Clear();
            else if (remove > 0) channel.Samples.RemoveRange(0, remove);
            if (channel.Samples.Count > 4000) channel.Samples.RemoveRange(0, channel.Samples.Count - 4000);
        }
    }

    private void UpdateChannel(OscilloscopeChannel channel)
    {
        var errors = new List<string>();
        if (Number(channel.InputProperty, channel.DirectInput) is null) errors.Add("Select an available numeric input or enter a finite direct value.");
        System.Drawing.Color? color = null;
        if (string.IsNullOrWhiteSpace(channel.ColorProperty))
        {
            if (ColorValue.TryParse(channel.Color, out var manual)) color = manual;
        }
        else if (VariabeleBinding.TryGet<System.Drawing.Color>(_variables, channel.ColorProperty, out var boundColor)) color = boundColor;
        if (color is null) errors.Add("Color property must be an available Color.");
        var amplitude = Number(channel.AmplitudeProperty, channel.Amplitude);
        if (amplitude is null || !ValidAmplitude(amplitude.Value)) { errors.Add("Amplitude must be numeric, from 1e-9 to 1e9 units per division."); amplitude = null; }
        var offset = Number(channel.OffsetProperty, channel.Offset);
        if (offset is null || !ValidLevel(offset.Value)) { errors.Add("Offset must be numeric and finite, between -1e12 and 1e12."); offset = null; }
        channel.EffectiveColor = color;
        channel.EffectiveAmplitude = amplitude;
        channel.EffectiveOffset = offset;
        channel.Status = string.Join(" ", errors);
    }

    private readonly record struct SweepSettings(double Speed, int Divisions, bool Enabled, string Source, double Level, bool Rising);
    private sealed record Settings(JsonElement Base, double Speed, string SpeedProperty, bool TriggerEnabled, string TriggerEnabledProperty,
        string TriggerSource, double TriggerLevel, string TriggerLevelProperty, bool RisingEdge, string RisingEdgeProperty, List<ChannelSettings>? Channels, bool ShowLegend = false, string ShowLegendProperty = "", double? DirectTrigger = null, MeterColorSettings? ScaleColor = null, bool ShowScale = true, string ShowScaleProperty = "", int HorizontalDivisions = 10, string HorizontalDivisionsProperty = "", int VerticalDivisions = 8, string VerticalDivisionsProperty = "");
    private sealed record ChannelSettings(string InputProperty, string Color, string ColorProperty, double Amplitude,
        string AmplitudeProperty, double Offset, string OffsetProperty, string? ChannelName = null, string NameProperty = "", double? DirectInput = null);
}
