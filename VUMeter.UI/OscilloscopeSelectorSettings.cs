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
    private string _speedError = "", _levelError = "";
    private double? _directTrigger;

    public string SpeedText { get => ScopeNumberText.Format(Speed); set { _speedError = ScopeNumberText.TryParse(value, ValidSpeed, out var number) ? "" : "Enter a speed between 0.02 and 6."; if (_speedError.Length == 0) Speed = number; OnPropertyChanged(nameof(SpeedInputStatus)); } }
    public string SpeedInputStatus => SpeedProperty.Length == 0 ? _speedError : "";
    public string TriggerLevelText { get => ScopeNumberText.Format(TriggerLevel); set { _levelError = ScopeNumberText.TryParse(value, ValidLevel, out var number) ? "" : "Enter a finite level between -1e12 and 1e12."; if (_levelError.Length == 0) TriggerLevel = number; OnPropertyChanged(nameof(TriggerLevelInputStatus)); } }
    public string TriggerLevelInputStatus => TriggerLevelProperty.Length == 0 ? _levelError : "";
    public double? DirectTrigger { get => _directTrigger; set { if (value is double number && !double.IsFinite(number)) throw new ArgumentOutOfRangeException(nameof(value)); if (SetProperty(ref _directTrigger, value)) SettingsChanged(); } }

}
