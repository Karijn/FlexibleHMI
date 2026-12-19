using System.Windows;
using System.Windows.Controls;

namespace Controls.UI;

/// <summary>Provides the finite layout slot to the base control hosted by this item.</summary>
public sealed class ResponsiveFitHost : ContentControl
{
    protected override Size MeasureOverride(Size constraint)
    {
        UpdateSlot(constraint);
        return base.MeasureOverride(constraint);
    }

    protected override Size ArrangeOverride(Size arrangeBounds)
    {
        UpdateSlot(arrangeBounds);
        return base.ArrangeOverride(arrangeBounds);
    }

    private void UpdateSlot(Size size)
    {
        var model = Content as BaseControlViewModel;
        ResponsiveGridFit.SetSlot(this, model is not null && double.IsFinite(size.Width) && double.IsFinite(size.Height)
            ? new ResponsiveGridFit.Slot(model, size) : null);
    }
}
