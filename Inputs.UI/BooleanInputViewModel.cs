using VariabeleManager.Interfaces;

namespace Inputs.UI;

internal abstract class BooleanInputViewModel(IVariableHandler variables, string title) : InputViewModelBase(variables, title)
{
    private bool _booleanValue;
    public bool BooleanValue
    {
        get => _booleanValue;
        set
        {
            if (!IsAvailable)
                return;
            var failed = VariabeleBinding.TryGet<bool>(Variables, PropertyName, out var current) && current != value && !VariabeleBinding.TrySet(Variables, PropertyName, value);
            RefreshValue();
            if (failed) Status = "The selected Boolean property is no longer available.";
            OnPropertyChanged(nameof(BooleanValue));
        }
    }

    public string OnOffLabel => BooleanValue ? "ON" : "OFF";
    protected override IEnumerable<string> GetNames() => VariabeleBinding.GetNames<bool>(Variables);
    protected override void RefreshValue()
    {
        var available = !string.IsNullOrEmpty(PropertyName) && VariabeleBinding.TryGet<bool>(Variables, PropertyName, out _);
        if (available)
        {
            VariabeleBinding.TryGet<bool>(Variables, PropertyName, out var current);
            SetProperty(ref _booleanValue, current, nameof(BooleanValue));
            OnPropertyChanged(nameof(OnOffLabel));
        }
        IsAvailable = available;
        Status = available ? "" : "Select an available Boolean property.";
    }
}
