using Controls.Interfaces;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace Controls.UI;

/// <summary>Collapses a direct editor while a property name is selected.</summary>
public sealed class PropertySourceVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        string.IsNullOrEmpty(value as string) ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}

public partial class BaseControlDetails : UserControl
{
    public BaseControlDetails() => InitializeComponent();

    public static IReadOnlyList<CaptionPlacement> Placements { get; } = Array.AsReadOnly(Enum.GetValues<CaptionPlacement>());
}
