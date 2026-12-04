using CommunityToolkit.Mvvm.ComponentModel;
using VariabeleManager.Interfaces;
using System.Globalization;
using System.Windows;

namespace VUMeter.UI;

internal sealed class BorderWidthSource : ObservableObject
{
    private readonly IVariableHandler _variables;
    private readonly Action _changed;
    private readonly double _defaultValue;
    private double _value;
    private string _propertyName = "";
    private string _inputError = "";

    public BorderWidthSource(IVariableHandler variables, double defaultValue, Action changed)
    {
        _variables = variables;
        _defaultValue = _value = defaultValue;
        _changed = changed;
    }

    public double Value
    {
        get => _value;
        set
        {
            if (!Valid(value)) throw new ArgumentOutOfRangeException(nameof(value), "Border width must be between 0 and 1000.");
            if (SetProperty(ref _value, value)) { OnPropertyChanged(nameof(Text)); NotifyResolved(); _changed(); }
        }
    }
    public string PropertyName
    {
        get => _propertyName;
        set { if (SetProperty(ref _propertyName, value?.Trim() ?? "")) { NotifyResolved(); _changed(); } }
    }
    public string Text
    {
        get => Value.ToString("R", CultureInfo.CurrentCulture);
        set
        {
            var valid = double.TryParse(value, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out var number) && Valid(number);
            _inputError = valid ? "" : "Enter a finite border width between 0 and 1000.";
            if (valid) Value = number;
            OnPropertyChanged(nameof(Status));
        }
    }
    public double Effective => Resolve(out _);
    public Thickness Thickness => new(Effective);
    public string Status { get { Resolve(out var error); return PropertyName.Length == 0 ? _inputError : error; } }
    private double Resolve(out string error)
    {
        error = "";
        if (PropertyName.Length == 0) return Value;
        if (VariabeleBinding.TryGet<double>(_variables, PropertyName, out var number) && Valid(number)) return number;
        if (VariabeleBinding.TryGet<int>(_variables, PropertyName, out var integer) && Valid(integer)) return integer;
        error = $"Property '{PropertyName}' must be an available number between 0 and 1000; using the direct border width.";
        return Value;
    }
    private static bool Valid(double value) => double.IsFinite(value) && value is >= 0 and <= 1000;
    public void NotifyResolved() { OnPropertyChanged(nameof(Effective)); OnPropertyChanged(nameof(Thickness)); OnPropertyChanged(nameof(Status)); }
    public BorderWidthSettings Save() => new(Value, PropertyName);
    public static bool IsValid(BorderWidthSettings? settings) => settings is null || (settings.PropertyName is not null && Valid(settings.Value));
    public void Load(BorderWidthSettings? settings)
    {
        if (!IsValid(settings)) throw new System.IO.InvalidDataException("Invalid border width settings.");
        Value = settings?.Value ?? _defaultValue;
        PropertyName = settings?.PropertyName ?? "";
        _inputError = "";
        OnPropertyChanged(nameof(Text));
        NotifyResolved();
    }
}

internal sealed record BorderWidthSettings(double Value, string PropertyName = "");
