using System.Windows.Controls;

namespace Inputs.UI.JoyStick;

/// <summary>Displays the joystick input editor.</summary>
public partial class JoystickView : UserControl
{
    /// <summary>Creates the joystick input editor.</summary>
    public JoystickView()
    {
        InitializeComponent();
        _ = new JoyStickResizeController(this, ControlLayout, ResizeGrip);
    }
}
