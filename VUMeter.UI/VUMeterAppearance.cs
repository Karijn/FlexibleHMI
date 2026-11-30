using CommunityToolkit.Mvvm.ComponentModel;
using PropertyManager.Interfaces;
using System.Globalization;
using System.IO;

namespace VUMeter.UI;

internal sealed class MeterColorSource : ObservableObject
{
    private readonly IVariableHandler _variables;
    private readonly Action _changed;
    private readonly string _defaultValue;
    private string _value;
    private string _propertyName = "";

    public MeterColorSource(IVariableHandler variables, string value, Action changed)
    {
        _variables = variables;
        _defaultValue = value;
        _value = value;
        _changed = changed;
    }

    public string Value
    {
        get => _value;
        set
        {
            if (!ColorValue.TryParse(value, out _)) throw new ArgumentException("Invalid color.", nameof(value));
            if (SetProperty(ref _value, value)) { NotifyResolved(); _changed(); }
        }
    }
    public string PropertyName
    {
        get => _propertyName;
        set { if (SetProperty(ref _propertyName, value?.Trim() ?? "")) { NotifyResolved(); _changed(); } }
    }
    public string Effective
    {
        get
        {
            if (PropertyName.Length != 0 && PropertyBinding.TryGet<System.Drawing.Color>(_variables, PropertyName, out var color))
                return ColorValue.Format(color);
            return Value;
        }
    }
    public string Status => PropertyName.Length != 0 && !PropertyBinding.TryGet<System.Drawing.Color>(_variables, PropertyName, out _)
        ? $"Property '{PropertyName}' must be an available Color; using the direct color." : "";
    public void NotifyResolved() { OnPropertyChanged(nameof(Effective)); OnPropertyChanged(nameof(Status)); }
    public MeterColorSettings Save() => new(Value, PropertyName);
    public static bool IsValid(MeterColorSettings? settings) => settings is null || (settings.PropertyName is not null && ColorValue.TryParse(settings.Value, out _));
    public void Load(MeterColorSettings? settings)
    {
        if (settings is null) { Value = _defaultValue; PropertyName = ""; return; }
        if (!IsValid(settings)) throw new InvalidDataException("Invalid VU meter color settings.");
        Value = settings.Value;
        PropertyName = settings.PropertyName;
    }
}

internal sealed record MeterColorSettings(string Value, string PropertyName = "");

internal sealed partial class VUMeterViewModel
{
    private bool _showScale = true;
    private string _showScaleProperty = "";
    private int _scaleSteps = 20;
    private string _scaleStepsProperty = "";
    private string _scaleStepsInputError = "";
    private string _title = "VU";
    private string _titleProperty = "";
    private string _subtitle = "NEEDLE ANGLE";
    private string _subtitleProperty = "";
    private string _titleFont = "Times New Roman";
    private string _subtitleFont = System.Windows.SystemFonts.MessageFontFamily.Source;
    private double _titleFontSize = 26;
    private double _subtitleFontSize = 10;
    private string _titleFontProperty = "";
    private string _subtitleFontProperty = "";
    private string _titleFontSizeProperty = "";
    private string _subtitleFontSizeProperty = "";
    private string _titleFontSizeError = "";
    private string _subtitleFontSizeError = "";
    private static readonly string[] InstalledFonts = System.Windows.Media.Fonts.SystemFontFamilies.Select(f => f.Source).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase).ToArray();

    public MeterColorSource BorderColor { get; private set; } = null!;
    public BorderWidthSource BorderWidth { get; private set; } = null!;
    public MeterColorSource BackColor { get; private set; } = null!;
    public MeterColorSource ScaleColor { get; private set; } = null!;
    public MeterColorSource DisabledBackColor { get; private set; } = null!;
    public MeterColorSource TextColor { get; private set; } = null!;
    public MeterColorSource TitleColor { get; private set; } = null!;
    public MeterColorSource SubtitleColor { get; private set; } = null!;
    private IEnumerable<MeterColorSource> ColorSources => [BorderColor, BackColor, ScaleColor, DisabledBackColor, TextColor, TitleColor, SubtitleColor];
    private void InitializeAppearance()
    {
        void Changed() => DocumentDataChanged?.Invoke(this, EventArgs.Empty);
        BorderColor = new(_variables, "#FF4A3728", Changed);
        BorderWidth = new(_variables, 10, Changed);
        BackColor = new(_variables, "#FFF5E6C8", Changed);
        ScaleColor = new(_variables, "Black", Changed);
        DisabledBackColor = new(_variables, "#FFF5E6C8", Changed);
        TextColor = new(_variables, "Black", Changed);
        TitleColor = new(_variables, "Black", Changed);
        SubtitleColor = new(_variables, "Black", Changed);
    }
    public string Title { get => _title; set { if (SetProperty(ref _title, value ?? "")) { NotifyCaptions(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public string TitleProperty { get => _titleProperty; set { if (SetProperty(ref _titleProperty, value?.Trim() ?? "")) { NotifyCaptions(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public string Subtitle { get => _subtitle; set { if (SetProperty(ref _subtitle, value ?? "")) { NotifyCaptions(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public string SubtitleProperty { get => _subtitleProperty; set { if (SetProperty(ref _subtitleProperty, value?.Trim() ?? "")) { NotifyCaptions(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    private string ResolveCaption(string property, string direct) => property.Length != 0 && PropertyBinding.TryGet<string>(_variables, property, out var text) && text is not null ? text : direct;
    private string CaptionStatus(string property) => property.Length != 0 && (!PropertyBinding.TryGet<string>(_variables, property, out var text) || text is null)
        ? $"Property '{property}' must be an available String; using the direct text." : "";
    public string EffectiveTitle => ResolveCaption(TitleProperty, Title);
    public string EffectiveSubtitle => ResolveCaption(SubtitleProperty, Subtitle);
    public string TitleStatus => CaptionStatus(TitleProperty);
    public string SubtitleStatus => CaptionStatus(SubtitleProperty);
    private void NotifyCaptions() { OnPropertyChanged(nameof(EffectiveTitle)); OnPropertyChanged(nameof(TitleStatus)); OnPropertyChanged(nameof(EffectiveSubtitle)); OnPropertyChanged(nameof(SubtitleStatus)); }
    public IEnumerable<string> TitleFonts => InstalledFonts.Append(TitleFont).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase);
    public IEnumerable<string> SubtitleFonts => InstalledFonts.Append(SubtitleFont).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase);
    public string TitleFont { get => _titleFont; set { if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("Choose a font.", nameof(value)); if (SetProperty(ref _titleFont, value)) { OnPropertyChanged(nameof(TitleFonts)); NotifyFonts(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public string SubtitleFont { get => _subtitleFont; set { if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("Choose a font.", nameof(value)); if (SetProperty(ref _subtitleFont, value)) { OnPropertyChanged(nameof(SubtitleFonts)); NotifyFonts(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public string TitleFontProperty { get => _titleFontProperty; set { if (SetProperty(ref _titleFontProperty, value?.Trim() ?? "")) { NotifyFonts(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public string SubtitleFontProperty { get => _subtitleFontProperty; set { if (SetProperty(ref _subtitleFontProperty, value?.Trim() ?? "")) { NotifyFonts(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public string TitleFontSizeProperty { get => _titleFontSizeProperty; set { if (SetProperty(ref _titleFontSizeProperty, value?.Trim() ?? "")) { NotifyFonts(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public string SubtitleFontSizeProperty { get => _subtitleFontSizeProperty; set { if (SetProperty(ref _subtitleFontSizeProperty, value?.Trim() ?? "")) { NotifyFonts(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    private bool TryGetFont(string property, out string? font) => PropertyBinding.TryGet<string>(_variables, property, out font) && !string.IsNullOrWhiteSpace(font);
    private string ResolveFont(string property, string direct) => property.Length != 0 && TryGetFont(property, out var font) ? font! : direct;
    private string FontStatus(string property) => property.Length != 0 && !TryGetFont(property, out _) ? $"Property '{property}' must be an available nonempty font name; using the direct font." : "";
    public string EffectiveTitleFont => ResolveFont(TitleFontProperty, TitleFont);
    public string EffectiveSubtitleFont => ResolveFont(SubtitleFontProperty, SubtitleFont);
    public string TitleFontStatus => FontStatus(TitleFontProperty);
    public string SubtitleFontStatus => FontStatus(SubtitleFontProperty);
    private static bool ValidFontSize(double size) => double.IsFinite(size) && size >= 1 && size <= 200;
    public double TitleFontSize { get => _titleFontSize; set { if (!ValidFontSize(value)) throw new ArgumentOutOfRangeException(nameof(value), "Font size must be between 1 and 200."); if (SetProperty(ref _titleFontSize, value)) { OnPropertyChanged(nameof(TitleFontSizeText)); NotifyFonts(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public double SubtitleFontSize { get => _subtitleFontSize; set { if (!ValidFontSize(value)) throw new ArgumentOutOfRangeException(nameof(value), "Font size must be between 1 and 200."); if (SetProperty(ref _subtitleFontSize, value)) { OnPropertyChanged(nameof(SubtitleFontSizeText)); NotifyFonts(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public string TitleFontSizeText { get => TitleFontSize.ToString("R", CultureInfo.CurrentCulture); set => SetFontSizeText(value, true); }
    public string SubtitleFontSizeText { get => SubtitleFontSize.ToString("R", CultureInfo.CurrentCulture); set => SetFontSizeText(value, false); }
    private void SetFontSizeText(string? text, bool title)
    {
        var valid = double.TryParse(text, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out var value) && ValidFontSize(value);
        if (title) { _titleFontSizeError = valid ? "" : "Enter a finite font size between 1 and 200."; if (valid) TitleFontSize = value; }
        else { _subtitleFontSizeError = valid ? "" : "Enter a finite font size between 1 and 200."; if (valid) SubtitleFontSize = value; }
        NotifyFonts();
    }
    private double ResolveFontSize(string property, double direct, out string error)
    {
        error = "";
        if (property.Length == 0) return direct;
        if (PropertyBinding.TryGet<double>(_variables, property, out var number) && ValidFontSize(number)) return number;
        if (PropertyBinding.TryGet<int>(_variables, property, out var integer) && ValidFontSize(integer)) return integer;
        error = $"Property '{property}' must be an available number between 1 and 200; using the direct font size.";
        return direct;
    }
    public double EffectiveTitleFontSize => ResolveFontSize(TitleFontSizeProperty, TitleFontSize, out _);
    public double EffectiveSubtitleFontSize => ResolveFontSize(SubtitleFontSizeProperty, SubtitleFontSize, out _);
    public string TitleFontSizeStatus { get { ResolveFontSize(TitleFontSizeProperty, TitleFontSize, out var error); return TitleFontSizeProperty.Length == 0 ? _titleFontSizeError : error; } }
    public string SubtitleFontSizeStatus { get { ResolveFontSize(SubtitleFontSizeProperty, SubtitleFontSize, out var error); return SubtitleFontSizeProperty.Length == 0 ? _subtitleFontSizeError : error; } }
    private void NotifyFonts()
    {
        OnPropertyChanged(nameof(EffectiveTitleFont)); OnPropertyChanged(nameof(EffectiveSubtitleFont));
        OnPropertyChanged(nameof(TitleFontStatus)); OnPropertyChanged(nameof(SubtitleFontStatus));
        OnPropertyChanged(nameof(EffectiveTitleFontSize)); OnPropertyChanged(nameof(EffectiveSubtitleFontSize));
        OnPropertyChanged(nameof(TitleFontSizeStatus)); OnPropertyChanged(nameof(SubtitleFontSizeStatus));
    }
    public bool ShowScale { get => _showScale; set { if (SetProperty(ref _showScale, value)) { NotifyScale(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public string ShowScaleProperty { get => _showScaleProperty; set { if (SetProperty(ref _showScaleProperty, value?.Trim() ?? "")) { NotifyScale(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public int ScaleSteps
    {
        get => _scaleSteps;
        set
        {
            if (value is < 1 or > 50) throw new ArgumentOutOfRangeException(nameof(value));
            if (SetProperty(ref _scaleSteps, value)) { OnPropertyChanged(nameof(ScaleStepsText)); NotifyScale(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); }
        }
    }
    public string ScaleStepsProperty { get => _scaleStepsProperty; set { if (SetProperty(ref _scaleStepsProperty, value?.Trim() ?? "")) { NotifyScale(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public string ScaleStepsText
    {
        get => ScaleSteps.ToString(CultureInfo.CurrentCulture);
        set
        {
            _scaleStepsInputError = "";
            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.CurrentCulture, out var steps) && steps is >= 1 and <= 50) ScaleSteps = steps;
            else _scaleStepsInputError = "Enter a whole number between 1 and 50.";
            OnPropertyChanged(nameof(ScaleStepsStatus));
        }
    }
    public bool EffectiveShowScale => string.IsNullOrEmpty(ShowScaleProperty) ? ShowScale : PropertyBinding.TryGet<bool>(_variables, ShowScaleProperty, out var value) && value;
    public string ShowScaleStatus => ShowScaleProperty.Length != 0 && !PropertyBinding.TryGet<bool>(_variables, ShowScaleProperty, out _) ? $"Property '{ShowScaleProperty}' must be an available Boolean; scale is hidden." : "";
    private bool TryGetScaleSteps(out int steps)
    {
        steps = ScaleSteps;
        if (ScaleStepsProperty.Length == 0) return true;
        if (PropertyBinding.TryGet<int>(_variables, ScaleStepsProperty, out var integer) && integer is >= 1 and <= 50) { steps = integer; return true; }
        if (PropertyBinding.TryGet<double>(_variables, ScaleStepsProperty, out var number) && double.IsFinite(number) && number >= 1 && number <= 50 && Math.Truncate(number) == number) { steps = (int)number; return true; }
        return false;
    }
    public int EffectiveScaleSteps { get { TryGetScaleSteps(out var steps); return steps; } }
    public string ScaleStepsStatus => ScaleStepsProperty.Length == 0 ? _scaleStepsInputError : TryGetScaleSteps(out _) ? "" : $"Property '{ScaleStepsProperty}' must be a whole number between 1 and 50; using the direct step count.";
    private void NotifyScale()
    {
        OnPropertyChanged(nameof(EffectiveShowScale));
        OnPropertyChanged(nameof(ShowScaleStatus));
        OnPropertyChanged(nameof(EffectiveScaleSteps));
        OnPropertyChanged(nameof(ScaleStepsStatus));
    }
}
