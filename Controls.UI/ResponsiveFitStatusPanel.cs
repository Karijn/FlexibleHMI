using System.Windows;
using System.Windows.Controls;

namespace Controls.UI;

/// <summary>Reserves space for a status message below a fitting base control.</summary>
public sealed class ResponsiveFitStatusPanel : StackPanel
{
    protected override Size MeasureOverride(Size constraint)
    {
        if (InternalChildren.Count > 0 && InternalChildren[0] is BaseControl control)
        {
            var slot = ResponsiveGridFit.GetSlot(this);
            if (slot is not null && ReferenceEquals(control.DataContext, slot.Model))
            {
                double statusHeight = 0;
                for (int i = 1; i < InternalChildren.Count; i++)
                {
                    var child = InternalChildren[i];
                    child.Measure(new Size(slot.Size.Width, double.PositiveInfinity));
                    statusHeight += child.DesiredSize.Height;
                }
                ResponsiveGridFit.SetSlot(control, new ResponsiveGridFit.Slot(slot.Model,
                    new Size(slot.Size.Width, Math.Max(0, slot.Size.Height - statusHeight))));
            }
            else control.ClearValue(ResponsiveGridFit.SlotProperty);
        }
        return base.MeasureOverride(constraint);
    }
}
