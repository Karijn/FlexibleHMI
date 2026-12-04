using System.Windows.Controls;

namespace VUMeter.UI;
/// <summary>
/// Provides the WPF view used to configure and display an XY plot.
/// </summary>
public partial class XYControlView : UserControl
{
    /// <summary>
    /// Initializes a new instance of the XY control view.
    /// </summary>
    public XYControlView()
    {
        InitializeComponent();
        _ = new OscilloscopeResizeController(this, PlotLayout, ResizeGrip);
    }
}
