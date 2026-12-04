using FlexibleHMI.Interfaces;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace VariabeleManager.UI
{
    /// <summary>
    /// Interaction logic for VariabeleManagerView.xaml
    /// </summary>
    public partial class VariabeleManagerView : UserControl
    {
        /// <summary>Creates and initializes the Variable Manager view.</summary>
        public VariabeleManagerView()
        {
            InitializeComponent();
        }

        private void PropertyUsagesList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is DependencyObject source &&
                ItemsControl.ContainerFromElement(PropertyUsagesList, source) is ListViewItem { IsSelected: true, DataContext: VariabeleUsage usage } &&
                DataContext is VariabeleManagerViewModel viewModel)
            {
                viewModel.SelectPropertyUsage(usage);
            }
        }

        private void PropertyUsagesList_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key is Key.Enter or Key.Space && PropertyUsagesList.SelectedItem is VariabeleUsage usage &&
                DataContext is VariabeleManagerViewModel viewModel)
            {
                viewModel.SelectPropertyUsage(usage);
                e.Handled = true;
            }
        }
    }
}
