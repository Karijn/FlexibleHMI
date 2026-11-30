using System.Globalization;
using PropertyManager.Interfaces;

namespace VUMeter.UI;

internal sealed partial class OscilloscopeViewModel
{
    private bool _showScale = true;
    private string _showScaleProperty = "";
    private int _horizontalDivisions = 10;
    private int _verticalDivisions = 8;
    private string _horizontalDivisionsProperty = "";
    private string _verticalDivisionsProperty = "";
    private string _horizontalDivisionsError = "";
    private string _verticalDivisionsError = "";

    public bool ShowScale { get => _showScale; set { if (SetProperty(ref _showScale, value)) { NotifyScale(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public string ShowScaleProperty { get => _showScaleProperty; set { if (SetProperty(ref _showScaleProperty, value?.Trim() ?? "")) { NotifyScale(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public bool EffectiveShowScale => ShowScaleProperty.Length == 0 ? ShowScale : PropertyBinding.TryGet<bool>(_variables, ShowScaleProperty, out var value) && value;
    public string ShowScaleStatus => ShowScaleProperty.Length != 0 && !PropertyBinding.TryGet<bool>(_variables, ShowScaleProperty, out _) ? $"Property '{ShowScaleProperty}' must be an available Boolean; scale is hidden." : "";

    public int HorizontalDivisions { get => _horizontalDivisions; set => SetDivisions(value, true); }
    public int VerticalDivisions { get => _verticalDivisions; set => SetDivisions(value, false); }
    public string HorizontalDivisionsProperty { get => _horizontalDivisionsProperty; set { if (SetProperty(ref _horizontalDivisionsProperty, value?.Trim() ?? "")) { NotifyScale(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public string VerticalDivisionsProperty { get => _verticalDivisionsProperty; set { if (SetProperty(ref _verticalDivisionsProperty, value?.Trim() ?? "")) { NotifyScale(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public string HorizontalDivisionsText { get => HorizontalDivisions.ToString(CultureInfo.CurrentCulture); set => SetDivisionsText(value, true); }
    public string VerticalDivisionsText { get => VerticalDivisions.ToString(CultureInfo.CurrentCulture); set => SetDivisionsText(value, false); }
    public int EffectiveHorizontalDivisions => ResolveDivisions(HorizontalDivisionsProperty, HorizontalDivisions, out _);
    public int EffectiveVerticalDivisions => ResolveDivisions(VerticalDivisionsProperty, VerticalDivisions, out _);
    public string HorizontalDivisionsStatus { get { ResolveDivisions(HorizontalDivisionsProperty, HorizontalDivisions, out var error); return HorizontalDivisionsProperty.Length == 0 ? _horizontalDivisionsError : error; } }
    public string VerticalDivisionsStatus { get { ResolveDivisions(VerticalDivisionsProperty, VerticalDivisions, out var error); return VerticalDivisionsProperty.Length == 0 ? _verticalDivisionsError : error; } }

    private static bool ValidDivisions(int value) => value is >= 1 and <= 50;
    private void SetDivisions(int value, bool horizontal)
    {
        if (!ValidDivisions(value)) throw new ArgumentOutOfRangeException(nameof(value), "Divisions must be between 1 and 50.");
        var changed = horizontal ? SetProperty(ref _horizontalDivisions, value, nameof(HorizontalDivisions)) : SetProperty(ref _verticalDivisions, value, nameof(VerticalDivisions));
        if (!changed) return;
        OnPropertyChanged(horizontal ? nameof(HorizontalDivisionsText) : nameof(VerticalDivisionsText));
        NotifyScale();
        DocumentDataChanged?.Invoke(this, EventArgs.Empty);
    }
    private void SetDivisionsText(string? text, bool horizontal)
    {
        var valid = int.TryParse(text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var value) && ValidDivisions(value);
        var error = valid ? "" : "Enter a whole number between 1 and 50.";
        if (horizontal) { _horizontalDivisionsError = error; if (valid) HorizontalDivisions = value; OnPropertyChanged(nameof(HorizontalDivisionsStatus)); }
        else { _verticalDivisionsError = error; if (valid) VerticalDivisions = value; OnPropertyChanged(nameof(VerticalDivisionsStatus)); }
    }
    private int ResolveDivisions(string property, int direct, out string error)
    {
        error = "";
        if (property.Length == 0) return direct;
        var value = Number(property);
        if (value is double number && number >= 1 && number <= 50 && Math.Truncate(number) == number) return (int)number;
        error = $"Property '{property}' must be a whole number between 1 and 50; using the direct division count.";
        return direct;
    }
    private void NotifyScale()
    {
        if (_sweepSettings is { } settings && settings.Divisions != EffectiveHorizontalDivisions) ResetSweep();
        OnPropertyChanged(nameof(EffectiveShowScale)); OnPropertyChanged(nameof(ShowScaleStatus));
        OnPropertyChanged(nameof(EffectiveHorizontalDivisions)); OnPropertyChanged(nameof(EffectiveVerticalDivisions));
        OnPropertyChanged(nameof(HorizontalDivisionsStatus)); OnPropertyChanged(nameof(VerticalDivisionsStatus));
        PlotChanged?.Invoke(this, EventArgs.Empty);
    }
}
