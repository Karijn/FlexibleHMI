using CommunityToolkit.Mvvm.ComponentModel;
using Controls.UI;
using VariabeleManager.Interfaces;
using System.Globalization;
using System.Windows.Media;

namespace Inputs.UI;

internal sealed class InputCaptionSource : ObservableObject
{
    private static readonly string[] InstalledFonts = Fonts.SystemFontFamilies.Select(font => font.Source).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(font => font, StringComparer.CurrentCultureIgnoreCase).ToArray();
    private readonly IVariableHandler _variables;
    private readonly Action _changed;
    private readonly double _defaultSize;
    private string _value = "", _propertyName = "", _font = System.Windows.SystemFonts.MessageFontFamily.Source, _fontProperty = "", _sizeProperty = "", _sizeError = "";
    private string _placement = "Above left", _placementProperty = "";
    private double _size;
    private static readonly string[] Placements = ["Above left", "Above center", "Above right", "Below left", "Below center", "Below right"];

    public InputCaptionSource(IVariableHandler variables, double size, Action changed) { _variables = variables; _defaultSize = _size = size; _changed = changed; Color = new(variables, changed); }
    public CaptionColorSource Color { get; }
    public string Value { get => _value; set { if (SetProperty(ref _value, value ?? "")) Changed(); } }
    public string PropertyName { get => _propertyName; set { if (SetProperty(ref _propertyName, value?.Trim() ?? "")) Changed(); } }
    public string Font { get => _font; set { if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("Choose a font.", nameof(value)); if (SetProperty(ref _font, value)) { OnPropertyChanged(nameof(FontChoices)); Changed(); } } }
    public string FontProperty { get => _fontProperty; set { if (SetProperty(ref _fontProperty, value?.Trim() ?? "")) Changed(); } }
    public string SizeProperty { get => _sizeProperty; set { if (SetProperty(ref _sizeProperty, value?.Trim() ?? "")) Changed(); } }
    public IEnumerable<string> PlacementChoices => Placements;
    public string Placement { get => _placement; set { if (!Placements.Contains(value, StringComparer.Ordinal)) throw new ArgumentException("Choose a valid caption placement.", nameof(value)); if (SetProperty(ref _placement, value)) Changed(); } }
    public string PlacementProperty { get => _placementProperty; set { if (SetProperty(ref _placementProperty, value?.Trim() ?? "")) Changed(); } }
    private static string Compact(string? text) => (text ?? "").Replace(" ", "", StringComparison.Ordinal).Replace("_", "", StringComparison.Ordinal).Trim();
    private bool TryPlacement(out string? placement)
    {
        placement = null;
        if (!VariabeleBinding.TryGet<string>(_variables, PlacementProperty, out var value)) return false;
        var compact = Compact(value);
        placement = Placements.FirstOrDefault(choice => string.Equals(Compact(choice), compact, StringComparison.OrdinalIgnoreCase));
        return placement is not null;
    }
    public string EffectivePlacement => PlacementProperty.Length != 0 && TryPlacement(out var value) ? value! : Placement;
    public string PlacementStatus => PlacementProperty.Length != 0 && !TryPlacement(out _) ? $"Property '{PlacementProperty}' must contain a valid placement; using the direct placement." : "";
    public bool IsBelow => EffectivePlacement.StartsWith("Below", StringComparison.Ordinal);
    public System.Windows.HorizontalAlignment Alignment => EffectivePlacement.EndsWith("left", StringComparison.Ordinal) ? System.Windows.HorizontalAlignment.Left : EffectivePlacement.EndsWith("right", StringComparison.Ordinal) ? System.Windows.HorizontalAlignment.Right : System.Windows.HorizontalAlignment.Center;
    public double Size { get => _size; set { if (!ValidSize(value)) throw new ArgumentOutOfRangeException(nameof(value)); if (SetProperty(ref _size, value)) { OnPropertyChanged(nameof(SizeText)); Changed(); } } }
    public string SizeText
    {
        get => Size.ToString("R", CultureInfo.CurrentCulture);
        set { var valid = double.TryParse(value, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out var number) && ValidSize(number); _sizeError = valid ? "" : "Enter a finite font size between 1 and 200."; if (valid) Size = number; OnPropertyChanged(nameof(SizeStatus)); }
    }
    public IEnumerable<string> FontChoices => InstalledFonts.Append(Font).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(font => font, StringComparer.CurrentCultureIgnoreCase);
    private bool TryText(out string? text) => VariabeleBinding.TryGet<string>(_variables, PropertyName, out text) && text is not null;
    private bool TryFont(out string? font) => VariabeleBinding.TryGet<string>(_variables, FontProperty, out font) && !string.IsNullOrWhiteSpace(font);
    public string Effective => PropertyName.Length != 0 && TryText(out var text) ? text! : Value;
    public string Status => PropertyName.Length != 0 && !TryText(out _) ? $"Property '{PropertyName}' must be an available String; using the direct text." : "";
    public string EffectiveFont => FontProperty.Length != 0 && TryFont(out var font) ? font! : Font;
    public string FontStatus => FontProperty.Length != 0 && !TryFont(out _) ? $"Property '{FontProperty}' must be an available nonempty font name; using the direct font." : "";
    private double ResolveSize(out string error)
    {
        error = "";
        if (SizeProperty.Length == 0) return Size;
        if (VariabeleBinding.TryGet<double>(_variables, SizeProperty, out var number) && ValidSize(number)) return number;
        if (VariabeleBinding.TryGet<int>(_variables, SizeProperty, out var integer) && ValidSize(integer)) return integer;
        error = $"Property '{SizeProperty}' must be an available number between 1 and 200; using the direct font size.";
        return Size;
    }
    public double EffectiveSize => ResolveSize(out _);
    public string SizeStatus { get { ResolveSize(out var error); return SizeProperty.Length == 0 ? _sizeError : error; } }
    private static bool ValidSize(double size) => double.IsFinite(size) && size is >= 1 and <= 200;
    private void Changed() { NotifyResolved(); _changed(); }
    public void NotifyResolved() { OnPropertyChanged(nameof(Effective)); OnPropertyChanged(nameof(Status)); OnPropertyChanged(nameof(EffectiveFont)); OnPropertyChanged(nameof(FontStatus)); OnPropertyChanged(nameof(EffectiveSize)); OnPropertyChanged(nameof(SizeStatus)); OnPropertyChanged(nameof(EffectivePlacement)); OnPropertyChanged(nameof(PlacementStatus)); OnPropertyChanged(nameof(IsBelow)); OnPropertyChanged(nameof(Alignment)); Color.NotifyResolved(); }
    public bool IsAffected(string name) => VariabeleBinding.IsAffected(PropertyName, name) || VariabeleBinding.IsAffected(FontProperty, name) || VariabeleBinding.IsAffected(SizeProperty, name) || VariabeleBinding.IsAffected(PlacementProperty, name) || VariabeleBinding.IsAffected(Color.PropertyName, name);
    public InputCaptionSettings Save() => new(Value, PropertyName, Font, FontProperty, Size, SizeProperty, Placement, PlacementProperty, Color.Save());
    public static bool IsValid(InputCaptionSettings? settings) => settings is null || (settings.Value is not null && settings.PropertyName is not null && !string.IsNullOrWhiteSpace(settings.Font) && settings.FontProperty is not null && ValidSize(settings.Size) && settings.SizeProperty is not null && Placements.Contains(settings.Placement, StringComparer.Ordinal) && settings.PlacementProperty is not null && CaptionColorSource.IsValid(settings.Color));
    public void Load(InputCaptionSettings? settings)
    {
        if (!IsValid(settings)) throw new System.IO.InvalidDataException("Invalid input caption settings.");
        Value = settings?.Value ?? ""; PropertyName = settings?.PropertyName ?? "";
        Font = settings?.Font ?? System.Windows.SystemFonts.MessageFontFamily.Source; FontProperty = settings?.FontProperty ?? "";
        Size = settings?.Size ?? _defaultSize; SizeProperty = settings?.SizeProperty ?? ""; _sizeError = "";
        Placement = settings?.Placement ?? "Above left"; PlacementProperty = settings?.PlacementProperty ?? "";
        Color.Load(settings?.Color);
        OnPropertyChanged(nameof(SizeText)); NotifyResolved();
    }
}

internal sealed record InputCaptionSettings(string Value, string PropertyName, string Font, string FontProperty, double Size, string SizeProperty, string Placement = "Above left", string PlacementProperty = "", CaptionColorSettings? Color = null);
