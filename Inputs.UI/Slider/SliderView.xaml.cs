using System.Windows.Controls;

namespace Inputs.UI.Slider;

/// <summary>Displays the slider input editor.</summary>
public partial class SliderView : UserControl
{
    /// <summary>Creates the slider input editor.</summary>
    public SliderView()
    {
        InitializeComponent();
        _ = new SliderResizeController(this, ControlLayout, ResizeGrip);
    }
}
