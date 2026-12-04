using CommunityToolkit.Mvvm.ComponentModel;
using VariabeleManager.Interfaces;

namespace VUMeter.UI;

internal sealed class VUMeterInputViewModel : ObservableObject
{
    private readonly Action<VUMeterInputViewModel> _changed;
    private string _propertyName = string.Empty;
    private string? _name;
    private string _nameProperty = "";
    private string? _effectiveName;
    private string _nameStatus = "";
    private string _color = "Black";
    private string _colorProperty = "";
    private string? _effectiveColor;
    private string _colorStatus = "";
    private double? _directAngle = 0;
    private double _angle;
    private bool _isAvailable;
    private bool _isPeakActive;
    private string _status = "Select a numeric property.";
    /// <summary>
    /// Initializes a new instance of VUMeterInputViewModel.
    /// </summary>
    public VUMeterInputViewModel(Action<VUMeterInputViewModel> changed) => _changed = changed;
    /// <summary>
    /// Gets or sets the name of the variable monitored by this meter input.
    /// </summary>
    public string PropertyName
    {
        get => _propertyName;
        set
        {
            if (SetProperty(ref _propertyName, value?.Trim() ?? string.Empty))
            {
                OnPropertyChanged(nameof(DisplayName));
                _changed(this);
            }
        }
    }
    /// <summary>Gets or sets the optional direct needle name.</summary>
    public string? NeedleName
    {
        get => _name;
        set { if (SetProperty(ref _name, value)) _changed(this); }
    }
    /// <summary>Gets or sets the optional String property supplying the needle name.</summary>
    public string NameProperty
    {
        get => _nameProperty;
        set { if (SetProperty(ref _nameProperty, value?.Trim() ?? "")) _changed(this); }
    }
    public string NameStatus { get => _nameStatus; private set => SetProperty(ref _nameStatus, value); }
    public void UpdateName(string? name, string status)
    {
        SetProperty(ref _effectiveName, name, nameof(DisplayName));
        NameStatus = status;
    }
    /// <summary>Gets the needle name, or the angle source when no name is configured.</summary>
    public string DisplayName => _effectiveName ?? (string.IsNullOrEmpty(PropertyName) ? "Direct value" : PropertyName);
    /// <summary>Gets or sets the finite direct angle, or null for an unconfigured legacy input.</summary>
    public double? DirectAngle
    {
        get => _directAngle;
        set
        {
            if (value is double number && !double.IsFinite(number)) throw new ArgumentOutOfRangeException(nameof(value), "Angle must be finite.");
            if (SetProperty(ref _directAngle, value)) _changed(this);
        }
    }
    /// <summary>
    /// Gets or sets the color used to draw this meter input.
    /// </summary>
    public string Color
    {
        get => _color;
        set
        {
            if (!ColorValue.TryParse(value, out _)) throw new ArgumentException("Enter a valid color.");
            if (SetProperty(ref _color, value)) _changed(this);
        }
    }
    public string ColorProperty
    {
        get => _colorProperty;
        set { if (SetProperty(ref _colorProperty, value ?? "")) _changed(this); }
    }
    public string? EffectiveColor { get => _effectiveColor; private set => SetProperty(ref _effectiveColor, value); }
    public string ColorStatus { get => _colorStatus; private set => SetProperty(ref _colorStatus, value); }
    public void UpdateColor(string? color, string status) { EffectiveColor = color; ColorStatus = status; }
    /// <summary>
    /// Gets the current needle angle, clamped to the meter range.
    /// </summary>
    public double Angle { get => _angle; private set => SetProperty(ref _angle, value); }
    /// <summary>
    /// Gets whether a valid input value is available for display.
    /// </summary>
    public bool IsAvailable { get => _isAvailable; private set => SetProperty(ref _isAvailable, value); }
    /// <summary>
    /// Gets whether the peak indicator is active.
    /// </summary>
    public bool IsPeakActive { get => _isPeakActive; private set => SetProperty(ref _isPeakActive, value); }
    /// <summary>
    /// Gets the input status, including when its variable is unavailable or not numeric.
    /// </summary>
    public string Status { get => _status; private set => SetProperty(ref _status, value); }
    /// <summary>
    /// Updates the displayed input state from a resolved value and maximum angle.
    /// </summary>
    public void Update(double? value, double maximumAngle)
    {
        IsAvailable = value.HasValue;
        Angle = value.HasValue ? Math.Clamp(value.Value, -maximumAngle, maximumAngle) : 0;
        IsPeakActive = value.HasValue && Angle >= maximumAngle - 5;
        Status = value.HasValue ? $"{DisplayName}: {value.Value:0.##}°" :
            string.IsNullOrEmpty(PropertyName) ? "Enter an angle or select a numeric property." : $"Property '{PropertyName}' is unavailable or not numeric.";
    }
}
