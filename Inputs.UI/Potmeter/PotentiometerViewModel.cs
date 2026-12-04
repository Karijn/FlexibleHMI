using VariabeleManager.Interfaces;

namespace Inputs.UI.Potmeter;

internal sealed class PotentiometerViewModel : NumericInputViewModel, IInputSizeSettings
{
    public PotentiometerViewModel(IVariableHandler variables) : base(variables, "Potentiometer") => InitializeInput();
    public override string Kind => "input-potentiometer";
    public double PotentiometerWidth
    {
        get => SavedPotentiometerWidth;
        set => SetSize(value, KeepAspectRatio ? PotentiometerHeight * (value / PotentiometerWidth) : PotentiometerHeight);
    }
    public double PotentiometerHeight
    {
        get => SavedPotentiometerHeight;
        set => SetSize(KeepAspectRatio ? PotentiometerWidth * (value / PotentiometerHeight) : PotentiometerWidth, value);
    }
    public bool KeepAspectRatio
    {
        get => SavedPotentiometerKeepAspectRatio;
        set { if (SetProperty(ref SavedPotentiometerKeepAspectRatio, value)) SettingsChanged(); }
    }
    double IInputSizeSettings.InputWidth => PotentiometerWidth;
    double IInputSizeSettings.InputHeight => PotentiometerHeight;
    void IInputSizeSettings.SetSize(double width, double height) => SetSize(width, height);
    private void SetSize(double width, double height)
    {
        if (!double.IsFinite(width) || !double.IsFinite(height) || width < 1 || width > 10000 || height < 1 || height > 10000)
            throw new ArgumentOutOfRangeException(nameof(width), "Potentiometer dimensions must be between 1 and 10000 device-independent pixels.");
        if (SavedPotentiometerWidth == width && SavedPotentiometerHeight == height) return;
        SavedPotentiometerWidth = width;
        SavedPotentiometerHeight = height;
        OnPropertyChanged(nameof(PotentiometerWidth));
        OnPropertyChanged(nameof(PotentiometerHeight));
        SettingsChanged();
    }
    public double MinimumAngle
    {
        get => SavedMinimumAngle;
        set
        {
            ValidateAngles(value, MaximumAngle);
            if (SetProperty(ref SavedMinimumAngle, value))
                SettingsChanged();
        }
    }
    public double MaximumAngle
    {
        get => SavedMaximumAngle;
        set
        {
            ValidateAngles(MinimumAngle, value);
            if (SetProperty(ref SavedMaximumAngle, value))
                SettingsChanged();
        }
    }
    private static void ValidateAngles(double minimum, double maximum)
    {
        if (!PotentiometerControl.IsValidAngleRange(minimum, maximum))
            throw new ArgumentOutOfRangeException(nameof(minimum), "Angles must be between -180 and 180 degrees, with minimum less than maximum and a span below 360 degrees.");
    }
    protected override void SettingsLoaded()
    {
        base.SettingsLoaded();
        OnPropertyChanged(nameof(MinimumAngle));
        OnPropertyChanged(nameof(MaximumAngle));
        OnPropertyChanged(nameof(PotentiometerWidth));
        OnPropertyChanged(nameof(PotentiometerHeight));
        OnPropertyChanged(nameof(KeepAspectRatio));
    }
    protected override InputViewModelBase CreateCopy() => new PotentiometerViewModel(Variables);
}
