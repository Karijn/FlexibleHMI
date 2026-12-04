using CommunityToolkit.Mvvm.ComponentModel;
using VariabeleManager.Interfaces;
using System.Globalization;

namespace VUMeter.UI;

/// <summary>Optional name, offset and amplitude of one LED bar column; each can come from a property.</summary>
internal sealed class LedBarColumnExtras : ObservableObject
{
    private readonly IVariableHandler _variables;
    private readonly Action _changed;
    private string _name = "", _nameProperty = "", _offsetProperty = "", _amplitudeProperty = "", _offsetError = "", _amplitudeError = "";
    private double _offset, _amplitude = 1;

    public LedBarColumnExtras(IVariableHandler variables, Action changed) { _variables = variables; _changed = changed; }

    public string Name { get => _name; set { if (SetProperty(ref _name, value ?? "")) { NotifyName(); _changed(); } } }
    public string NameProperty { get => _nameProperty; set { if (SetProperty(ref _nameProperty, value?.Trim() ?? "")) { NotifyName(); _changed(); } } }
    public string OffsetProperty { get => _offsetProperty; set { if (SetProperty(ref _offsetProperty, value?.Trim() ?? "")) { NotifyOffset(); _changed(); } } }
    public string AmplitudeProperty { get => _amplitudeProperty; set { if (SetProperty(ref _amplitudeProperty, value?.Trim() ?? "")) { NotifyAmplitude(); _changed(); } } }

    public double Offset
    {
        get => _offset;
        set
        {
            if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value), "The offset must be finite.");
            if (SetProperty(ref _offset, value)) { OnPropertyChanged(nameof(OffsetText)); NotifyOffset(); _changed(); }
        }
    }

    public double Amplitude
    {
        get => _amplitude;
        set
        {
            if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value), "The amplitude must be finite.");
            if (SetProperty(ref _amplitude, value)) { OnPropertyChanged(nameof(AmplitudeText)); NotifyAmplitude(); _changed(); }
        }
    }

    public string OffsetText
    {
        get => _offset.ToString("R", CultureInfo.CurrentCulture);
        set
        {
            if (ScopeNumberText.TryParse(value, double.IsFinite, out var number)) { _offsetError = ""; Offset = number; }
            else _offsetError = "Enter a finite number.";
            OnPropertyChanged(nameof(OffsetStatus));
        }
    }

    public string AmplitudeText
    {
        get => _amplitude.ToString("R", CultureInfo.CurrentCulture);
        set
        {
            if (ScopeNumberText.TryParse(value, double.IsFinite, out var number)) { _amplitudeError = ""; Amplitude = number; }
            else _amplitudeError = "Enter a finite number.";
            OnPropertyChanged(nameof(AmplitudeStatus));
        }
    }

    public string EffectiveName => NameProperty.Length > 0 && VariabeleBinding.TryGet<string>(_variables, NameProperty, out var text) && text is not null ? text : Name;
    public double EffectiveOffset => TryNumber(OffsetProperty, out var value) ? value : Offset;
    public double EffectiveAmplitude => TryNumber(AmplitudeProperty, out var value) ? value : Amplitude;

    public string NameStatus => NameProperty.Length > 0 && !VariabeleBinding.TryGet<string>(_variables, NameProperty, out _) ? $"Property '{NameProperty}' must be an available string; using the direct name." : "";
    public string OffsetStatus => OffsetProperty.Length == 0 ? _offsetError : TryNumber(OffsetProperty, out _) ? "" : $"Property '{OffsetProperty}' must be a finite number; using the direct offset.";
    public string AmplitudeStatus => AmplitudeProperty.Length == 0 ? _amplitudeError : TryNumber(AmplitudeProperty, out _) ? "" : $"Property '{AmplitudeProperty}' must be a finite number; using the direct amplitude.";

    public bool IsDefault => Name.Length == 0 && NameProperty.Length == 0 && OffsetProperty.Length == 0 && AmplitudeProperty.Length == 0 && Offset == 0 && Amplitude == 1;
    public bool IsAffected(string changedName) => VariabeleBinding.IsAffected(NameProperty, changedName) || VariabeleBinding.IsAffected(OffsetProperty, changedName) || VariabeleBinding.IsAffected(AmplitudeProperty, changedName);
    public bool IsValueAffected(string changedName) => VariabeleBinding.IsAffected(OffsetProperty, changedName) || VariabeleBinding.IsAffected(AmplitudeProperty, changedName);
    public bool IsNameAffected(string changedName) => VariabeleBinding.IsAffected(NameProperty, changedName);

    public IEnumerable<(string Property, string Label)> References => [(NameProperty, "name"), (OffsetProperty, "offset"), (AmplitudeProperty, "amplitude")];

    public void NotifyResolved() { NotifyName(); NotifyOffset(); NotifyAmplitude(); }
    private void NotifyName() { OnPropertyChanged(nameof(EffectiveName)); OnPropertyChanged(nameof(NameStatus)); }
    private void NotifyOffset() { OnPropertyChanged(nameof(EffectiveOffset)); OnPropertyChanged(nameof(OffsetStatus)); }
    private void NotifyAmplitude() { OnPropertyChanged(nameof(EffectiveAmplitude)); OnPropertyChanged(nameof(AmplitudeStatus)); }

    private bool TryNumber(string property, out double value)
    {
        value = 0;
        if (property.Length == 0) return false;
        if (VariabeleBinding.TryGet<double>(_variables, property, out var number) && double.IsFinite(number)) { value = number; return true; }
        if (VariabeleBinding.TryGet<int>(_variables, property, out var integer)) { value = integer; return true; }
        return false;
    }
}
