using VariabeleManager.Interfaces;

namespace Inputs.UI;

internal sealed class RadioButtonSetViewModel : ChoiceInputViewModel, IInputSizeSettings
{
    public RadioButtonSetViewModel(IVariableHandler variables) : base(variables, "Radio button set") => InitializeInput();
    public override string Kind => "input-radiobuttonset";
    public double RadioButtonSetWidth
    {
        get => SavedRadioButtonSetWidth;
        set => SetSize(value, KeepAspectRatio ? RadioButtonSetHeight * (value / RadioButtonSetWidth) : RadioButtonSetHeight);
    }
    public double RadioButtonSetHeight
    {
        get => SavedRadioButtonSetHeight;
        set => SetSize(KeepAspectRatio ? RadioButtonSetWidth * (value / RadioButtonSetHeight) : RadioButtonSetWidth, value);
    }
    public bool KeepAspectRatio
    {
        get => SavedRadioButtonSetKeepAspectRatio;
        set { if (SetProperty(ref SavedRadioButtonSetKeepAspectRatio, value)) SettingsChanged(); }
    }
    double IInputSizeSettings.InputWidth => RadioButtonSetWidth;
    double IInputSizeSettings.InputHeight => RadioButtonSetHeight;
    void IInputSizeSettings.SetSize(double width, double height) => SetSize(width, height);
    private void SetSize(double width, double height)
    {
        if (!double.IsFinite(width) || !double.IsFinite(height) || width < 1 || width > 10000 || height < 1 || height > 10000)
            throw new ArgumentOutOfRangeException(nameof(width), "Radio button set dimensions must be between 1 and 10000 device-independent pixels.");
        if (SavedRadioButtonSetWidth == width && SavedRadioButtonSetHeight == height) return;
        SavedRadioButtonSetWidth = width;
        SavedRadioButtonSetHeight = height;
        OnPropertyChanged(nameof(RadioButtonSetWidth));
        OnPropertyChanged(nameof(RadioButtonSetHeight));
        SettingsChanged();
    }
    protected override void SettingsLoaded()
    {
        base.SettingsLoaded();
        OnPropertyChanged(nameof(RadioButtonSetWidth));
        OnPropertyChanged(nameof(RadioButtonSetHeight));
        OnPropertyChanged(nameof(KeepAspectRatio));
    }
    protected override InputViewModelBase CreateCopy() => new RadioButtonSetViewModel(Variables);
}
