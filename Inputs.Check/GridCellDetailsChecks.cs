using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using FlexibleHMI.Interfaces;
using GridControl;
using JoystickControl;
using VariabeleManager;

internal static class GridCellDetailsChecks
{
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }

    public static void Run()
    {
        var variables = new VariableHandler();
        var model = new GridControlViewModel(variables);
        var one = new JoystickViewModel(variables) { Name = "First" };
        var two = new JoystickViewModel(variables) { Name = "Second" };
        var three = new JoystickViewModel(variables) { Name = "Third" };
        model.Children.Add(one); model.Children.Add(two); model.Children.Add(three);
        var firstCell = model.Cells[0]; var secondCell = model.Cells[1];
        model.Assignments[1].Cell = secondCell;
        var details = new GridDetails { DataContext = model };
        var window = new Window { Content = details, Width = 700, Height = 800, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            ItemsControl List(GridCellDefinition cell) => Descendants(details).OfType<ItemsControl>().Single(item => ReferenceEquals(item.DataContext, cell) && ReferenceEquals(item.ItemsSource, cell.ControlAssignments));
            ComboBox Editor(GridChildAssignment assignment) => Descendants(details).OfType<ComboBox>().Single(item => ReferenceEquals(item.DataContext, assignment) && item.GetBindingExpression(ComboBox.SelectedItemProperty)?.ParentBinding.Path.Path == "Cell");
            Check(List(firstCell).Items.Cast<GridChildAssignment>().Select(item => item.Node).SequenceEqual(new[] { one, three }), "first cell shows assigned controls in tree order");
            Check(List(secondCell).Items.Cast<GridChildAssignment>().Select(item => item.Node).SequenceEqual(new[] { two }), "second cell shows its control");
            Check(Editor(model.Assignments[0]).IsVisible && Editor(model.Assignments[1]).IsVisible, "assignments are visible without expanding cell settings");
            var saved = model.SaveDocumentData().GetRawText();
            int dirty = 0; model.DocumentDataChanged += (_, _) => dirty++;
            Editor(model.Assignments[0]).SetCurrentValue(ComboBox.SelectedItemProperty, secondCell); Pump();
            Check(model.Assignments[0].Cell == secondCell && firstCell.Children.SequenceEqual(new[] { three }) && secondCell.Children.SequenceEqual(new[] { one, two }), "selector moves the control to the target cell");
            Check(List(secondCell).Items.Cast<GridChildAssignment>().Select(item => item.Node).SequenceEqual(new[] { one, two }) && dirty > 0 && model.SaveDocumentData().GetRawText() != saved, "details update and assignment is persisted");
            model.Children.Move(1, 0); Pump();
            Check(List(secondCell).Items.Cast<GridChildAssignment>().Select(item => item.Node).SequenceEqual(new[] { two, one }) && secondCell.Children.SequenceEqual(new[] { two, one }), "tree reordering updates cell controls and UI");
            two.Name = "Renamed"; Pump();
            Check(Descendants(List(secondCell)).OfType<TextBlock>().Any(item => item.Text == "Renamed"), "control names update live");
            var reordered = model.SaveDocumentData();
            var restored = new GridControlViewModel(variables); restored.LoadDocumentData(reordered);
            restored.Children.Add(new JoystickViewModel(variables)); restored.Children.Add(new JoystickViewModel(variables)); restored.Children.Add(new JoystickViewModel(variables));
            Check(restored.Cells[1].ControlAssignments.Count == 2 && restored.Cells[0].ControlAssignments.Count == 1, "cell assignment lists restore after document load");
            var copy = (GridControlViewModel)model.Copy();
            Check(copy.Cells[1].ControlAssignments.Count == 2 && copy.Cells[0].ControlAssignments.Count == 1, "cell assignment lists restore after copy");
            model.RemoveCell(secondCell); Pump();
            Check(firstCell.ControlAssignments.Select(item => item.Node).SequenceEqual(model.Children), "removing a cell moves controls to fallback in tree order");
            foreach (var cell in model.Cells.ToArray()) model.RemoveCell(cell);
            Pump();
            Check(model.UnassignedControls.Select(item => item.Node).SequenceEqual(model.Children) && Descendants(details).OfType<ComboBox>().Count(item => item.DataContext is GridChildAssignment && item.IsVisible) == 3, "controls remain visible when no cells exist");
            var withoutCells = new GridControlViewModel(variables); withoutCells.LoadDocumentData(model.SaveDocumentData());
            withoutCells.Children.Add(new JoystickViewModel(variables)); withoutCells.Children.Add(new JoystickViewModel(variables)); withoutCells.Children.Add(new JoystickViewModel(variables));
            Check(withoutCells.UnassignedControls.Count == 3 && withoutCells.Assignments.All(item => item.Cell is null), "unassigned controls remain visible after reload");
            var newCell = model.AddCell(0, 0); Pump();
            Check(model.UnassignedControls.Count == 0 && List(newCell).Items.Count == 3 && newCell.Children.SequenceEqual(model.Children), "adding a cell restores all waiting controls");
            model.Children.Remove(one); Pump();
            Check(List(newCell).Items.Count == 2 && !newCell.Children.Contains(one), "removing a child updates the cell list");
        }
        finally { window.Close(); }
    }
}
