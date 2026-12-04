using System.Windows.Controls;

namespace Inputs.UI.CheckBox;

/// <summary>Displays the check box input editor.</summary>
public partial class CheckBoxView : UserControl
{
    /// <summary>Creates the check box input editor.</summary>
    public CheckBoxView()
    {
        InitializeComponent();
        _ = new RadioButtonResizeController(this, ControlLayout, ResizeGrip);
    }
}


