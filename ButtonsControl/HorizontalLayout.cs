using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace ButtonsControl;

/// <summary>Resolves horizontal placement of the LED and text on a three-column grid (Auto, *, Auto).</summary>
public static class HorizontalLayout
{
    public static IReadOnlyList<string> LedReferenceChoices { get; } = Array.AsReadOnly(new[] { "Control", "Text" });
    public static IReadOnlyList<string> TextReferenceChoices { get; } = Array.AsReadOnly(new[] { "Control", "LED" });
    public readonly record struct Slots(int LedColumn, int LedSpan, int TextColumn, int TextSpan);

    public static bool IsCircular(string ledReference, string textReference) => ledReference == "Text" && textReference == "LED";
    public static string Horizontal(string position) => position.EndsWith("Left", StringComparison.Ordinal) ? "Left" : position.EndsWith("Right", StringComparison.Ordinal) ? "Right" : "Center";

    /// <summary>The element that follows the other is placed in the space beside the anchor element; a centered anchor leaves both on the full width.</summary>
    public static Slots Resolve(string ledReference, string textReference, string ledPosition, string textPosition)
    {
        bool ledFollows = ledReference == "Text", textFollows = textReference == "LED";
        if (ledFollows == textFollows) return new(0, 3, 0, 3);
        if (ledFollows)
            return Horizontal(textPosition) switch { "Left" => new(1, 2, 0, 1), "Right" => new(0, 2, 2, 1), _ => new(0, 3, 0, 3) };
        return Horizontal(ledPosition) switch { "Left" => new(0, 1, 1, 2), "Right" => new(2, 1, 0, 2), _ => new(0, 3, 0, 3) };
    }
}

/// <summary>Values: LED reference, text reference, LED position, text position. Parameter: LedColumn, LedSpan, TextColumn or TextSpan.</summary>
public sealed class HorizontalSlotConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture)
    {
        string S(int i) => values.Length > i ? values[i] as string ?? "" : "";
        var slots = HorizontalLayout.Resolve(S(0), S(1), S(2), S(3));
        return (parameter as string) switch { "LedColumn" => slots.LedColumn, "LedSpan" => slots.LedSpan, "TextColumn" => slots.TextColumn, _ => slots.TextSpan };
    }
    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Values: position, stretch ("True" stretches). Parameter: H or V.</summary>
public sealed class StretchAlignmentConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture)
    {
        var position = values.Length > 0 ? values[0] as string ?? "" : "";
        bool stretch = values.Length > 1 && string.Equals(values[1] as string, "True", StringComparison.OrdinalIgnoreCase);
        if (string.Equals(parameter as string, "H", StringComparison.Ordinal))
            return stretch ? HorizontalAlignment.Stretch : HorizontalLayout.Horizontal(position) switch { "Left" => HorizontalAlignment.Left, "Right" => HorizontalAlignment.Right, _ => HorizontalAlignment.Center };
        return position.StartsWith("Top", StringComparison.Ordinal) ? VerticalAlignment.Top : position.StartsWith("Bottom", StringComparison.Ordinal) ? VerticalAlignment.Bottom : VerticalAlignment.Center;
    }
    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
