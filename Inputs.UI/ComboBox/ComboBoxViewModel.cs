using VariabeleManager.Interfaces;
using System.ComponentModel;

namespace Inputs.UI;

internal sealed class ComboBoxViewModel : ChoiceInputViewModel, IInputSizeSettings
{
    public ComboBoxViewModel(IVariableHandler variables) : base(variables, "Combo box") => InitializeInput();
    public override string Kind => "input-combobox";
    public double ComboBoxWidth
    {
        get => SavedComboBoxWidth;
        set => SetSize(value, EffectiveKeepAspectRatio ? ComboBoxHeight * (value / ComboBoxWidth) : ComboBoxHeight);
    }
    public double ComboBoxHeight
    {
        get => SavedComboBoxHeight;
        set
        {
            if (KeepDefaultHeight && value != ComboBoxHeight)
                throw new InvalidOperationException("Disable default height before changing the combo box height.");
            SetSize(EffectiveKeepAspectRatio ? ComboBoxWidth * (value / ComboBoxHeight) : ComboBoxWidth, value);
        }
    }
    public bool KeepAspectRatio
    {
        get => SavedComboBoxKeepAspectRatio;
        set
        {
            if (SetProperty(ref SavedComboBoxKeepAspectRatio, value))
            {
                OnPropertyChanged(nameof(EffectiveKeepAspectRatio));
                SettingsChanged();
            }
        }
    }
    public bool KeepDefaultHeight
    {
        get => SavedComboBoxKeepDefaultHeight;
        set
        {
            if (SetProperty(ref SavedComboBoxKeepDefaultHeight, value))
            {
                OnPropertyChanged(nameof(EffectiveComboBoxHeight));
                OnPropertyChanged(nameof(EffectiveKeepAspectRatio));
                OnPropertyChanged(nameof(CanResizeHeight));
                SettingsChanged();
            }
        }
    }
    [Browsable(false)] public double EffectiveComboBoxHeight => KeepDefaultHeight ? 24 : ComboBoxHeight;
    [Browsable(false)] public bool EffectiveKeepAspectRatio => !KeepDefaultHeight && KeepAspectRatio;
    [Browsable(false)] public bool CanResizeHeight => !KeepDefaultHeight;
    double IInputSizeSettings.InputWidth => ComboBoxWidth;
    double IInputSizeSettings.InputHeight => EffectiveComboBoxHeight;
    bool IInputSizeSettings.KeepAspectRatio => EffectiveKeepAspectRatio;
    void IInputSizeSettings.SetSize(double width, double height) => SetSize(width, KeepDefaultHeight ? ComboBoxHeight : height);
    private void SetSize(double width, double height)
    {
        if (!double.IsFinite(width) || !double.IsFinite(height) || width < 1 || width > 10000 || height < 1 || height > 10000)
            throw new ArgumentOutOfRangeException(nameof(width), "Combo box dimensions must be between 1 and 10000 device-independent pixels.");
        if (SavedComboBoxWidth == width && SavedComboBoxHeight == height) return;
        SavedComboBoxWidth = width;
        SavedComboBoxHeight = height;
        OnPropertyChanged(nameof(ComboBoxWidth));
        OnPropertyChanged(nameof(ComboBoxHeight));
        OnPropertyChanged(nameof(EffectiveComboBoxHeight));
        SettingsChanged();
    }
    protected override void SettingsLoaded()
    {
        base.SettingsLoaded();
        OnPropertyChanged(nameof(ComboBoxWidth));
        OnPropertyChanged(nameof(ComboBoxHeight));
        OnPropertyChanged(nameof(KeepAspectRatio));
        OnPropertyChanged(nameof(KeepDefaultHeight));
        OnPropertyChanged(nameof(EffectiveComboBoxHeight));
        OnPropertyChanged(nameof(EffectiveKeepAspectRatio));
        OnPropertyChanged(nameof(CanResizeHeight));
    }
    protected override InputViewModelBase CreateCopy() => new ComboBoxViewModel(Variables);
}
