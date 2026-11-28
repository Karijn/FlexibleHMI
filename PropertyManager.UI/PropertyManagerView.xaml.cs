using FlexibleHMI.Interfaces;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace PropertyManager.UI
{
    /// <summary>
    /// Interaction logic for PropertyManagerView.xaml
    /// </summary>
    public partial class PropertyManagerView : UserControl
    {
        /// <summary>Creates and initializes the Property Manager view.</summary>
        public PropertyManagerView()
        {
            InitializeComponent();
        }

        private void PropertyUsagesList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is DependencyObject source &&
                ItemsControl.ContainerFromElement(PropertyUsagesList, source) is ListViewItem { IsSelected: true, DataContext: PropertyUsage usage } &&
                DataContext is PropertyManagerViewModel viewModel)
            {
                viewModel.SelectPropertyUsage(usage);
            }
        }

        private void PropertyUsagesList_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key is Key.Enter or Key.Space && PropertyUsagesList.SelectedItem is PropertyUsage usage &&
                DataContext is PropertyManagerViewModel viewModel)
            {
                viewModel.SelectPropertyUsage(usage);
                e.Handled = true;
            }
        }
    }
}
