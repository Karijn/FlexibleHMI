using CommunityToolkit.Mvvm.ComponentModel;
using VariabeleManager.Interfaces;

namespace VUMeter.UI;

internal sealed class OscilloscopeChannel : ObservableObject
{
    private readonly Action<bool> _changed;
    private string _inputProperty = "";
    private double? _directInput = 0;
    private string _amplitudeError = "", _offsetError = "";
    private string? _name;
    private string _nameProperty = "";
    private string? _effectiveName;
    private string _nameStatus = "";
    private string _color = "Red";
    private string _colorProperty = "";
    private double _amplitude = 1;
    private string _amplitudeProperty = "";
    private double _offset;
    private string _offsetProperty = "";
    private string _status = "";
    /// <summary>
    /// Initializes a new instance of OscilloscopeChannel.
    /// </summary>
    public OscilloscopeChannel(Action<bool> changed) => _changed = changed;
    /// <summary>
    /// Gets or sets the input property.
    /// </summary>
    public string InputProperty
    {
        get => _inputProperty;
        set { if (SetProperty(ref _inputProperty, value ?? "")) { OnPropertyChanged(nameof(DisplayName)); _changed(true); } }
    }
    public double? DirectInput { get => _directInput; set { if (value is double number && !double.IsFinite(number)) throw new ArgumentOutOfRangeException(nameof(value)); if (SetProperty(ref _directInput, value)) _changed(true); } }
    public string AmplitudeText { get => ScopeNumberText.Format(Amplitude); set { _amplitudeError = ScopeNumberText.TryParse(value, OscilloscopeViewModel.ValidAmplitude, out var number) ? "" : "Enter an amplitude between 1e-9 and 1e9."; if (_amplitudeError.Length == 0) Amplitude = number; OnPropertyChanged(nameof(AmplitudeInputStatus)); } }
    public string OffsetText { get => ScopeNumberText.Format(Offset); set { _offsetError = ScopeNumberText.TryParse(value, OscilloscopeViewModel.ValidLevel, out var number) ? "" : "Enter a finite offset between -1e12 and 1e12."; if (_offsetError.Length == 0) Offset = number; OnPropertyChanged(nameof(OffsetInputStatus)); } }
    public string AmplitudeInputStatus => AmplitudeProperty.Length == 0 ? _amplitudeError : "";
    public string OffsetInputStatus => OffsetProperty.Length == 0 ? _offsetError : "";
    public string? ChannelName { get => _name; set { if (SetProperty(ref _name, value)) _changed(false); } }
    public string NameProperty { get => _nameProperty; set { if (SetProperty(ref _nameProperty, value?.Trim() ?? "")) _changed(false); } }
    public string DisplayName => _effectiveName ?? InputProperty;
    public string NameStatus { get => _nameStatus; private set => SetProperty(ref _nameStatus, value); }
    public void UpdateName(string? name, string status)
    {
        SetProperty(ref _effectiveName, name, nameof(DisplayName));
        NameStatus = status;
    }
    /// <summary>
    /// Gets or sets the channel color.
    /// </summary>
    public string Color
    {
        get => _color;
        set
        {
            if (!ColorValue.TryParse(value, out _)) throw new ArgumentException("Enter a valid color.");
            if (SetProperty(ref _color, value)) _changed(false);
        }
    }
    /// <summary>
    /// Gets or sets the color property.
    /// </summary>
    public string ColorProperty { get => _colorProperty; set { if (SetProperty(ref _colorProperty, value ?? "")) _changed(false); } }
    /// <summary>
    /// Gets or sets the channel amplitude in units per division; values must be finite and within the supported range.
    /// </summary>
    public double Amplitude
    {
        get => _amplitude;
        set
        {
            if (!OscilloscopeViewModel.ValidAmplitude(value)) throw new ArgumentOutOfRangeException(nameof(value), "Amplitude must be between 0.000000001 and 1000000000 units per division.");
            if (SetProperty(ref _amplitude, value)) { OnPropertyChanged(nameof(AmplitudeText)); _changed(false); }
        }
    }
    /// <summary>
    /// Gets or sets the amplitude property.
    /// </summary>
    public string AmplitudeProperty { get => _amplitudeProperty; set { if (SetProperty(ref _amplitudeProperty, value ?? "")) { OnPropertyChanged(nameof(AmplitudeInputStatus)); _changed(false); } } }
    /// <summary>
    /// Gets or sets the channel vertical offset; values must be finite and within the supported range.
    /// </summary>
    public double Offset
    {
        get => _offset;
        set
        {
            if (!OscilloscopeViewModel.ValidLevel(value)) throw new ArgumentOutOfRangeException(nameof(value), "Offset must be finite and between -1e12 and 1e12.");
            if (SetProperty(ref _offset, value)) { OnPropertyChanged(nameof(OffsetText)); _changed(false); }
        }
    }
    /// <summary>
    /// Gets or sets the offset property.
    /// </summary>
    public string OffsetProperty { get => _offsetProperty; set { if (SetProperty(ref _offsetProperty, value ?? "")) { OnPropertyChanged(nameof(OffsetInputStatus)); _changed(false); } } }
    /// <summary>
    /// Gets or sets the status.
    /// </summary>
    public string Status { get => _status; set => SetProperty(ref _status, value); }
    private System.Drawing.Color? _effectiveColor;
    /// <summary>
    /// Gets or sets the effective color.
    /// </summary>
    public System.Drawing.Color? EffectiveColor { get => _effectiveColor; set => SetProperty(ref _effectiveColor, value); }
    /// <summary>
    /// Gets or sets the effective amplitude.
    /// </summary>
    public double? EffectiveAmplitude { get; set; }
    /// <summary>
    /// Gets or sets the effective offset.
    /// </summary>
    public double? EffectiveOffset { get; set; }
    /// <summary>
    /// Gets the samples.
    /// </summary>
    public List<ScopeSample> Samples { get; } = [];
}

internal readonly record struct ScopeSample(double Time, double? Value);
