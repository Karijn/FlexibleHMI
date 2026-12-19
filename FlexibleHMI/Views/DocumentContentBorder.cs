using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace FlexibleHMI.Views;

/// <summary>Clips document controls to the configured content area of the border.</summary>
public sealed class DocumentContentBorder : Border
{
    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == CornerRadiusProperty || e.Property == MarginProperty)
            InvalidateArrange();
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var result = base.ArrangeOverride(finalSize);
        if (Child is not null)
        {
            if (Margin == new Thickness(0) && Padding == new Thickness(0) &&
                BorderThickness == new Thickness(0) && CornerRadius == new CornerRadius(0))
            {
                Child.Clip = null;
            }
            else
            {
                var width = Math.Max(0, finalSize.Width - BorderThickness.Left - BorderThickness.Right - Padding.Left - Padding.Right);
                var height = Math.Max(0, finalSize.Height - BorderThickness.Top - BorderThickness.Bottom - Padding.Top - Padding.Bottom);
                var radiusX = Math.Max(0, CornerRadius.TopLeft - BorderThickness.Left - Padding.Left);
                var radiusY = Math.Max(0, CornerRadius.TopLeft - BorderThickness.Top - Padding.Top);
                Child.Clip = new RectangleGeometry(new Rect(0, 0, width, height), radiusX, radiusY);
            }
        }
        return result;
    }
}
