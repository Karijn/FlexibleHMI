using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using GridControl;
using VariabeleManager;

internal static class CellGridGripperChecks
{
    private sealed class EditState : INotifyPropertyChanged
    {
        private bool _isEditMode;
        public bool IsEditMode { get => _isEditMode; set { _isEditMode = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsEditMode))); } }
        public event PropertyChangedEventHandler? PropertyChanged;
    }

    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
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
    private static void Start(Thumb thumb) => thumb.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
    private static void Move(Thumb thumb, double x, double y) => thumb.RaiseEvent(new DragDeltaEventArgs(x, y) { RoutedEvent = Thumb.DragDeltaEvent });
    private static void End(Thumb thumb, bool canceled = false) => thumb.RaiseEvent(new DragCompletedEventArgs(0, 0, canceled) { RoutedEvent = Thumb.DragCompletedEvent });

    public static void Run()
    {
        var variables = new VariableHandler();
        var model = new GridControlViewModel(variables);
        var state = new EditState();
        var view = new GridDocumentView { DataContext = model };
        var window = new Window { Width = 600, Height = 500, Content = view, DataContext = state, ShowInTaskbar = false };
        var details = new GridDetails { DataContext = model };
        var detailsWindow = new Window { Width = 600, Height = 700, Content = details, ShowInTaskbar = false };
        window.Show(); detailsWindow.Show();
        try
        {
            Pump();
            var equalField = model.GridFields.OfType<GridBoolField>().Single(item => item.Label == "Equal row heights");
            var equalEditor = Descendants(details).OfType<CheckBox>().Single(item => ReferenceEquals(item.DataContext, equalField) && item.GetBindingExpression(CheckBox.IsCheckedProperty)?.ParentBinding.Path.Path == "Value");
            var rowSection = Descendants(details).OfType<Expander>().Single(item => item.Header is string text && text.StartsWith("Row heights"));
            rowSection.IsExpanded = true; Pump();
            var rowEditor = Descendants(details).OfType<TextBox>().Single(item => ReferenceEquals(item.DataContext, model.RowTracks[0].Field) && item.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == "Text");
            Check(equalEditor.IsChecked == true && rowEditor.Text == "", "details show initial track settings");
            var overlay = (Canvas)view.FindName("TrackGrippers");
            var panel = Descendants(view).OfType<CellGridPanel>().Single();
            Check(overlay.Visibility == Visibility.Collapsed, "grippers are hidden outside document edit mode");
            state.IsEditMode = true; Pump();
            Thumb[] Handles(string name) => overlay.Children.OfType<Thumb>().Where(thumb => AutomationProperties.GetName(thumb) == name).ToArray();
            Check(overlay.Children.Count == 8 && Handles("Resize row 1").Length == 2 && Handles("Resize column 1").Length == 2, "two accessible handles are shown per track");
            Check(VisualTreeHelper.HitTest(overlay, new Point(overlay.ActualWidth / 2, overlay.ActualHeight / 2)) is null, "overlay leaves the grid interior interactive");
            var row = Handles("Resize row 1")[0];
            var col = Handles("Resize column 1")[0];
            var initialRow = panel.RowDefinitions[0].ActualHeight;
            var initialCol = panel.ColumnDefinitions[0].ActualWidth;
            int dirty = 0;
            model.DocumentDataChanged += (_, _) => dirty++;
            Start(row); Move(row, 0, 20); End(row); Pump();
            Check(!model.EqualRowHeights && model.RowTracks[1].Size == "*" && model.EffectiveRowSizes[0] is { IsAbsolute: true } r && Math.Abs(r.Value - initialRow - 20) < .001, "drag converts equal rows and changes the dragged track");
            Check(Math.Abs(panel.RowDefinitions[0].ActualHeight - initialRow - 20) < .01 && Math.Abs(panel.RowDefinitions[1].ActualHeight - initialRow + 20) < .01, "rows visibly resize within the grid");
            Check(equalEditor.IsChecked == false && rowEditor.Text == model.RowTracks[0].Size, "details update when handles change equal sizing and track size");
            Start(col); Move(col, 15, 0); End(col); Pump();
            Check(!model.EqualColumnWidths && model.ColumnTracks[1].Size == "*" && model.EffectiveColumnSizes[0] is { IsAbsolute: true } c && Math.Abs(c.Value - initialCol - 15) < .001 && dirty > 0, "column drag updates the model and marks it dirty");
            Check(Math.Abs(panel.ColumnDefinitions[0].ActualWidth - initialCol - 15) < .01, "column layout updates");
            var saved = model.SaveDocumentData();
            var restored = new GridControlViewModel(variables); restored.LoadDocumentData(saved);
            Check(restored.RowTracks[0].Size == model.RowTracks[0].Size && restored.ColumnTracks[0].Size == model.ColumnTracks[0].Size && !restored.EqualRowHeights && !restored.EqualColumnWidths, "dragged sizes persist after save and load");
            Check(((GridControlViewModel)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "dragged sizes survive copy");
            var beforeCancel = model.RowTracks[0].Size;
            Start(row); Move(row, 0, -10); End(row, true); Pump();
            Check(model.RowTracks[0].Size == beforeCancel, "canceling a drag restores its original size");
            Start(row); Move(row, 0, 10); Move(row, 0, -10); End(row); Pump();
            Check(model.RowTracks[0].Size == beforeCancel, "dragging back to the starting position restores the size");
            state.IsEditMode = false; Pump();
            var before = model.SaveDocumentData().GetRawText();
            Start(row); Move(row, 0, 10); End(row); Pump();
            Check(overlay.Visibility == Visibility.Collapsed && model.SaveDocumentData().GetRawText() == before, "hidden handles cannot edit the document");
            state.IsEditMode = true;
            variables.Set("height", 50d); model.RowTracks[0].Binding.PropertyName = "height"; Pump();
            row = Handles("Resize row 1")[0];
            Check(!row.IsEnabled && ((string)row.ToolTip).Contains("bound"), "bound track is disabled with an explanation");
            before = model.SaveDocumentData().GetRawText(); Start(row); Move(row, 0, 10); End(row); Pump();
            Check(model.SaveDocumentData().GetRawText() == before && model.RowTracks[0].Binding.PropertyName == "height", "dragging never overwrites a binding");
            model.RowTracks[0].Binding.PropertyName = "";
            model.EqualRowHeights = true;
            variables.Set("equal", true); model.Bindings[nameof(model.EqualRowHeights)].PropertyName = "equal"; Pump();
            Check(!Handles("Resize row 1")[0].IsEnabled, "bound equal-size option prevents conversion");
            model.Bindings[nameof(model.EqualRowHeights)].PropertyName = "";
            model.RowTracks[1].Binding.PropertyName = "height"; Pump();
            Check(!Handles("Resize row 1")[0].IsEnabled, "equal-sized grid protects other bound tracks");
            model.RowTracks[1].Binding.PropertyName = "";
            Start(Handles("Resize row 1")[0]); Move(Handles("Resize row 1")[0], 0, 8); End(Handles("Resize row 1")[0], true); Pump();
            Check(model.EqualRowHeights && model.RowTracks[0].Size == beforeCancel, "canceling equal-size conversion restores the original settings");
            variables.Set("rows", 3); model.OnDocumentItemReattached(); model.Bindings[nameof(model.RowCount)].PropertyName = "rows"; Pump();
            Check(Handles("Resize row 3").Length == 2 && !Handles("Resize row 3")[0].IsEnabled, "additional variable-controlled tracks are shown but cannot be edited");
            model.Bindings[nameof(model.RowCount)].PropertyName = ""; model.RowCount = 3; Pump();
            Check(Handles("Resize row 3").Length == 2 && Handles("Resize row 3")[0].IsEnabled, "handles follow direct track count changes");
            var last = Handles("Resize row 3")[0]; Start(last); Move(last, 0, -10000); End(last); Pump();
            Check(model.RowTracks[2].Size == "1", "resize enforces a positive minimum");
            model.EqualRowHeights = true; model.RowTracks[2].Size = "73"; model.RowTracks[2].Binding.PropertyName = "height";
            variables.Set("rows", 2); model.Bindings[nameof(model.RowCount)].PropertyName = "rows"; Pump();
            row = Handles("Resize row 1")[0];
            Check(row.IsEnabled, "a hidden bound track does not prevent resizing visible tracks");
            Start(row); Move(row, 0, 5); End(row); Pump();
            Check(model.RowTracks[2].Size == "73" && model.RowTracks[2].Binding.PropertyName == "height", "equal conversion leaves hidden track settings untouched");
        }
        finally { detailsWindow.Close(); window.Close(); model.OnDocumentItemDetached(); }
    }
}
