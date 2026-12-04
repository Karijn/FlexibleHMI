using VariabeleManager.Interfaces;

namespace Inputs.UI.OnOffButton;

internal sealed class OnOffButtonViewModel : BooleanInputViewModel, IInputSizeSettings
{
    public OnOffButtonViewModel(IVariableHandler variables) : base(variables, "On-off button") => InitializeInput();
    public override string Kind => "input-onoff";
    public double OnOffButtonWidth
    {
        get => SavedOnOffButtonWidth;
        set => SetSize(value, KeepAspectRatio ? OnOffButtonHeight * (value / OnOffButtonWidth) : OnOffButtonHeight);
    }
    public double OnOffButtonHeight
    {
        get => SavedOnOffButtonHeight;
        set => SetSize(KeepAspectRatio ? OnOffButtonWidth * (value / OnOffButtonHeight) : OnOffButtonWidth, value);
    }
    public bool KeepAspectRatio
    {
        get => SavedOnOffButtonKeepAspectRatio;
        set { if (SetProperty(ref SavedOnOffButtonKeepAspectRatio, value)) SettingsChanged(); }
    }
    double IInputSizeSettings.InputWidth => OnOffButtonWidth;
    double IInputSizeSettings.InputHeight => OnOffButtonHeight;
    void IInputSizeSettings.SetSize(double width, double height) => SetSize(width, height);
    private void SetSize(double width, double height)
    {
        if (!double.IsFinite(width) || !double.IsFinite(height) || width < 1 || width > 10000 || height < 1 || height > 10000)
            throw new ArgumentOutOfRangeException(nameof(width), "On-off button dimensions must be between 1 and 10000 device-independent pixels.");
        if (SavedOnOffButtonWidth == width && SavedOnOffButtonHeight == height) return;
        SavedOnOffButtonWidth = width;
        SavedOnOffButtonHeight = height;
        OnPropertyChanged(nameof(OnOffButtonWidth));
        OnPropertyChanged(nameof(OnOffButtonHeight));
        SettingsChanged();
    }
    protected override void SettingsLoaded()
    {
        base.SettingsLoaded();
        OnPropertyChanged(nameof(OnOffButtonWidth));
        OnPropertyChanged(nameof(OnOffButtonHeight));
        OnPropertyChanged(nameof(KeepAspectRatio));
    }
    protected override InputViewModelBase CreateCopy() => new OnOffButtonViewModel(Variables);
}
