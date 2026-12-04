using CommunityToolkit.Mvvm.ComponentModel;
using VariabeleManager.Interfaces;
using System.Globalization;
using System.IO;
using System.Windows;

namespace Containers.UI;

internal sealed class GridColorSource : ObservableObject
{
    private readonly IVariableHandler _variables;
    private readonly Action _changed;
    private readonly string _defaultValue;
    private string _value, _propertyName = "";

    public GridColorSource(IVariableHandler variables, string defaultValue, Action changed)
    {
        _variables = variables; _defaultValue = _value = defaultValue; _changed = changed;
    }
    public string Value
    {
        get => _value;
        set { if (!ColorValue.TryParse(value, out _)) throw new ArgumentException("Invalid color.", nameof(value)); if (SetProperty(ref _value, value)) { NotifyResolved(); _changed(); } }
    }
    public string PropertyName { get => _propertyName; set { if (SetProperty(ref _propertyName, value?.Trim() ?? "")) { NotifyResolved(); _changed(); } } }
    public string Effective => PropertyName.Length != 0 && VariabeleBinding.TryGet<System.Drawing.Color>(_variables, PropertyName, out var color) ? ColorValue.Format(color) : Value;
    public string Status => PropertyName.Length != 0 && !VariabeleBinding.TryGet<System.Drawing.Color>(_variables, PropertyName, out _) ? $"Property '{PropertyName}' must be an available Color; using the direct color." : "";
    public void NotifyResolved() { OnPropertyChanged(nameof(Effective)); OnPropertyChanged(nameof(Status)); }
    public GridColorSettings Save() => new(Value, PropertyName);
    public static bool IsValid(GridColorSettings? settings) => settings is null || (settings.PropertyName is not null && ColorValue.TryParse(settings.Value, out _));
    public void Load(GridColorSettings? settings)
    {
        if (!IsValid(settings)) throw new InvalidDataException("Invalid grid color settings.");
        Value = settings?.Value ?? _defaultValue; PropertyName = settings?.PropertyName ?? ""; NotifyResolved();
    }
}

internal sealed record GridColorSettings(string Value, string PropertyName = "");

internal sealed class GridLengthSource : ObservableObject
{
    private readonly IVariableHandler _variables;
    private readonly Action _changed;
    private readonly string _label;
    private double _value;
    private string _propertyName = "", _inputError = "";

    public GridLengthSource(IVariableHandler variables, string label, Action changed) { _variables = variables; _label = label; _changed = changed; }
    private static bool Valid(double value) => double.IsFinite(value) && value is >= 0 and <= 1000;
    public double Value
    {
        get => _value;
        set { if (!Valid(value)) throw new ArgumentOutOfRangeException(nameof(value), $"{_label} must be between 0 and 1000."); if (SetProperty(ref _value, value)) { OnPropertyChanged(nameof(Text)); NotifyResolved(); _changed(); } }
    }
    public string PropertyName { get => _propertyName; set { if (SetProperty(ref _propertyName, value?.Trim() ?? "")) { NotifyResolved(); _changed(); } } }
    public string Text
    {
        get => Value.ToString("R", CultureInfo.CurrentCulture);
        set { var valid = double.TryParse(value, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out var number) && Valid(number); _inputError = valid ? "" : $"Enter a finite {_label} between 0 and 1000."; if (valid) Value = number; OnPropertyChanged(nameof(Status)); }
    }
    private double Resolve(out string error)
    {
        error = "";
        if (PropertyName.Length == 0) return Value;
        if (VariabeleBinding.TryGet<double>(_variables, PropertyName, out var number) && Valid(number)) return number;
        if (VariabeleBinding.TryGet<int>(_variables, PropertyName, out var integer) && Valid(integer)) return integer;
        error = $"Property '{PropertyName}' must be an available number between 0 and 1000; using the direct {_label}.";
        return Value;
    }
    public double Effective => Resolve(out _);
    public Thickness Thickness => new(Effective);
    public CornerRadius Radius => new(Effective);
    public string Status { get { Resolve(out var error); return PropertyName.Length == 0 ? _inputError : error; } }
    public void NotifyResolved() { OnPropertyChanged(nameof(Effective)); OnPropertyChanged(nameof(Thickness)); OnPropertyChanged(nameof(Radius)); OnPropertyChanged(nameof(Status)); }
    public GridLengthSettings Save() => new(Value, PropertyName);
    public static bool IsValid(GridLengthSettings? settings) => settings is null || (settings.PropertyName is not null && Valid(settings.Value));
    public void Load(GridLengthSettings? settings)
    {
        if (!IsValid(settings)) throw new InvalidDataException($"Invalid grid {_label} settings.");
        Value = settings?.Value ?? 0; PropertyName = settings?.PropertyName ?? ""; _inputError = ""; OnPropertyChanged(nameof(Text)); NotifyResolved();
    }
}

internal sealed record GridLengthSettings(double Value, string PropertyName = "");
