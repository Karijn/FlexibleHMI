using System.Windows;
using System.Windows.Controls;

namespace PointViewers;

public partial class PointViewerDocumentView : UserControl
{
    public PointViewerDocumentView() => InitializeComponent();
    private void Fit_Click(object sender, RoutedEventArgs e) => Plot.Fit();
    private void Reset_Click(object sender, RoutedEventArgs e) => Plot.Reset();
}
