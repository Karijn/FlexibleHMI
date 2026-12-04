using VariabeleManager.Interfaces;

namespace Inputs.UI.CheckBox;

internal sealed class CheckBoxViewModel : BooleanInputViewModel, IInputSizeSettings
{
    public CheckBoxViewModel(IVariableHandler variables) : base(variables, "Check box") => InitializeInput();
    public override string Kind => "input-checkbox";
    public double CheckBoxWidth
    {
        get => SavedCheckBoxWidth;
        set => SetSize(value, KeepAspectRatio ? CheckBoxHeight * (value / CheckBoxWidth) : CheckBoxHeight);
    }
    public double CheckBoxHeight
    {
        get => SavedCheckBoxHeight;
        set => SetSize(KeepAspectRatio ? CheckBoxWidth * (value / CheckBoxHeight) : CheckBoxWidth, value);
    }
    public bool KeepAspectRatio
    {
        get => SavedCheckBoxKeepAspectRatio;
        set { if (SetProperty(ref SavedCheckBoxKeepAspectRatio, value)) SettingsChanged(); }
    }
    double IInputSizeSettings.InputWidth => CheckBoxWidth;
    double IInputSizeSettings.InputHeight => CheckBoxHeight;
    void IInputSizeSettings.SetSize(double width, double height) => SetSize(width, height);
    private void SetSize(double width, double height)
    {
        if (!double.IsFinite(width) || !double.IsFinite(height) || width < 1 || width > 10000 || height < 1 || height > 10000)
            throw new ArgumentOutOfRangeException(nameof(width), "Check box dimensions must be between 1 and 10000 device-independent pixels.");
        if (SavedCheckBoxWidth == width && SavedCheckBoxHeight == height) return;
        SavedCheckBoxWidth = width;
        SavedCheckBoxHeight = height;
        OnPropertyChanged(nameof(CheckBoxWidth));
        OnPropertyChanged(nameof(CheckBoxHeight));
        SettingsChanged();
    }
    protected override void SettingsLoaded()
    {
        base.SettingsLoaded();
        OnPropertyChanged(nameof(CheckBoxWidth));
        OnPropertyChanged(nameof(CheckBoxHeight));
        OnPropertyChanged(nameof(KeepAspectRatio));
    }
    protected override InputViewModelBase CreateCopy() => new CheckBoxViewModel(Variables);
}
