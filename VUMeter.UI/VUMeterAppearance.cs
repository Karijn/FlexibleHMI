using CommunityToolkit.Mvvm.ComponentModel;
using VariabeleManager.Interfaces;
using System.Globalization;
using System.IO;

namespace VUMeter.UI;

internal sealed class MeterColorSource : ObservableObject
{
    private readonly IVariableHandler _variables;
    private readonly Action _changed;
    private readonly string _defaultValue;
    private string _value;
    private string _propertyName = "";

    public MeterColorSource(IVariableHandler variables, string value, Action changed)
    {
        _variables = variables;
        _defaultValue = value;
        _value = value;
        _changed = changed;
    }

    public string Value
    {
        get => _value;
        set
        {
            if (!ColorValue.TryParse(value, out _)) throw new ArgumentException("Invalid color.", nameof(value));
            if (SetProperty(ref _value, value)) { NotifyResolved(); _changed(); }
        }
    }
    public string PropertyName
    {
        get => _propertyName;
        set { if (SetProperty(ref _propertyName, value?.Trim() ?? "")) { NotifyResolved(); _changed(); } }
    }
    public string Effective
    {
        get
        {
            if (PropertyName.Length != 0 && VariabeleBinding.TryGet<System.Drawing.Color>(_variables, PropertyName, out var color))
                return ColorValue.Format(color);
            return Value;
        }
    }
    public string Status => PropertyName.Length != 0 && !VariabeleBinding.TryGet<System.Drawing.Color>(_variables, PropertyName, out _)
        ? $"Property '{PropertyName}' must be an available Color; using the direct color." : "";
    public void NotifyResolved() { OnPropertyChanged(nameof(Effective)); OnPropertyChanged(nameof(Status)); }
    public MeterColorSettings Save() => new(Value, PropertyName);
    public static bool IsValid(MeterColorSettings? settings) => settings is null || (settings.PropertyName is not null && ColorValue.TryParse(settings.Value, out _));
    public void Load(MeterColorSettings? settings)
    {
        if (settings is null) { Value = _defaultValue; PropertyName = ""; return; }
        if (!IsValid(settings)) throw new InvalidDataException("Invalid VU meter color settings.");
        Value = settings.Value;
        PropertyName = settings.PropertyName;
    }
}

internal sealed record MeterColorSettings(string Value, string PropertyName = "");

internal sealed partial class VUMeterViewModel
{
    private bool _showScale = true;
    private string _showScaleProperty = "";
    private int _scaleSteps = 20;
    private string _scaleStepsProperty = "";
    private string _scaleStepsInputError = "";

    public MeterColorSource ScaleColor { get; private set; } = null!;
    public MeterColorSource TextColor { get; private set; } = null!;
    private IEnumerable<MeterColorSource> ColorSources => [ScaleColor, TextColor];
    private void InitializeAppearance()
    {
        ScaleColor = new(_variables, "Black", RaiseDocumentDataChanged);
        TextColor = new(_variables, "Black", RaiseDocumentDataChanged);
    }
    public bool ShowScale { get => _showScale; set { if (SetProperty(ref _showScale, value)) { NotifyScale(); RaiseDocumentDataChanged(); } } }
    public string ShowScaleProperty { get => _showScaleProperty; set { if (SetProperty(ref _showScaleProperty, value?.Trim() ?? "")) { NotifyScale(); RaiseDocumentDataChanged(); } } }
    public int ScaleSteps
    {
        get => _scaleSteps;
        set
        {
            if (value is < 1 or > 50) throw new ArgumentOutOfRangeException(nameof(value));
            if (SetProperty(ref _scaleSteps, value)) { OnPropertyChanged(nameof(ScaleStepsText)); NotifyScale(); RaiseDocumentDataChanged(); }
        }
    }
    public string ScaleStepsProperty { get => _scaleStepsProperty; set { if (SetProperty(ref _scaleStepsProperty, value?.Trim() ?? "")) { NotifyScale(); RaiseDocumentDataChanged(); } } }
    public string ScaleStepsText
    {
        get => ScaleSteps.ToString(CultureInfo.CurrentCulture);
        set
        {
            _scaleStepsInputError = "";
            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.CurrentCulture, out var steps) && steps is >= 1 and <= 50) ScaleSteps = steps;
            else _scaleStepsInputError = "Enter a whole number between 1 and 50.";
            OnPropertyChanged(nameof(ScaleStepsStatus));
        }
    }
    public bool EffectiveShowScale => string.IsNullOrEmpty(ShowScaleProperty) ? ShowScale : VariabeleBinding.TryGet<bool>(_variables, ShowScaleProperty, out var value) && value;
    public string ShowScaleStatus => ShowScaleProperty.Length != 0 && !VariabeleBinding.TryGet<bool>(_variables, ShowScaleProperty, out _) ? $"Property '{ShowScaleProperty}' must be an available Boolean; scale is hidden." : "";
    private bool TryGetScaleSteps(out int steps)
    {
        steps = ScaleSteps;
        if (ScaleStepsProperty.Length == 0) return true;
        if (VariabeleBinding.TryGet<int>(_variables, ScaleStepsProperty, out var integer) && integer is >= 1 and <= 50) { steps = integer; return true; }
        if (VariabeleBinding.TryGet<double>(_variables, ScaleStepsProperty, out var number) && double.IsFinite(number) && number >= 1 && number <= 50 && Math.Truncate(number) == number) { steps = (int)number; return true; }
        return false;
    }
    public int EffectiveScaleSteps { get { TryGetScaleSteps(out var steps); return steps; } }
    public string ScaleStepsStatus => ScaleStepsProperty.Length == 0 ? _scaleStepsInputError : TryGetScaleSteps(out _) ? "" : $"Property '{ScaleStepsProperty}' must be a whole number between 1 and 50; using the direct step count.";
    private void NotifyScale()
    {
        OnPropertyChanged(nameof(EffectiveShowScale));
        OnPropertyChanged(nameof(ShowScaleStatus));
        OnPropertyChanged(nameof(EffectiveScaleSteps));
        OnPropertyChanged(nameof(ScaleStepsStatus));
    }
}
