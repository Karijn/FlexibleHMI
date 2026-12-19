using System.IO;
using System.Windows.Media;

namespace FlexibleHMI.Services;

/// <summary>Saved appearance of the document's content border.</summary>
public sealed record DocumentAppearanceSettings(
    double Margin = 0, double Padding = 0, double BorderWidth = 0, double CornerRadius = 0,
    string BorderColor = "#FF000000", string InnerColor = "#00FFFFFF", string OuterColor = "#00FFFFFF",
    string? MarginSource = null, string? PaddingSource = null, string? BorderWidthSource = null, string? CornerRadiusSource = null,
    string? BorderColorSource = null, string? InnerColorSource = null, string? OuterColorSource = null)
{
    public void Validate()
    {
        if (new[] { Margin, Padding, BorderWidth, CornerRadius }.Any(value => !double.IsFinite(value) || value < 0))
            throw new InvalidDataException("Document border dimensions must be finite and non-negative.");
        ParseColor(BorderColor); ParseColor(InnerColor); ParseColor(OuterColor);
    }

    public static Color ParseColor(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new InvalidDataException("Document border color is missing.");
        try
        {
            return ColorConverter.ConvertFromString(text) is Color color ? color : throw new InvalidDataException("Invalid document border color.");
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or NotSupportedException)
        {
            throw new InvalidDataException("Invalid document border color.", ex);
        }
    }
}
