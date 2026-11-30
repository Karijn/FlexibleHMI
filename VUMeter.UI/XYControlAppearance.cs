using PropertyManager.Interfaces;
using System.Windows.Media;

namespace VUMeter.UI;

internal sealed partial class XYControlViewModel
{
    private static readonly string[] InstalledFonts = Fonts.SystemFontFamilies.Select(font => font.Source).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(font => font, StringComparer.CurrentCultureIgnoreCase).ToArray();
    private string? _title;
    private string _subtitle = "";
    private string _titleProperty = "", _subtitleProperty = "";
    private string _titleFont = System.Windows.SystemFonts.MessageFontFamily.Source;
    private string _subtitleFont = System.Windows.SystemFonts.MessageFontFamily.Source;
    private string _titleFontProperty = "", _subtitleFontProperty = "";

    public MeterColorSource TitleColor { get; private set; } = null!;
    public MeterColorSource SubtitleColor { get; private set; } = null!;
    private bool _titleColorConfigured, _subtitleColorConfigured;
    public bool TitleColorConfigured { get => _titleColorConfigured; set { if (SetProperty(ref _titleColorConfigured, value)) DocumentDataChanged?.Invoke(this, EventArgs.Empty); } }
    public bool SubtitleColorConfigured { get => _subtitleColorConfigured; set { if (SetProperty(ref _subtitleColorConfigured, value)) DocumentDataChanged?.Invoke(this, EventArgs.Empty); } }
    private void InitializeCaptions()
    {
        TitleColor = new(_variables, "Black", () => { if (!TitleColorConfigured) TitleColorConfigured = true; else DocumentDataChanged?.Invoke(this, EventArgs.Empty); });
        SubtitleColor = new(_variables, "Black", () => { if (!SubtitleColorConfigured) SubtitleColorConfigured = true; else DocumentDataChanged?.Invoke(this, EventArgs.Empty); });
        PropertyChanged += (_, e) => { if (e.PropertyName == nameof(Name) && _title is null) { OnPropertyChanged(nameof(Title)); NotifyCaptions(); } };
    }
    private void LoadCaptionColors(MeterColorSettings? title, MeterColorSettings? subtitle, bool? titleConfigured, bool? subtitleConfigured)
    {
        TitleColor.Load(title); SubtitleColor.Load(subtitle);
        TitleColorConfigured = titleConfigured ?? title is not null;
        SubtitleColorConfigured = subtitleConfigured ?? subtitle is not null;
    }

    public string Title { get => _title ?? Name; set { if (SetProperty(ref _title, value ?? "")) { NotifyCaptions(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public string Subtitle { get => _subtitle; set { if (SetProperty(ref _subtitle, value ?? "")) { NotifyCaptions(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public string TitleProperty { get => _titleProperty; set { if (SetProperty(ref _titleProperty, value?.Trim() ?? "")) { NotifyCaptions(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    public string SubtitleProperty { get => _subtitleProperty; set { if (SetProperty(ref _subtitleProperty, value?.Trim() ?? "")) { NotifyCaptions(); DocumentDataChanged?.Invoke(this, EventArgs.Empty); } } }
    private string ResolveCaption(string property, string direct) => property.Length != 0 && PropertyBinding.TryGet<string>(_variables, property, out var text) && text is not null ? text : direct;
    private string CaptionStatus(string property) => property.Length != 0 && (!PropertyBinding.TryGet<string>(_variables, property, out var text) || text is null) ? $"Property '{property}' must be an available String; using the direct text." : "";
    public string EffectiveTitle => ResolveCaption(TitleProperty, Title);
    public string EffectiveSubtitle => ResolveCaption(SubtitleProperty, Subtitle);
    public string TitleStatus => CaptionStatus(TitleProperty);
    public string SubtitleStatus => CaptionStatus(SubtitleProperty);
    private void NotifyCaptions() { OnPropertyChanged(nameof(EffectiveTitle)); OnPropertyChanged(nameof(EffectiveSubtitle)); OnPropertyChanged(nameof(TitleStatus)); OnPropertyChanged(nameof(SubtitleStatus)); }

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
