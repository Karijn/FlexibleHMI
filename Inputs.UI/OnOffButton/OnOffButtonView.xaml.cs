using Inputs.UI.OnOffButton;
using System.Windows.Controls;

namespace Inputs.UI;

/// <summary>Displays the on-off button input editor.</summary>
public partial class OnOffButtonView : UserControl
{
    /// <summary>Creates the on-off button input editor.</summary>
    public OnOffButtonView()
    {
        InitializeComponent();
        _ = new OnOffButtonResizeController(this, ControlLayout, ResizeGrip);
    }
}
