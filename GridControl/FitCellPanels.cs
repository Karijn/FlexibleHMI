using System.Windows;
using System.Windows.Controls;
using Controls.UI;

namespace GridControl;

internal static class CellFitLayout
{
    public static bool IsFit(UIElement element) => element is FrameworkElement { DataContext: BaseControlViewModel model }
        && model.Bindings[nameof(BaseControlViewModel.FitToGridCell)].Effective is true;
}

/// <summary>Stack layout that distributes the remaining cell space to fitting children.</summary>
public sealed class FitCellStackPanel : StackPanel
{
    protected override Size MeasureOverride(Size constraint)
    {
        if (!InternalChildren.Cast<UIElement>().Any(CellFitLayout.IsFit)) return base.MeasureOverride(constraint);
        bool vertical = Orientation == Orientation.Vertical;
        double available = vertical ? constraint.Height : constraint.Width;
        if (!double.IsFinite(available)) return base.MeasureOverride(constraint);
        double used = 0, cross = 0;
        int fitCount = 0;
        foreach (UIElement child in InternalChildren)
        {
            if (child.Visibility == Visibility.Collapsed) continue;
            if (CellFitLayout.IsFit(child)) { fitCount++; continue; }
            child.Measure(vertical ? new Size(constraint.Width, double.PositiveInfinity) : new Size(double.PositiveInfinity, constraint.Height));
            used += vertical ? child.DesiredSize.Height : child.DesiredSize.Width;
            cross = Math.Max(cross, vertical ? child.DesiredSize.Width : child.DesiredSize.Height);
        }
        double share = fitCount == 0 ? 0 : Math.Max(0, available - used) / fitCount;
        foreach (UIElement child in InternalChildren)
        {
            if (child.Visibility == Visibility.Collapsed || !CellFitLayout.IsFit(child)) continue;
            child.Measure(vertical ? new Size(constraint.Width, share) : new Size(share, constraint.Height));
            cross = Math.Max(cross, vertical ? child.DesiredSize.Width : child.DesiredSize.Height);
        }
        return vertical ? new Size(cross, used + share * fitCount) : new Size(used + share * fitCount, cross);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (!InternalChildren.Cast<UIElement>().Any(CellFitLayout.IsFit)) return base.ArrangeOverride(finalSize);
        bool vertical = Orientation == Orientation.Vertical;
        double available = vertical ? finalSize.Height : finalSize.Width;
        var children = InternalChildren.Cast<UIElement>().Where(child => child.Visibility != Visibility.Collapsed).ToArray();
        int fitCount = children.Count(CellFitLayout.IsFit);
        double used = children.Where(child => !CellFitLayout.IsFit(child)).Sum(child => vertical ? child.DesiredSize.Height : child.DesiredSize.Width);
        double share = fitCount == 0 ? 0 : Math.Max(0, available - used) / fitCount;
        double offset = 0;
        foreach (var child in children)
        {
            double length = CellFitLayout.IsFit(child) ? share : vertical ? child.DesiredSize.Height : child.DesiredSize.Width;
            child.Arrange(vertical ? new Rect(0, offset, finalSize.Width, length) : new Rect(offset, 0, length, finalSize.Height));
            offset += length;
        }
        return finalSize;
    }
}

/// <summary>Wrap layout that measures fitting children against the finite cell area.</summary>
public sealed class FitCellWrapPanel : WrapPanel
{
    protected override Size MeasureOverride(Size constraint)
    {
        if (!InternalChildren.Cast<UIElement>().Any(CellFitLayout.IsFit) || !double.IsFinite(constraint.Width) || !double.IsFinite(constraint.Height))
            return base.MeasureOverride(constraint);
        return Layout(constraint, false);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (!InternalChildren.Cast<UIElement>().Any(CellFitLayout.IsFit)) return base.ArrangeOverride(finalSize);
        Layout(finalSize, true);
        return finalSize;
    }

    private Size Layout(Size size, bool arrange)
    {
        bool horizontal = Orientation == Orientation.Horizontal;
        double limit = horizontal ? size.Width : size.Height;
        double line = 0, lineCross = 0, totalCross = 0, maxLine = 0;
        var row = new List<UIElement>();
        void FinishLine()
        {
            double position = 0;
            foreach (var item in row)
            {
                Size desired = CellFitLayout.IsFit(item) ? size : item.DesiredSize;
                double along = horizontal ? desired.Width : desired.Height;
                if (arrange) item.Arrange(horizontal ? new Rect(position, totalCross, along, lineCross) : new Rect(totalCross, position, lineCross, along));
                position += along;
            }
            maxLine = Math.Max(maxLine, line);
            totalCross += lineCross;
            row.Clear(); line = 0; lineCross = 0;
        }
        foreach (UIElement child in InternalChildren)
        {
            if (child.Visibility == Visibility.Collapsed) continue;
            bool fit = CellFitLayout.IsFit(child);
            if (!arrange) child.Measure(fit ? size : new Size(double.PositiveInfinity, double.PositiveInfinity));
            Size desired = fit ? size : child.DesiredSize;
            double along = horizontal ? desired.Width : desired.Height;
            double cross = horizontal ? desired.Height : desired.Width;
            if (row.Count > 0 && line + along > limit) FinishLine();
            row.Add(child); line += along; lineCross = Math.Max(lineCross, cross);
            if (fit) FinishLine();
        }
        if (row.Count > 0) FinishLine();
        return horizontal ? new Size(maxLine, totalCross) : new Size(totalCross, maxLine);
    }
}
