using Controls.Interfaces;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace VUMeter.UI;

/// <summary>Maps a base control <see cref="CaptionPlacement"/> to a VU meter grid row or horizontal alignment.</summary>
internal sealed class VUCaptionPlacementConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var placement = value is CaptionPlacement known ? known : CaptionPlacement.AboveLeft;
        var below = placement is CaptionPlacement.BelowLeft or CaptionPlacement.BelowCenter or CaptionPlacement.BelowRight;
        return parameter as string switch
        {
            "TitleRow" => below ? 3 : 0,
            "SubTitleRow" => below ? 4 : 1,
            _ => placement is CaptionPlacement.AboveLeft or CaptionPlacement.BelowLeft ? HorizontalAlignment.Left
                : placement is CaptionPlacement.AboveRight or CaptionPlacement.BelowRight ? HorizontalAlignment.Right : HorizontalAlignment.Center
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}
