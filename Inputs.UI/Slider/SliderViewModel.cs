using VariabeleManager.Interfaces;

namespace Inputs.UI.Slider;

internal sealed class SliderViewModel : NumericInputViewModel, IInputSizeSettings
{
    public SliderViewModel(IVariableHandler variables) : base(variables, "Slider") => InitializeInput();
    public override string Kind => "input-slider";
    public bool IsVertical
    {
        get => SavedSliderVertical;
        set
        {
            if (SetProperty(ref SavedSliderVertical, value))
            {
                OnPropertyChanged(nameof(SliderWidth));
                OnPropertyChanged(nameof(SliderHeight));
                SettingsChanged();
            }
        }
    }
    public double SliderWidth
    {
        get => IsVertical ? SavedSliderThickness : SavedSliderLength;
        set => SetSize(value, KeepAspectRatio ? SliderHeight * (value / SliderWidth) : SliderHeight);
    }
    public double SliderHeight
    {
        get => IsVertical ? SavedSliderLength : SavedSliderThickness;
        set => SetSize(KeepAspectRatio ? SliderWidth * (value / SliderHeight) : SliderWidth, value);
    }
    public bool KeepAspectRatio
    {
        get => SavedSliderKeepAspectRatio;
        set { if (SetProperty(ref SavedSliderKeepAspectRatio, value)) SettingsChanged(); }
    }
    double IInputSizeSettings.InputWidth => SliderWidth;
    double IInputSizeSettings.InputHeight => SliderHeight;
    void IInputSizeSettings.SetSize(double width, double height) => SetSize(width, height);
    internal void SetSize(double width, double height)
    {
        if (!double.IsFinite(width) || !double.IsFinite(height) || width < 1 || width > 10000 || height < 1 || height > 10000)
            throw new ArgumentOutOfRangeException(nameof(width), "Slider dimensions must be between 1 and 10000 device-independent pixels.");
        var length = IsVertical ? height : width;
        var thickness = IsVertical ? width : height;
        if (SavedSliderLength == length && SavedSliderThickness == thickness) return;
        SavedSliderLength = length;
        SavedSliderThickness = thickness;
        OnPropertyChanged(nameof(SliderWidth));
        OnPropertyChanged(nameof(SliderHeight));
        SettingsChanged();
    }
    protected override void SettingsLoaded()
    {
        base.SettingsLoaded();
        OnPropertyChanged(nameof(IsVertical));
        OnPropertyChanged(nameof(SliderWidth));
        OnPropertyChanged(nameof(SliderHeight));
        OnPropertyChanged(nameof(KeepAspectRatio));
    }
    protected override InputViewModelBase CreateCopy() => new SliderViewModel(Variables);
}
