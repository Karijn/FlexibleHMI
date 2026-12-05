using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using VariabeleManager.Interfaces;

namespace OscilloscopeControl;

/// <summary>Settings of one oscilloscope channel. Each setting has a direct value and an optional Variable Manager binding.</summary>
public sealed class ScopeChannelViewModel : ObservableObject
{
    private readonly IVariableHandler _variables;
    private readonly Action _changed;
    private string _name = "Channel", _nameProperty = "", _colorProperty = "", _offsetProperty = "", _amplitudeProperty = "", _signalProperty = "";
    private Color _color = Colors.Lime;
    private double _offset, _amplitude = 1;
    private double? _directSignal = 0;
    private string _inputStatus = "", _offsetInputStatus = "", _amplitudeInputStatus = "", _status = "";

    internal ScopeChannelViewModel(IVariableHandler variables, Action changed)
    {
        _variables = variables;
        _changed = changed;
        Trace = new ScopeTrace();
        Refresh();
    }

    internal ScopeTrace Trace { get; }

    public string Name { get => _name; set => Set(ref _name, value ?? throw new ArgumentNullException(nameof(value))); }
    public string NameProperty { get => _nameProperty; set => Set(ref _nameProperty, value?.Trim() ?? ""); }
    public Color Color { get => _color; set => Set(ref _color, value); }
    public string ColorProperty { get => _colorProperty; set => Set(ref _colorProperty, value?.Trim() ?? ""); }
    public double Offset
    {
        get => _offset;
        set { if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value), "Offset must be finite."); Set(ref _offset, value); }
    }
    public string OffsetProperty { get => _offsetProperty; set => Set(ref _offsetProperty, value?.Trim() ?? ""); }
    /// <summary>Signal units per vertical division.</summary>
    public double Amplitude
    {
        get => _amplitude;
        set { if (!double.IsFinite(value) || value <= 0) throw new ArgumentOutOfRangeException(nameof(value), "Amplitude must be finite and greater than zero."); Set(ref _amplitude, value); }
    }
    public string AmplitudeProperty { get => _amplitudeProperty; set => Set(ref _amplitudeProperty, value?.Trim() ?? ""); }
    /// <summary>Numeric property that supplies the sampled signal.</summary>
    public string SignalProperty { get => _signalProperty; set => Set(ref _signalProperty, value?.Trim() ?? ""); }
    public double? DirectSignal { get => _directSignal; set { if (value.HasValue && !double.IsFinite(value.Value)) throw new ArgumentOutOfRangeException(nameof(value)); Set(ref _directSignal, value); } }
    public string ColorText
    {
        get => Color.ToString();
        set { if (ColorValue.TryParse(value, out var c)) Color = Color.FromArgb(c.A, c.R, c.G, c.B); }
    }
    public string SignalText { get => DirectSignal is { } n ? ScopeSelectorText.Format(n) : ""; set { _inputStatus = ScopeSelectorText.TryDouble(value, _ => true, out var n) ? "" : "Enter a finite signal value."; if (_inputStatus.Length == 0) DirectSignal = n; OnPropertyChanged(nameof(InputStatus)); } }
    public string OffsetText { get => ScopeSelectorText.Format(Offset); set { _offsetInputStatus = ScopeSelectorText.TryDouble(value, _ => true, out var n) ? "" : "Enter a finite offset."; if (_offsetInputStatus.Length == 0) Offset = n; OnPropertyChanged(nameof(OffsetInputStatus)); } }
    public string AmplitudeText { get => ScopeSelectorText.Format(Amplitude); set { _amplitudeInputStatus = ScopeSelectorText.TryDouble(value, n => n > 0, out var n) ? "" : "Enter a finite amplitude greater than zero."; if (_amplitudeInputStatus.Length == 0) Amplitude = n; OnPropertyChanged(nameof(AmplitudeInputStatus)); } }
    public string InputStatus => SignalProperty.Length == 0 ? _inputStatus : "";
    public string OffsetInputStatus => OffsetProperty.Length == 0 ? _offsetInputStatus : "";
    public string AmplitudeInputStatus => AmplitudeProperty.Length == 0 ? _amplitudeInputStatus : "";
    public string Status { get => _status; private set => SetProperty(ref _status, value); }

    internal IEnumerable<(string Name, string Setting)> References =>
    [
        (SignalProperty, "Signal"), (NameProperty, "Name"), (ColorProperty, "Color"), (OffsetProperty, "Offset"), (AmplitudeProperty, "Amplitude")
    ];

    internal bool IsAffected(string changedName) => References.Any(reference => reference.Name.Length > 0 && VariabeleBinding.IsAffected(reference.Name, changedName));

    /// <summary>Pushes the effective (bound or direct) display settings to the trace.</summary>
    internal void Refresh()
    {
        Trace.Name = NameProperty.Length > 0 && VariabeleBinding.TryGet<string>(_variables, NameProperty, out var name) && name is not null ? name : Name;
        Trace.Color = ColorProperty.Length > 0 && VariabeleBinding.TryGet<System.Drawing.Color>(_variables, ColorProperty, out var color)
            ? Color.FromArgb(color.A, color.R, color.G, color.B) : Color;
        Trace.Brush = ColorProperty.Length > 0 && Controls.UI.VariableBrush.TryGet(_variables, ColorProperty, out var brush) ? brush : null;
        var offset = ResolveNumber(OffsetProperty);
        Trace.Offset = offset is { } o && double.IsFinite(o) ? o : Offset;
        var amplitude = ResolveNumber(AmplitudeProperty);
        Trace.Amplitude = amplitude is { } a && double.IsFinite(a) && a > 0 ? a : Amplitude;
        var errors = new List<string>();
        if (NameProperty.Length > 0 && (!VariabeleBinding.TryGet<string>(_variables, NameProperty, out var named) || named is null)) errors.Add("Name property is unavailable or invalid; using the direct value.");
        if (ColorProperty.Length > 0 && Trace.Brush is null && !VariabeleBinding.TryGet<System.Drawing.Color>(_variables, ColorProperty, out _)) errors.Add("Color or brush property is unavailable or invalid; using the direct value.");
        if (OffsetProperty.Length > 0 && (offset is null || !double.IsFinite(offset.Value))) errors.Add("Offset property is unavailable or invalid; using the direct value.");
        if (AmplitudeProperty.Length > 0 && (amplitude is null || !double.IsFinite(amplitude.Value) || amplitude <= 0)) errors.Add("Amplitude property is unavailable or invalid; using the direct value.");
        var signal = SignalProperty.Length == 0 ? DirectSignal : ResolveNumber(SignalProperty);
        if (SignalProperty.Length > 0 && (signal is null || !double.IsFinite(signal.Value))) errors.Add("Signal property is unavailable or invalid; no sample is drawn.");
        Status = string.Join(" ", errors);
    }

    internal bool TryReadSignal(out double value)
    {
        var number = SignalProperty.Length == 0 ? DirectSignal : ResolveNumber(SignalProperty);
        value = number ?? 0;
        return number is { } n && double.IsFinite(n);
    }

    private double? ResolveNumber(string property)
    {
        if (property.Length == 0) return null;
        if (VariabeleBinding.TryGet<double>(_variables, property, out var number)) return number;
        if (VariabeleBinding.TryGet<int>(_variables, property, out var integer)) return integer;
        return null;
    }

    private void Set<T>(ref T field, T value, [System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null)
    {
        if (!SetProperty(ref field, value, propertyName)) return;
        if (propertyName == nameof(Color)) OnPropertyChanged(nameof(ColorText));
        if (propertyName == nameof(DirectSignal)) OnPropertyChanged(nameof(SignalText));
        if (propertyName == nameof(Offset)) OnPropertyChanged(nameof(OffsetText));
        if (propertyName == nameof(Amplitude)) OnPropertyChanged(nameof(AmplitudeText));
        OnPropertyChanged(nameof(InputStatus)); OnPropertyChanged(nameof(OffsetInputStatus)); OnPropertyChanged(nameof(AmplitudeInputStatus));
        Refresh();
        _changed();
    }
}
