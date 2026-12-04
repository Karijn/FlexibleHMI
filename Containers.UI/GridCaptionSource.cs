using CommunityToolkit.Mvvm.ComponentModel;
using Controls.UI;
using VariabeleManager.Interfaces;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Containers.UI;

internal sealed class GridCaptionSource : ObservableObject
{
    private static readonly string[] InstalledFonts = Fonts.SystemFontFamilies.Select(font => font.Source).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(font => font, StringComparer.CurrentCultureIgnoreCase).ToArray();
    private static readonly string[] Placements = ["Above left", "Above center", "Above right", "Below left", "Below center", "Below right"];
    private readonly IVariableHandler _variables;
    private readonly Action _changed;
    private readonly double _defaultSize;
    private string _value = "", _propertyName = "", _font = SystemFonts.MessageFontFamily.Source, _fontProperty = "", _sizeProperty = "", _sizeError = "", _placement = "Above left", _placementProperty = "";
    private double _size;
    private bool _fontConfigured, _sizeConfigured;

    public GridCaptionSource(IVariableHandler variables, double size, Action changed) { _variables = variables; _defaultSize = _size = size; _changed = changed; Color = new(variables, changed); }
    public IVariableHandler Variables => _variables;
    public CaptionColorSource Color { get; }
    public string Value { get => _value; set { if (SetProperty(ref _value, value ?? "")) Changed(); } }
    public string PropertyName { get => _propertyName; set { if (SetProperty(ref _propertyName, value?.Trim() ?? "")) Changed(); } }
    public string Font { get => _font; set { if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("Choose a font.", nameof(value)); var changed = SetProperty(ref _font, value); if (!_fontConfigured) { _fontConfigured = true; changed = true; OnPropertyChanged(nameof(FontConfigured)); } if (changed) { OnPropertyChanged(nameof(FontChoices)); Changed(); } } }
    public string FontProperty { get => _fontProperty; set { if (SetProperty(ref _fontProperty, value?.Trim() ?? "")) { if (!_fontConfigured) { _fontConfigured = true; OnPropertyChanged(nameof(FontConfigured)); } Changed(); } } }
    public bool FontConfigured { get => _fontConfigured; set { if (SetProperty(ref _fontConfigured, value)) Changed(); } }
    public IEnumerable<string> FontChoices => InstalledFonts.Append(Font).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(font => font, StringComparer.CurrentCultureIgnoreCase);
    public double Size { get => _size; set { if (!ValidSize(value)) throw new ArgumentOutOfRangeException(nameof(value)); var changed = SetProperty(ref _size, value); if (!_sizeConfigured) { _sizeConfigured = true; changed = true; OnPropertyChanged(nameof(SizeConfigured)); } if (changed) { OnPropertyChanged(nameof(SizeText)); Changed(); } } }
    public string SizeText
    {
        get => Size.ToString("R", CultureInfo.CurrentCulture);
        set { var valid = double.TryParse(value, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out var number) && ValidSize(number); _sizeError = valid ? "" : "Enter a finite font size between 1 and 200."; if (valid) Size = number; OnPropertyChanged(nameof(SizeStatus)); }
    }
    public string SizeProperty { get => _sizeProperty; set { if (SetProperty(ref _sizeProperty, value?.Trim() ?? "")) { if (!_sizeConfigured) { _sizeConfigured = true; OnPropertyChanged(nameof(SizeConfigured)); } Changed(); } } }
    public bool SizeConfigured { get => _sizeConfigured; set { if (SetProperty(ref _sizeConfigured, value)) Changed(); } }
    public IEnumerable<string> PlacementChoices => Placements;
    public string Placement { get => _placement; set { if (!Placements.Contains(value, StringComparer.Ordinal)) throw new ArgumentException("Choose a valid caption placement.", nameof(value)); if (SetProperty(ref _placement, value)) Changed(); } }
    public string PlacementProperty { get => _placementProperty; set { if (SetProperty(ref _placementProperty, value?.Trim() ?? "")) Changed(); } }
    private bool TryFont(out string? font) => VariabeleBinding.TryGet<string>(_variables, FontProperty, out font) && !string.IsNullOrWhiteSpace(font);
    private bool TryPlacement(out string? placement)
    {
        placement = null;
        if (!VariabeleBinding.TryGet<string>(_variables, PlacementProperty, out var value)) return false;
        placement = Placements.FirstOrDefault(choice => string.Equals(choice, value?.Trim(), StringComparison.OrdinalIgnoreCase));
        return placement is not null;
    }
    private double ResolveSize(out string error)
    {
        error = "";
        if (SizeProperty.Length == 0) return Size;
        if (VariabeleBinding.TryGet<double>(_variables, SizeProperty, out var number) && ValidSize(number)) return number;
        if (VariabeleBinding.TryGet<int>(_variables, SizeProperty, out var integer) && ValidSize(integer)) return integer;
        error = $"Property '{SizeProperty}' must be an available number between 1 and 200; using the direct font size.";
        return Size;
    }
    private static bool ValidSize(double size) => double.IsFinite(size) && size is >= 1 and <= 200;
    public string Effective => PropertyName.Length != 0 && VariabeleBinding.TryGet<string>(_variables, PropertyName, out var value) && value is not null ? value : Value;
    public string Status => PropertyName.Length != 0 && (!VariabeleBinding.TryGet<string>(_variables, PropertyName, out var value) || value is null) ? $"Property '{PropertyName}' must be an available String; using the direct text." : "";
    public string EffectiveFont => FontProperty.Length != 0 && TryFont(out var font) ? font! : Font;
    public string FontStatus => FontProperty.Length != 0 && !TryFont(out _) ? $"Property '{FontProperty}' must be an available nonempty font name; using the direct font." : "";
    public double EffectiveSize => ResolveSize(out _);
    public string SizeStatus { get { ResolveSize(out var error); return SizeProperty.Length == 0 ? _sizeError : error; } }
    public string EffectivePlacement => PlacementProperty.Length != 0 && TryPlacement(out var value) ? value! : Placement;
    public string PlacementStatus => PlacementProperty.Length != 0 && !TryPlacement(out _) ? $"Property '{PlacementProperty}' must contain a valid placement; using the direct placement." : "";
    public bool IsBelow => EffectivePlacement.StartsWith("Below", StringComparison.Ordinal);
    public int TitleRow => IsBelow ? 3 : 0;
    public int SubtitleRow => IsBelow ? 4 : 1;
    public HorizontalAlignment Alignment => EffectivePlacement.EndsWith("left", StringComparison.Ordinal) ? HorizontalAlignment.Left : EffectivePlacement.EndsWith("right", StringComparison.Ordinal) ? HorizontalAlignment.Right : HorizontalAlignment.Center;
    public bool IsAffected(string name) => VariabeleBinding.IsAffected(PropertyName, name) || VariabeleBinding.IsAffected(FontProperty, name) || VariabeleBinding.IsAffected(SizeProperty, name) || VariabeleBinding.IsAffected(PlacementProperty, name) || VariabeleBinding.IsAffected(Color.PropertyName, name);
    private void Changed() { NotifyResolved(); _changed(); }
    public void NotifyResolved()
    {
        OnPropertyChanged(nameof(Effective)); OnPropertyChanged(nameof(Status)); OnPropertyChanged(nameof(EffectiveFont)); OnPropertyChanged(nameof(FontStatus)); OnPropertyChanged(nameof(EffectiveSize)); OnPropertyChanged(nameof(SizeStatus)); OnPropertyChanged(nameof(EffectivePlacement)); OnPropertyChanged(nameof(PlacementStatus)); OnPropertyChanged(nameof(IsBelow)); OnPropertyChanged(nameof(TitleRow)); OnPropertyChanged(nameof(SubtitleRow)); OnPropertyChanged(nameof(Alignment)); Color.NotifyResolved();
    }
    public GridCaptionSettings Save() => new(Value, PropertyName, Color.Save(), Font, FontProperty, Size, SizeProperty, Placement, PlacementProperty, FontConfigured, SizeConfigured);
    public static bool IsValid(GridCaptionSettings? settings) => settings is null || (settings.Value is not null && settings.PropertyName is not null && CaptionColorSource.IsValid(settings.Color) && (settings.Font is null || !string.IsNullOrWhiteSpace(settings.Font)) && settings.FontProperty is not null && (!settings.Size.HasValue || ValidSize(settings.Size.Value)) && settings.SizeProperty is not null && Placements.Contains(settings.Placement, StringComparer.Ordinal) && settings.PlacementProperty is not null && (!settings.FontConfigured || settings.Font is not null) && (!settings.SizeConfigured || settings.Size.HasValue));
    public void Load(GridCaptionSettings? settings)
    {
        if (!IsValid(settings)) throw new System.IO.InvalidDataException("Invalid grid caption settings.");
        Value = settings?.Value ?? ""; PropertyName = settings?.PropertyName ?? "";
        Font = settings?.Font ?? SystemFonts.MessageFontFamily.Source; FontProperty = settings?.FontProperty ?? "";
        Size = settings?.Size ?? _defaultSize; SizeProperty = settings?.SizeProperty ?? ""; _sizeError = "";
        FontConfigured = settings?.FontConfigured ?? false; SizeConfigured = settings?.SizeConfigured ?? false;
        Placement = settings?.Placement ?? "Above left"; PlacementProperty = settings?.PlacementProperty ?? "";
        Color.Load(settings?.Color); OnPropertyChanged(nameof(SizeText)); NotifyResolved();
    }
}

internal sealed record GridCaptionSettings(string Value, string PropertyName, CaptionColorSettings? Color = null, string? Font = null, string FontProperty = "", double? Size = null, string SizeProperty = "", string Placement = "Above left", string PlacementProperty = "", bool FontConfigured = false, bool SizeConfigured = false);
