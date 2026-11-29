using System.Windows.Controls;

namespace Inputs.UI;

/// <summary>Displays the combo box input editor.</summary>
public partial class ComboBoxView : UserControl
{
    /// <summary>Creates the combo box input editor.</summary>
    public ComboBoxView()
    {
        InitializeComponent();
        _ = new InputResizeController(this, ControlLayout, ResizeGrip);
    }
}
