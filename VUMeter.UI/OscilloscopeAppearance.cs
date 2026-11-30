using PropertyManager.Interfaces;
using System.Windows.Media;

namespace VUMeter.UI;

internal sealed partial class OscilloscopeViewModel
{
    private static readonly string[] InstalledFonts = Fonts.SystemFontFamilies.Select(font => font.Source).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(font => font, StringComparer.CurrentCultureIgnoreCase).ToArray();
    private string _titleFont = System.Windows.SystemFonts.MessageFontFamily.Source;
    private string _subtitleFont = System.Windows.SystemFonts.MessageFontFamily.Source;
    private string _titleFontProperty = "";
    private string _subtitleFontProperty = "";

    public MeterColorSource TitleColor { get; private set; } = null!;
    public MeterColorSource SubtitleColor { get; private set; } = null!;
    public MeterColorSource BackColor { get; private set; } = null!;
    public MeterColorSource DisabledBackColor { get; private set; } = null!;
    public MeterColorSource BorderColor { get; private set; } = null!;
    public BorderWidthSource BorderWidth { get; private set; } = null!;
    public MeterColorSource ScaleColor { get; private set; } = null!;
    private IEnumerable<MeterColorSource> AppearanceColors => [TitleColor, SubtitleColor, BackColor, DisabledBackColor, BorderColor, ScaleColor];

    private void InitializeAppearance()
    {
        void Changed() => DocumentDataChanged?.Invoke(this, EventArgs.Empty);
        TitleColor = new(_variables, "Black", Changed);
        SubtitleColor = new(_variables, "Black", Changed);
        BackColor = new(_variables, "Gainsboro", Changed);
        DisabledBackColor = new(_variables, "Gainsboro", Changed);
        BorderColor = new(_variables, "Gray", Changed);
        BorderWidth = new(_variables, 1, Changed);
        ScaleColor = new(_variables, "Silver", () => { PlotChanged?.Invoke(this, EventArgs.Empty); Changed(); });
    }

    public IEnumerable<string> TitleFonts => InstalledFonts.Append(TitleFont).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(font => font, StringComparer.CurrentCultureIgnoreCase);
    public IEnumerable<string> SubtitleFonts => InstalledFonts.Append(SubtitleFont).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(font => font, StringComparer.CurrentCultureIgnoreCase);
    public string TitleFont { get => _titleFont; set { if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("Choose a font.", nameof(value)); if (SetProperty(ref _titleFont, value)) { OnPropertyChanged(nameof(TitleFonts)); NotifyFonts(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public string SubtitleFont { get => _subtitleFont; set { if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("Choose a font.", nameof(value)); if (SetProperty(ref _subtitleFont, value)) { OnPropertyChanged(nameof(SubtitleFonts)); NotifyFonts(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public string TitleFontProperty { get => _titleFontProperty; set { if (SetProperty(ref _titleFontProperty, value?.Trim() ?? "")) { NotifyFonts(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public string SubtitleFontProperty { get => _subtitleFontProperty; set { if (SetProperty(ref _subtitleFontProperty, value?.Trim() ?? "")) { NotifyFonts(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    private bool TryGetFont(string property, out string? font) => PropertyBinding.TryGet<string>(_variables, property, out font) && !string.IsNullOrWhiteSpace(font);
    private string ResolveFont(string property, string direct) => property.Length != 0 && TryGetFont(property, out var font) ? font! : direct;
    private string FontStatus(string property) => property.Length != 0 && !TryGetFont(property, out _) ? $"Property '{property}' must be an available nonempty font name; using the direct font." : "";
    public string EffectiveTitleFont => ResolveFont(TitleFontProperty, TitleFont);
    public string EffectiveSubtitleFont => ResolveFont(SubtitleFontProperty, SubtitleFont);
    public string TitleFontStatus => FontStatus(TitleFontProperty);
    public string SubtitleFontStatus => FontStatus(SubtitleFontProperty);
    private void NotifyFonts() { OnPropertyChanged(nameof(EffectiveTitleFont)); OnPropertyChanged(nameof(EffectiveSubtitleFont)); OnPropertyChanged(nameof(TitleFontStatus)); OnPropertyChanged(nameof(SubtitleFontStatus)); }
}
