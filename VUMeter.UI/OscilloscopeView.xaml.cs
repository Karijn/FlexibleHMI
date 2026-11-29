using System.Windows.Controls;

namespace VUMeter.UI;
/// <summary>
/// Provides the WPF view used to configure and display oscilloscope channels.
/// </summary>
public partial class OscilloscopeView : UserControl
{
    /// <summary>Initializes a new instance of the oscilloscope view.</summary>
    public OscilloscopeView()
    {
        InitializeComponent();
        _ = new PlotResizeController(this, PlotLayout, ResizeGrip);
    }
}
