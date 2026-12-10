using Controls.Interfaces;
using System.Windows.Media;

namespace Controls.UI
{
    public interface IBaseControl
    {
        IReadOnlyDictionary<string, BaseControlVariabeleBinding>? AppearanceBindings { get; set; }
        Brush? BackgroundBrush { get; set; }
        Color BackgroundColor { get; set; }
        Brush? BorderBrushOverride { get; set; }
        Color BorderColor { get; set; }
        double BorderCornerRadius { get; set; }
        double BorderWidth { get; set; }
        Brush? DisabledBackgroundBrush { get; set; }
        Color DisabledBackgroundColor { get; set; }
        Brush? ErrorBorderBrush { get; set; }
        Color ErrorBorderColor { get; set; }
        double ErrorBorderWidth { get; set; }
        bool HasError { get; set; }
        bool IsSelected { get; set; }
        bool KeepAspectRatio { get; set; }
        Brush? SelectedBorderBrush { get; set; }
        Color SelectedBorderColor { get; set; }
        double SelectedBorderWidth { get; set; }
        string SubTitle { get; set; }
        Brush? SubTitleBrush { get; set; }
        Color SubTitleColor { get; set; }
        FontFamily SubTitleFont { get; set; }
        double SubTitleFontSize { get; set; }
        CaptionPlacement SubTitlePlacement { get; set; }
        string Title { get; set; }
        Brush? TitleBrush { get; set; }
        Color TitleColor { get; set; }
        FontFamily TitleFont { get; set; }
        double TitleFontSize { get; set; }
        CaptionPlacement TitlePlacement { get; set; }
    }
}