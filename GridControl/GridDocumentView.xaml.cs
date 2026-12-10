using System.Windows;
using System.Windows.Controls;
using FlexibleHMI.Interfaces;

namespace GridControl;

public partial class GridDocumentView : UserControl
{
    public GridDocumentView() => InitializeComponent();

    private void Cell_DragOver(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(typeof(TreeDragData))) return;
        var data = (TreeDragData)e.Data.GetData(typeof(TreeDragData))!;
        e.Effects = data.Option is not null || e.KeyStates.HasFlag(DragDropKeyStates.ControlKey) ? DragDropEffects.Copy : DragDropEffects.Move;
        e.Handled = true;
    }

    private void Grid_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(typeof(TreeDragData))) return;
        e.Handled = true;
        if (DataContext is not GridControlViewModel model || sender is not CellGridPanel panel ||
            !panel.TryGetCellAt(e.GetPosition(panel), out var row, out var column))
        {
            e.Effects = DragDropEffects.None;
            return;
        }
        var data = (TreeDragData)e.Data.GetData(typeof(TreeDragData))!;
        var copy = data.Option is not null || e.KeyStates.HasFlag(DragDropKeyStates.ControlKey);
        var request = new GridDropRequest(data, model, row, column, copy);
        RaiseEvent(request);
        e.Effects = request.Succeeded ? (copy ? DragDropEffects.Copy : DragDropEffects.Move) : DragDropEffects.None;
    }

    private void Cell_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(typeof(TreeDragData))) return;
        e.Handled = true;
        if (DataContext is not GridControlViewModel model || (sender as FrameworkElement)?.DataContext is not GridCellDefinition cell)
        {
            e.Effects = DragDropEffects.None;
            return;
        }
        var data = (TreeDragData)e.Data.GetData(typeof(TreeDragData))!;
        var copy = data.Option is not null || e.KeyStates.HasFlag(DragDropKeyStates.ControlKey);
        var request = new GridDropRequest(data, model, cell.EffectiveRow, cell.EffectiveColumn, copy) { Cell = cell };
        RaiseEvent(request);
        e.Effects = request.Succeeded ? (copy ? DragDropEffects.Copy : DragDropEffects.Move) : DragDropEffects.None;
    }
}
