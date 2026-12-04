using System.Windows.Controls;

namespace Inputs.UI.Potmeter;

/// <summary>Displays the potentiometer input editor.</summary>
public partial class PotentiometerView : UserControl
{
    /// <summary>Creates the potentiometer input editor.</summary>
    public PotentiometerView()
    {
        InitializeComponent();
        _ = new PotentiometerResizeController(this, ControlLayout, ResizeGrip);
    }
}
