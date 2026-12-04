using VariabeleManager.Interfaces;
using System.Windows.Media;

namespace Inputs.UI;

internal abstract class NumericInputViewModel(IVariableHandler variables, string title) : InputViewModelBase(variables, title)
{
    private double _numericValue;
    private double _effectiveCenter;
    private bool _effectiveShowScale;
    private int _effectiveScaleSteps = 10;
    public bool ShowScale { get => SavedShowScale; set { if (SetProperty(ref SavedShowScale, value)) SettingsChanged(); } }
    public int ScaleSteps
    {
        get => SavedScaleSteps;
        set
        {
            if (value is < 1 or > 50) throw new ArgumentOutOfRangeException(nameof(value), "Scale steps must be between 1 and 50.");
            if (SetProperty(ref SavedScaleSteps, value)) SettingsChanged();
        }
    }
    public string ShowScaleProperty { get => SavedShowScaleProperty; set { if (SetProperty(ref SavedShowScaleProperty, value?.Trim() ?? "")) SettingsChanged(); } }
    public string ScaleStepsProperty { get => SavedScaleStepsProperty; set { if (SetProperty(ref SavedScaleStepsProperty, value?.Trim() ?? "")) SettingsChanged(); } }
    public bool EffectiveShowScale => _effectiveShowScale;
    public int EffectiveScaleSteps => _effectiveScaleSteps;
    public IEnumerable<string> BooleanPropertyNames => VariabeleBinding.GetNames<bool>(Variables).OrderBy(name => name, StringComparer.Ordinal);
    protected bool ResolveScaleSteps(int fixedSteps, string property, string label, out int steps, List<string> errors)
    {
        steps = fixedSteps;
        if (property.Length == 0) return true;
        if (!ReadNumber(property, out var value) || value < 1 || value > 50 || value != Math.Truncate(value))
        {
            errors.Add($"{label} must be a whole number between 1 and 50.");
            return false;
        }
        steps = (int)value;
        return true;
    }
    public double? Center
    {
        get => SavedCenter;
        set
        {
            if (value is double number && !double.IsFinite(number))
                throw new ArgumentOutOfRangeException(nameof(value), "Center must be finite.");
            if (SetProperty(ref SavedCenter, value)) SettingsChanged();
        }
    }
    public string CenterProperty
    {
        get => SavedCenterProperty;
        set { if (SetProperty(ref SavedCenterProperty, value?.Trim() ?? "")) SettingsChanged(); }
    }
    public double EffectiveCenter => _effectiveCenter;
    public DoubleCollection CenterTicks => new() { EffectiveCenter };
    protected bool ResolveCenter(double? fixedCenter, string property, string label, out double center, List<string> errors)
    {
        center = Minimum + (Maximum - Minimum) / 2;
        if (!string.IsNullOrEmpty(property))
        {
            if (!ReadNumber(property, out center))
            {
                errors.Add($"{label} property must be an available finite numeric property.");
                return false;
            }
        }
        else if (fixedCenter.HasValue) center = fixedCenter.Value;
        if (center < Minimum || center > Maximum)
        {
            errors.Add($"{label} must be within the configured range.");
            return false;
        }
        return true;
    }
    protected override bool IsRelevantVariable(string name) => base.IsRelevantVariable(name) || VariabeleBinding.IsAffected(CenterProperty, name) || VariabeleBinding.IsAffected(ShowScaleProperty, name) || VariabeleBinding.IsAffected(ScaleStepsProperty, name);
    public bool ReturnToCenter
    {
        get => SavedReturnToCenter;
        set
        {
            if (SetProperty(ref SavedReturnToCenter, value))
                SettingsChanged();
        }
    }
    public double ReturnSpeed
    {
        get => SavedReturnSpeed;
        set
        {
            if (!double.IsFinite(value) || value <= 0)
                throw new ArgumentOutOfRangeException(nameof(value), "Return speed must be finite and greater than zero.");
            if (SetProperty(ref SavedReturnSpeed, value))
                SettingsChanged();
        }
    }
    public double Minimum
    {
        get => SavedMinimum;
        set
        {
            ValidateRange(value, Maximum);
            if (SetProperty(ref SavedMinimum, value))
                SettingsChanged();
        }
    }
    public double Maximum
    {
        get => SavedMaximum;
        set
        {
            ValidateRange(Minimum, value);
            if (SetProperty(ref SavedMaximum, value))
                SettingsChanged();
        }
    }
    public double NumericValue
    {
        get => _numericValue;
        set
        {
            if (IsAvailable)
                WriteNumber(PropertyName, value);
        }
    }


    public double NumericStep => StepFor(PropertyName);
    protected double StepFor(string name) => VariabeleBinding.TryGet<int>(Variables, name, out _) ? Math.Max(1, (Maximum - Minimum) / 100) : (Maximum - Minimum) / 100;
    protected bool HasIntegerInRange(string name) => !VariabeleBinding.TryGet<int>(Variables, name, out _) ||
        Math.Max(Math.Ceiling(Minimum), int.MinValue) <= Math.Min(Math.Floor(Maximum), int.MaxValue);
    private static void ValidateRange(double min, double max)
    {
        if (!double.IsFinite(min) || !double.IsFinite(max) || min >= max || !double.IsFinite(max - min))
            throw new ArgumentOutOfRangeException(nameof(min), "Range endpoints must be finite and minimum must be less than maximum.");
    }
    protected void WriteNumber(string name, double value, string propertyName = nameof(NumericValue))
    {
        if (!double.IsFinite(value))
        {
            Status = "Input value must be finite.";
            return;
        }
        value = Math.Clamp(value, Minimum, Maximum);
        var failed = false;
        if (VariabeleBinding.TryGet<int>(Variables, name, out _))
        {
            if (!HasIntegerInRange(name))
            {
                RefreshValue();
                return;
            }
            var rounded = Math.Clamp(Math.Round(value), Math.Max(Math.Ceiling(Minimum), int.MinValue), Math.Min(Math.Floor(Maximum), int.MaxValue));
            failed = !VariabeleBinding.TrySet(Variables, name, (int)rounded);
        }
        else if (VariabeleBinding.TryGet<double>(Variables, name, out var current) && double.IsFinite(current))
        {
            failed = !VariabeleBinding.TrySet(Variables, name, value);
        }
        else failed = true;
        RefreshValue();
        if (failed) Status = "The selected numeric property is no longer available.";
        OnPropertyChanged(propertyName);
    }

    protected bool ReadNumber(string name, out double value)
    {
        if (VariabeleBinding.TryGet<double>(Variables, name, out value))
            return double.IsFinite(value);
        if (VariabeleBinding.TryGet<int>(Variables, name, out var integer))
        {
            value = integer;
            return true;
        }
        value = 0;
        return false;
    }
    protected override IEnumerable<string> GetNames() => VariabeleBinding.GetNames<double>(Variables).Concat(VariabeleBinding.GetNames<int>(Variables));
    protected override void SettingsLoaded()
    {
        OnPropertyChanged(nameof(Minimum));
        OnPropertyChanged(nameof(Maximum));
        OnPropertyChanged(nameof(ReturnToCenter));
        OnPropertyChanged(nameof(ReturnSpeed));
        OnPropertyChanged(nameof(Center));
        OnPropertyChanged(nameof(CenterProperty));
        OnPropertyChanged(nameof(ShowScale));
        OnPropertyChanged(nameof(ScaleSteps));
        OnPropertyChanged(nameof(ShowScaleProperty));
        OnPropertyChanged(nameof(ScaleStepsProperty));
    }
    protected virtual bool RefreshAdditionalValues(List<string> errors) => true;
    protected override void RefreshValue()
    {
        var errors = new List<string>();
        var available = !string.IsNullOrEmpty(PropertyName) && ReadNumber(PropertyName, out var value);
        if (available)
        {
            ReadNumber(PropertyName, out var current);
            SetProperty(ref _numericValue, Math.Clamp(current, Minimum, Maximum), nameof(NumericValue));
            if (current < Minimum || current > Maximum)
                errors.Add("Property value is outside the configured range.");
        }
        else
            errors.Add("Select an available finite numeric property.");
        if (available && !HasIntegerInRange(PropertyName))
        {
            available = false;
            errors.Add("The range contains no valid integer for the property.");
        }
        var centerValid = ResolveCenter(Center, CenterProperty, "Center", out var center, errors);
        if (centerValid && SetProperty(ref _effectiveCenter, center, nameof(EffectiveCenter)))
            OnPropertyChanged(nameof(CenterTicks));
        available &= centerValid;
        var showScale = ShowScale;
        if (ShowScaleProperty.Length != 0 && !VariabeleBinding.TryGet<bool>(Variables, ShowScaleProperty, out showScale))
        {
            errors.Add("Scale visibility property must be an available Boolean property.");
            available = false;
        }
        else SetProperty(ref _effectiveShowScale, showScale, nameof(EffectiveShowScale));
        var stepsValid = ResolveScaleSteps(ScaleSteps, ScaleStepsProperty, "Scale steps", out var steps, errors);
        if (stepsValid) SetProperty(ref _effectiveScaleSteps, steps, nameof(EffectiveScaleSteps));
        available &= stepsValid;
        available &= RefreshAdditionalValues(errors);
        OnPropertyChanged(nameof(NumericStep));
        IsAvailable = available;
        Status = string.Join(" ", errors);
    }
}
