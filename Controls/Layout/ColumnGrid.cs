using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Controls.Layout;

public sealed class ColumnGrid : UniformGrid
{
    public static IReadOnlyList<string> DirectionChoices { get; } = Array.AsReadOnly(new[] { "Horizontal", "Vertical" });

    public static readonly DependencyProperty FillDirectionProperty = DependencyProperty.Register(
        nameof(FillDirection), typeof(Orientation), typeof(ColumnGrid),
        new FrameworkPropertyMetadata(Orientation.Horizontal, FrameworkPropertyMetadataOptions.AffectsArrange));

    public Orientation FillDirection
    {
        get => (Orientation)GetValue(FillDirectionProperty);
        set => SetValue(FillDirectionProperty, value);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (FillDirection == Orientation.Horizontal) return base.ArrangeOverride(finalSize);

        int count = 0;
        foreach (UIElement child in InternalChildren)
            if (child.Visibility != Visibility.Collapsed) count++;

        int columns = Math.Max(Columns, 1);
        int rows = Math.Max(1, (count + columns - 1) / columns);
        double width = finalSize.Width / columns;
        double height = finalSize.Height / rows;
        int index = 0;
        foreach (UIElement child in InternalChildren)
        {
            if (child.Visibility == Visibility.Collapsed) continue;
            child.Arrange(new Rect(index / rows * width, index % rows * height, width, height));
            index++;
        }
        return finalSize;
    }
}
