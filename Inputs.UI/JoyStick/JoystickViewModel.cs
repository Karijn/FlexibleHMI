using VariabeleManager.Interfaces;
using System.Windows.Media;

namespace Inputs.UI.JoyStick;

internal sealed class JoystickViewModel : NumericInputViewModel, IInputSizeSettings
{
    private double _yValue;
    private double _effectiveYCenter;
    private int _effectiveYScaleSteps = 10;
    public double JoystickWidth
    {
        get => SavedJoystickWidth;
        set => SetSize(value, KeepAspectRatio ? JoystickHeight * (value / JoystickWidth) : JoystickHeight);
    }
    public double JoystickHeight
    {
        get => SavedJoystickHeight;
        set => SetSize(KeepAspectRatio ? JoystickWidth * (value / JoystickHeight) : JoystickWidth, value);
    }
    public bool KeepAspectRatio
    {
        get => SavedJoystickKeepAspectRatio;
        set { if (SetProperty(ref SavedJoystickKeepAspectRatio, value)) SettingsChanged(); }
    }
    double IInputSizeSettings.InputWidth => JoystickWidth;
    double IInputSizeSettings.InputHeight => JoystickHeight;
    void IInputSizeSettings.SetSize(double width, double height) => SetSize(width, height);
    private void SetSize(double width, double height)
    {
        if (!double.IsFinite(width) || !double.IsFinite(height) || width < 1 || width > 10000 || height < 1 || height > 10000)
            throw new ArgumentOutOfRangeException(nameof(width), "Joystick dimensions must be between 1 and 10000 device-independent pixels.");
        if (SavedJoystickWidth == width && SavedJoystickHeight == height) return;
        SavedJoystickWidth = width;
        SavedJoystickHeight = height;
        OnPropertyChanged(nameof(JoystickWidth));
        OnPropertyChanged(nameof(JoystickHeight));
        SettingsChanged();
    }
    public JoystickGuideLineMode GuideLineMode
    {
        get => SavedGuideLineMode;
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            if (SetProperty(ref SavedGuideLineMode, value)) SettingsChanged();
        }
    }
    public int YScaleSteps
    {
        get => SavedYScaleSteps;
        set
        {
            if (value is < 1 or > 50) throw new ArgumentOutOfRangeException(nameof(value), "Y scale steps must be between 1 and 50.");
            if (SetProperty(ref SavedYScaleSteps, value)) SettingsChanged();
        }
    }
    public string YScaleStepsProperty { get => SavedYScaleStepsProperty; set { if (SetProperty(ref SavedYScaleStepsProperty, value?.Trim() ?? "")) SettingsChanged(); } }
    public int EffectiveYScaleSteps => _effectiveYScaleSteps;
    public double? YCenter
    {
        get => SavedYCenter;
        set
        {
            if (value is double number && !double.IsFinite(number))
                throw new ArgumentOutOfRangeException(nameof(value), "Y center must be finite.");
            if (SetProperty(ref SavedYCenter, value)) SettingsChanged();
        }
    }
    public string YCenterProperty
    {
        get => SavedYCenterProperty;
        set { if (SetProperty(ref SavedYCenterProperty, value?.Trim() ?? "")) SettingsChanged(); }
    }
    public double EffectiveYCenter => _effectiveYCenter;
    public JoystickViewModel(IVariableHandler variables) : base(variables, "Joystick")
    {
        SavedMinimum = -1;
        SavedMaximum = 1;
        BackColor = Colors.SteelBlue;
        BackColorDisabled = Colors.LightGray;
        BorderColor = Colors.Black;

        InitializeInput();
    }

    public override string Kind => "input-joystick";
    public string YPropertyName
    {
        get => SavedYPropertyName;
        set
        {
            if (SetProperty(ref SavedYPropertyName, value?.Trim() ?? ""))
                SettingsChanged();
        }
    }
    public double YValue
    {
        get => _yValue;
        set
        {
            if (IsAvailable)
                WriteNumber(YPropertyName, value, nameof(YValue));
        }
    }
    public double YStep => StepFor(YPropertyName);
    protected override InputViewModelBase CreateCopy() => new JoystickViewModel(Variables);
    protected override bool IsRelevantVariable(string name) => base.IsRelevantVariable(name) || VariabeleBinding.IsAffected(YPropertyName, name) || VariabeleBinding.IsAffected(YCenterProperty, name) || VariabeleBinding.IsAffected(YScaleStepsProperty, name);
    protected override void SettingsLoaded()
    {
        base.SettingsLoaded();
        OnPropertyChanged(nameof(YPropertyName));
        OnPropertyChanged(nameof(YCenter));
        OnPropertyChanged(nameof(YCenterProperty));
        OnPropertyChanged(nameof(YScaleSteps));
        OnPropertyChanged(nameof(YScaleStepsProperty));
        OnPropertyChanged(nameof(GuideLineMode));
        OnPropertyChanged(nameof(JoystickWidth));
        OnPropertyChanged(nameof(JoystickHeight));
        OnPropertyChanged(nameof(KeepAspectRatio));
    }
    protected override bool RefreshAdditionalValues(List<string> errors)
    {
        var available = !string.IsNullOrEmpty(YPropertyName) && ReadNumber(YPropertyName, out var value);
        if (available)
        {
            ReadNumber(YPropertyName, out var current);
            SetProperty(ref _yValue, Math.Clamp(current, Minimum, Maximum), nameof(YValue));
            if (current < Minimum || current > Maximum)
                errors.Add("Y property value is outside the configured range.");
        }
        else
            errors.Add("Select an available finite numeric Y property.");

        if (available && !HasIntegerInRange(YPropertyName))
        {
            available = false;
            errors.Add("The range contains no valid integer for the Y property.");
        }
        if (PropertyName == YPropertyName && !string.IsNullOrEmpty(PropertyName))
        {
            available = false;
            errors.Add("Joystick X and Y properties must be different.");
        }
        var centerValid = ResolveCenter(YCenter, YCenterProperty, "Y center", out var center, errors);
        if (centerValid) SetProperty(ref _effectiveYCenter, center, nameof(EffectiveYCenter));
        var stepsValid = ResolveScaleSteps(YScaleSteps, YScaleStepsProperty, "Y scale steps", out var steps, errors);
        if (stepsValid) SetProperty(ref _effectiveYScaleSteps, steps, nameof(EffectiveYScaleSteps));
        OnPropertyChanged(nameof(YStep));
        return available && centerValid && stepsValid;
    }
}
