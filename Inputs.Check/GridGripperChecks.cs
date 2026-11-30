using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Containers.UI;
using FlexibleHMI.Interfaces;

internal static class GridGripperChecks
{
    private sealed class EditState : INotifyPropertyChanged
    {
        private bool _isEditMode;
        public bool IsEditMode
        {
            get => _isEditMode;
            set { _isEditMode = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsEditMode))); }
        }
        public event PropertyChangedEventHandler? PropertyChanged;
    }

    private static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }

    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var type = typeof(GridContainerView).Assembly.GetType("Containers.UI.GridContainerViewModel", true)!;
        var model = (TreeItemNode)Activator.CreateInstance(type, new PropertyManager.VariableHandler())!;
        type.GetProperty("Width")!.SetValue(model, 300d);
        type.GetProperty("Height")!.SetValue(model, 200d);
        var state = new EditState();
        var view = new GridContainerView { DataContext = model };
        var window = new Window { Width = 500, Height = 400, Content = view, DataContext = state, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            var overlay = (Canvas)view.FindName("TrackGrippers");
            Check(overlay.Visibility == Visibility.Collapsed, "grid grippers hidden outside edit mode");
            state.IsEditMode = true;
            Pump();
            var grid = Descendants(view).OfType<GridContainerPanel>().Single();
            var handles = overlay.Children.OfType<Thumb>().ToArray();
            Check(handles.Length == 8 && handles.All(handle => handle.IsVisible), "edit mode shows two grippers per track");
            var dirty = 0;
            ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
            var rowSize = grid.RowDefinitions[0].ActualHeight;
            var columnSize = grid.ColumnDefinitions[0].ActualWidth;
            var rowHandles = handles.Where(handle => Equals(handle.ToolTip, "Resize row 0")).OrderBy(Canvas.GetLeft).ToArray();
            var columnHandles = handles.Where(handle => Equals(handle.ToolTip, "Resize column 0")).OrderBy(Canvas.GetTop).ToArray();
            Check(rowHandles.Length == 2 && columnHandles.Length == 2 &&
                  Canvas.GetLeft(rowHandles[0]) < Canvas.GetLeft(rowHandles[1]) &&
                  Canvas.GetTop(columnHandles[0]) < Canvas.GetTop(columnHandles[1]) &&
                  Canvas.GetTop(rowHandles[0]) == Canvas.GetTop(rowHandles[1]) &&
                  Canvas.GetLeft(columnHandles[0]) == Canvas.GetLeft(columnHandles[1]), "paired grippers align on opposite edges");
            var row = rowHandles[1];
            var column = columnHandles[1];
            row.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            row.RaiseEvent(new DragDeltaEventArgs(0, 20) { RoutedEvent = Thumb.DragDeltaEvent });
            row.RaiseEvent(new DragCompletedEventArgs(0, 20, false) { RoutedEvent = Thumb.DragCompletedEvent });
            Pump();
            column.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            column.RaiseEvent(new DragDeltaEventArgs(25, 0) { RoutedEvent = Thumb.DragDeltaEvent });
            column.RaiseEvent(new DragCompletedEventArgs(25, 0, false) { RoutedEvent = Thumb.DragCompletedEvent });
            Pump();
            var rows = (GridLength?[])type.GetProperty("RowSizes")!.GetValue(model)!;
            var columns = (GridLength?[])type.GetProperty("ColumnSizes")!.GetValue(model)!;
            Check(rows[0] is { IsAbsolute: true } r && Math.Abs(r.Value - rowSize - 20) < 0.001 &&
                  columns[0] is { IsAbsolute: true } c && Math.Abs(c.Value - columnSize - 25) < 0.001 && dirty >= 2,
                  "drag updates independent pixel overrides and marks document dirty");
            Check(Math.Abs(grid.RowDefinitions[0].ActualHeight - rows[0]!.Value.Value) < 0.001 &&
                  Math.Abs(grid.ColumnDefinitions[0].ActualWidth - columns[0]!.Value.Value) < 0.001,
                  "dragged sizes update the actual grid");
            rowSize = grid.RowDefinitions[0].ActualHeight;
            columnSize = grid.ColumnDefinitions[0].ActualWidth;
            rowHandles[0].RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            rowHandles[0].RaiseEvent(new DragDeltaEventArgs(0, 10) { RoutedEvent = Thumb.DragDeltaEvent });
            rowHandles[0].RaiseEvent(new DragCompletedEventArgs(0, 10, false) { RoutedEvent = Thumb.DragCompletedEvent });
            Pump();
            columnHandles[0].RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            columnHandles[0].RaiseEvent(new DragDeltaEventArgs(15, 0) { RoutedEvent = Thumb.DragDeltaEvent });
            columnHandles[0].RaiseEvent(new DragCompletedEventArgs(15, 0, false) { RoutedEvent = Thumb.DragCompletedEvent });
            Pump();
            rows = (GridLength?[])type.GetProperty("RowSizes")!.GetValue(model)!;
            columns = (GridLength?[])type.GetProperty("ColumnSizes")!.GetValue(model)!;
            Check(Math.Abs(rows[0]!.Value.Value - rowSize - 10) < 0.001 && Math.Abs(columns[0]!.Value.Value - columnSize - 15) < 0.001,
                  "left and top grippers resize the same tracks");
            var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "track sizes survive copy");
            var restored = (TreeItemNode)Activator.CreateInstance(type, new PropertyManager.VariableHandler())!;
            ((ITreeItemDocumentData)restored).LoadDocumentData(saved);
            Check(((ITreeItemDocumentData)restored).SaveDocumentData().GetRawText() == saved.GetRawText(), "track sizes survive save and load");
            row.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            state.IsEditMode = false;
            Pump();
            var before = ((ITreeItemDocumentData)model).SaveDocumentData().GetRawText();
            row.RaiseEvent(new DragDeltaEventArgs(0, 30) { RoutedEvent = Thumb.DragDeltaEvent });
            Check(overlay.Visibility == Visibility.Collapsed && ((ITreeItemDocumentData)model).SaveDocumentData().GetRawText() == before,
                  "hidden grippers cannot change track sizes");
            state.IsEditMode = true;
            type.GetProperty("RowCount")!.SetValue(model, 3);
            Pump();
            Check(overlay.Children.Count == 10, "grippers follow track count changes");
            var lastRow = overlay.Children.OfType<Thumb>().First(handle => Equals(handle.ToolTip, "Resize row 2"));
            var lastSize = grid.RowDefinitions[2].ActualHeight;
            lastRow.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            lastRow.RaiseEvent(new DragDeltaEventArgs(0, -1000) { RoutedEvent = Thumb.DragDeltaEvent });
            lastRow.RaiseEvent(new DragCompletedEventArgs(0, -1000, false) { RoutedEvent = Thumb.DragCompletedEvent });
            Pump();
            rows = (GridLength?[])type.GetProperty("RowSizes")!.GetValue(model)!;
            Check(lastSize >= 0 && rows[2] is { IsAbsolute: true, Value: 1 }, "last row gripper enforces a positive minimum");
        }
        finally { window.Close(); }
    }
}
