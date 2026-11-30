using System.Globalization;

namespace VUMeter.UI;

internal static class ScopeNumberText
{
    public static bool TryParse(string? text, Func<double, bool> valid, out double value) =>
        double.TryParse(text, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out value) && valid(value);
    public static string Format(double value) => value.ToString("R", CultureInfo.CurrentCulture);
}

internal sealed partial class OscilloscopeViewModel
{
    private string _widthProperty = "", _heightProperty = "", _aspectProperty = "";
    private string _widthError = "", _heightError = "", _speedError = "", _levelError = "";
    private double? _directTrigger;

    public string WidthProperty { get => _widthProperty; set { if (SetProperty(ref _widthProperty, value ?? "")) { NotifySize(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public string HeightProperty { get => _heightProperty; set { if (SetProperty(ref _heightProperty, value ?? "")) { NotifySize(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public string AspectProperty { get => _aspectProperty; set { if (SetProperty(ref _aspectProperty, value ?? "")) { NotifySize(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public bool CanResize => WidthProperty.Length == 0 && HeightProperty.Length == 0;
    public bool EffectiveAspectRatio => AspectProperty.Length == 0 ? KeepAspectRatio : Boolean(AspectProperty, KeepAspectRatio) ?? false;
    public string AspectStatus => AspectProperty.Length != 0 && Boolean(AspectProperty, KeepAspectRatio) is null ? $"Property '{AspectProperty}' must be an available Boolean; aspect ratio is unlocked." : "";
    public double EffectiveWidth => ResolveSize(WidthProperty, PlotWidth, out _);
    public double EffectiveHeight => ResolveSize(HeightProperty, PlotHeight, out _);
    public string WidthStatus { get { ResolveSize(WidthProperty, PlotWidth, out var error); return WidthProperty.Length == 0 ? _widthError : error; } }
    public string HeightStatus { get { ResolveSize(HeightProperty, PlotHeight, out var error); return HeightProperty.Length == 0 ? _heightError : error; } }
    public string WidthText { get => ScopeNumberText.Format(PlotWidth); set => SetSizeText(value, true); }
    public string HeightText { get => ScopeNumberText.Format(PlotHeight); set => SetSizeText(value, false); }
    public string SpeedText { get => ScopeNumberText.Format(Speed); set { _speedError = ScopeNumberText.TryParse(value, ValidSpeed, out var number) ? "" : "Enter a speed between 0.02 and 6."; if (_speedError.Length == 0) Speed = number; OnPropertyChanged(nameof(SpeedInputStatus)); } }
    public string SpeedInputStatus => SpeedProperty.Length == 0 ? _speedError : "";
    public string TriggerLevelText { get => ScopeNumberText.Format(TriggerLevel); set { _levelError = ScopeNumberText.TryParse(value, ValidLevel, out var number) ? "" : "Enter a finite level between -1e12 and 1e12."; if (_levelError.Length == 0) TriggerLevel = number; OnPropertyChanged(nameof(TriggerLevelInputStatus)); } }
    public string TriggerLevelInputStatus => TriggerLevelProperty.Length == 0 ? _levelError : "";
    public double? DirectTrigger { get => _directTrigger; set { if (value is double number && !double.IsFinite(number)) throw new ArgumentOutOfRangeException(nameof(value)); if (SetProperty(ref _directTrigger, value)) SettingsChanged(); } }

    private double ResolveSize(string property, double direct, out string error)
    {
        error = "";
        if (property.Length == 0) return direct;
        var value = Number(property);
        if (value is double number && ValidPlotSize(number)) return number;
        error = $"Property '{property}' must be an available size between 1 and 10000; using the direct size.";
        return direct;
    }
    private void SetSizeText(string? text, bool width)
    {
        var error = "";
        if (!ScopeNumberText.TryParse(text, ValidPlotSize, out var number)) error = "Enter a size between 1 and 10000.";
        else
        {
            try { if (width) PlotWidth = number; else PlotHeight = number; }
            catch (ArgumentOutOfRangeException) { error = "The aspect-locked size must remain between 1 and 10000."; }
        }
        if (width) { _widthError = error; OnPropertyChanged(nameof(WidthStatus)); }
        else { _heightError = error; OnPropertyChanged(nameof(HeightStatus)); }
    }
    private void NotifySize()
    {
        OnPropertyChanged(nameof(EffectiveWidth)); OnPropertyChanged(nameof(EffectiveHeight));
        OnPropertyChanged(nameof(EffectiveAspectRatio)); OnPropertyChanged(nameof(AspectStatus));
        OnPropertyChanged(nameof(WidthStatus)); OnPropertyChanged(nameof(HeightStatus)); OnPropertyChanged(nameof(CanResize));
    }
}
