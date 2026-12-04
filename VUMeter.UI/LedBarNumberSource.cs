using CommunityToolkit.Mvvm.ComponentModel;
using VariabeleManager.Interfaces;
using System.Globalization;

namespace VUMeter.UI;

internal sealed class LedBarNumberSource : ObservableObject
{
    private readonly IVariableHandler _variables;
    private readonly Func<double> _direct;
    private readonly Action<double> _setDirect;
    private readonly Func<double, bool> _valid;
    private readonly Action _sourceChanged;
    private readonly string _requirement;
    private string _propertyName = "", _inputError = "";

    public LedBarNumberSource(IVariableHandler variables, Func<double> direct, Action<double> setDirect, Func<double, bool> valid, string requirement, Action sourceChanged)
    {
        _variables = variables; _direct = direct; _setDirect = setDirect; _valid = valid; _requirement = requirement; _sourceChanged = sourceChanged;
    }
    public string PropertyName
    {
        get => _propertyName;
        set { if (SetProperty(ref _propertyName, value?.Trim() ?? "")) { NotifyResolved(); _sourceChanged(); } }
    }
    public string Text
    {
        get => _direct().ToString("R", CultureInfo.CurrentCulture);
        set
        {
            var valid = ScopeNumberText.TryParse(value, _valid, out var number);
            _inputError = valid ? "" : $"Enter {_requirement}.";
            if (valid)
            {
                try { _setDirect(number); }
                catch (ArgumentOutOfRangeException) { _inputError = "The aspect-locked size must remain between 1 and 10000."; }
            }
            OnPropertyChanged(nameof(Status));
        }
    }
    private bool TryBound(out double number)
    {
        if (VariabeleBinding.TryGet<double>(_variables, PropertyName, out number) && _valid(number)) return true;
        if (VariabeleBinding.TryGet<int>(_variables, PropertyName, out var integer) && _valid(integer)) { number = integer; return true; }
        number = _direct(); return false;
    }
    public double Effective => PropertyName.Length != 0 && TryBound(out var value) ? value : _direct();
    public string Status => PropertyName.Length == 0 ? _inputError : TryBound(out _) ? "" : $"Property '{PropertyName}' must be {_requirement}; using the direct value.";
    public void NotifyText() => OnPropertyChanged(nameof(Text));
    public void NotifyResolved() { OnPropertyChanged(nameof(Effective)); OnPropertyChanged(nameof(Status)); }
    public void ResetInputError() { _inputError = ""; NotifyText(); NotifyResolved(); }
}
