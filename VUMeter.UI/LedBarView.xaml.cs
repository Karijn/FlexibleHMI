using System.Windows.Controls;

namespace VUMeter.UI;

/// <summary>Displays the LED bar meter.</summary>
public partial class LedBarView : UserControl
{
    /// <summary>Creates the LED bar view.</summary>
    public LedBarView()
    {
        InitializeComponent();
        _ = new LedBarResizeController(this, MeterLayout, ResizeGrip);
    }
}
