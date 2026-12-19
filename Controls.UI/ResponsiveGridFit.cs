using System.Windows;

namespace Controls.UI;

/// <summary>Shares a fitting slot with the corresponding base control in the hosted view.</summary>
public static class ResponsiveGridFit
{
    public sealed record Slot(BaseControlViewModel Model, Size Size);

    public static readonly DependencyProperty SlotProperty = DependencyProperty.RegisterAttached(
        "Slot", typeof(Slot), typeof(ResponsiveGridFit),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.Inherits, OnSlotChanged));

    public static Slot? GetSlot(DependencyObject target) => (Slot?)target.GetValue(SlotProperty);
    public static void SetSlot(DependencyObject target, Slot? value) => target.SetValue(SlotProperty, value);

    private static void OnSlotChanged(DependencyObject target, DependencyPropertyChangedEventArgs args)
    {
        if (target is BaseControl control) control.RefreshFit();
        else if (target is ResponsiveFitStatusPanel panel) panel.InvalidateMeasure();
    }
}
