using System.Windows.Controls;

namespace VUMeter.UI
{
    /// <summary>
    /// Interaction logic for VUMeterView.xaml
    /// </summary>
    public partial class VUMeterView : UserControl
    {
        /// <summary>
        /// Initializes a new instance of the VU meter view.
        /// </summary>
        public VUMeterView()
        {
            InitializeComponent();
            _ = new PlotResizeController(this, MeterLayout, ResizeGrip);
        }
    }
}
