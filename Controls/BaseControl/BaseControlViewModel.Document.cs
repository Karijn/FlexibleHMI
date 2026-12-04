using System.IO;
using System.Text.Json;
using System.Windows.Media;
using Controls.Interfaces;
using FlexibleHMI.Interfaces;

namespace Controls.UI;

public partial class BaseControlViewModel
{
    public virtual JsonElement SaveDocumentData() => JsonSerializer.SerializeToElement(new Settings(
        Title, TitleFont.Source, TitleFontSize, TitlePlacement, TitleColor.ToString(),
        SubTitle, SubTitleFont.Source, SubTitleFontSize, SubTitlePlacement, SubTitleColor.ToString(),
        BackgroundColor.ToString(), DisabledBackgroundColor.ToString(), BorderColor.ToString(), BorderWidth, BorderCornerRadius,
        SelectedBorderColor.ToString(), ErrorBorderColor.ToString(), IsEnabled, IsSelected, HasError, SelectedBorderWidth, ErrorBorderWidth,
        double.IsNaN(Width) ? null : Width, double.IsNaN(Height) ? null : Height, KeepAspectRatio,
        BindingSources.Where(binding => binding.PropertyName.Length > 0).ToDictionary(binding => binding.Name, binding => binding.PropertyName), FitToGridCell,
        MarginLeft, MarginTop, MarginRight, MarginBottom, PaddingLeft, PaddingTop, PaddingRight, PaddingBottom));

    public virtual void LoadDocumentData(JsonElement data)
    {
        Settings settings;
        BaseControlViewModel candidate;
        try
        {
            settings = data.Deserialize<Settings>() ?? throw new InvalidDataException("Missing base control settings.");
            if (settings.Title is null || settings.SubTitle is null || string.IsNullOrWhiteSpace(settings.TitleFont) || string.IsNullOrWhiteSpace(settings.SubTitleFont))
                throw new InvalidDataException("Invalid base control captions or fonts.");
            candidate = new BaseControlViewModel
            {
                Title = settings.Title, TitleFont = new FontFamily(settings.TitleFont), TitleFontSize = settings.TitleFontSize,
                TitlePlacement = settings.TitlePlacement, TitleColor = ParseColor(settings.TitleColor),
                SubTitle = settings.SubTitle, SubTitleFont = new FontFamily(settings.SubTitleFont), SubTitleFontSize = settings.SubTitleFontSize,
                SubTitlePlacement = settings.SubTitlePlacement, SubTitleColor = ParseColor(settings.SubTitleColor),
                BackgroundColor = ParseColor(settings.BackgroundColor), DisabledBackgroundColor = ParseColor(settings.DisabledBackgroundColor),
                BorderColor = ParseColor(settings.BorderColor), BorderWidth = settings.BorderWidth, BorderCornerRadius = settings.BorderCornerRadius,
                SelectedBorderColor = ParseColor(settings.SelectedBorderColor), ErrorBorderColor = ParseColor(settings.ErrorBorderColor),
                IsEnabled = settings.IsEnabled, IsSelected = settings.IsSelected, HasError = settings.HasError,
                SelectedBorderWidth = settings.SelectedBorderWidth, ErrorBorderWidth = settings.ErrorBorderWidth,
                Width = settings.Width ?? double.NaN, Height = settings.Height ?? double.NaN, KeepAspectRatio = settings.KeepAspectRatio,
                FitToGridCell = settings.FitToGridCell,
                MarginLeft = settings.MarginLeft, MarginTop = settings.MarginTop, MarginRight = settings.MarginRight, MarginBottom = settings.MarginBottom,
                PaddingLeft = settings.PaddingLeft, PaddingTop = settings.PaddingTop, PaddingRight = settings.PaddingRight, PaddingBottom = settings.PaddingBottom
            };
            if (settings.PropertySources is not null)
                foreach (var source in settings.PropertySources)
                {
                    if (!candidate.Bindings.TryGetValue(source.Key, out var binding) || source.Value is null || string.IsNullOrWhiteSpace(source.Value))
                        throw new InvalidDataException("Invalid base control property source.");
                    binding.PropertyName = source.Value;
                }
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or FormatException or NotSupportedException)
        {
            throw new InvalidDataException("Invalid base control settings.", ex);
        }

        _loading = true;
        try
        {
            Title = candidate.Title; TitleFont = candidate.TitleFont; TitleFontSize = candidate.TitleFontSize; TitlePlacement = candidate.TitlePlacement; TitleColor = candidate.TitleColor;
            SubTitle = candidate.SubTitle; SubTitleFont = candidate.SubTitleFont; SubTitleFontSize = candidate.SubTitleFontSize; SubTitlePlacement = candidate.SubTitlePlacement; SubTitleColor = candidate.SubTitleColor;
            BackgroundColor = candidate.BackgroundColor; DisabledBackgroundColor = candidate.DisabledBackgroundColor; BorderColor = candidate.BorderColor;
            BorderWidth = candidate.BorderWidth; BorderCornerRadius = candidate.BorderCornerRadius; SelectedBorderColor = candidate.SelectedBorderColor;
            ErrorBorderColor = candidate.ErrorBorderColor; IsEnabled = candidate.IsEnabled; IsSelected = candidate.IsSelected; HasError = candidate.HasError;
            SelectedBorderWidth = candidate.SelectedBorderWidth; ErrorBorderWidth = candidate.ErrorBorderWidth;
            foreach (var binding in BindingSources) binding.PropertyName = "";
            KeepAspectRatio = false; Width = candidate.Width; Height = candidate.Height; KeepAspectRatio = candidate.KeepAspectRatio;
            FitToGridCell = candidate.FitToGridCell;
            MarginLeft = candidate.MarginLeft; MarginTop = candidate.MarginTop; MarginRight = candidate.MarginRight; MarginBottom = candidate.MarginBottom;
            PaddingLeft = candidate.PaddingLeft; PaddingTop = candidate.PaddingTop; PaddingRight = candidate.PaddingRight; PaddingBottom = candidate.PaddingBottom;
            foreach (var binding in BindingSources) binding.PropertyName = candidate.Bindings[binding.Name].PropertyName;
        }
        finally { _loading = false; }
        DocumentDataChanged?.Invoke(this, EventArgs.Empty);
    }

    public override TreeItemNode Copy()
    {
        var copy = new BaseControlViewModel(Variables);
        copy.LoadDocumentData(SaveDocumentData());
        return Copy(copy);
    }

    private static Color ParseColor(string? color)
    {
        if (string.IsNullOrWhiteSpace(color) || ColorConverter.ConvertFromString(color) is not Color parsed)
            throw new InvalidDataException("Invalid base control color.");
        return parsed;
    }

    private sealed record Settings(
        string Title, string TitleFont, double TitleFontSize, CaptionPlacement TitlePlacement, string TitleColor,
        string SubTitle, string SubTitleFont, double SubTitleFontSize, CaptionPlacement SubTitlePlacement, string SubTitleColor,
        string BackgroundColor, string DisabledBackgroundColor, string BorderColor, double BorderWidth, double BorderCornerRadius,
        string SelectedBorderColor, string ErrorBorderColor, bool IsEnabled, bool IsSelected, bool HasError, double SelectedBorderWidth, double ErrorBorderWidth,
        double? Width, double? Height, bool KeepAspectRatio, Dictionary<string, string>? PropertySources = null, bool FitToGridCell = false,
        double MarginLeft = 0, double MarginTop = 0, double MarginRight = 0, double MarginBottom = 0, double PaddingLeft = 0, double PaddingTop = 0, double PaddingRight = 0, double PaddingBottom = 0);
}
