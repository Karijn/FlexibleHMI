using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Containers.UI;
using Controls.UI;
using FlexibleHMI.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using PropertyManager;
using VUMeter.UI;

internal static class OscilloscopeSizingChecks
{
    private sealed class EditState : INotifyPropertyChanged
    {
        private bool _isEditMode = true;
        public bool IsEditMode { get => _isEditMode; set { _isEditMode = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsEditMode))); } }
        public event PropertyChangedEventHandler? PropertyChanged;
    }
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame); }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }
    public static void Run()
    {
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var variables = new VariableHandler();
        var services = new ServiceCollection();
        services.AddSingleton<PropertyManager.Interfaces.IVariableHandler>(variables);
        var resources = new ResourceDictionary { ["DefaultDetailsTemplate"] = new DataTemplate() };
        services.AddSingleton(resources);
        var inputs = new VUMeter.UI.AddinRegistrator();
        var containers = new Containers.UI.AddinRegistrator();
        inputs.RegisterAddIn(services);
        containers.RegisterAddIn(services);
        using var provider = services.BuildServiceProvider();
        inputs.InitializeAddIn(provider, new DataTemplateManager(resources));
        containers.InitializeAddIn(provider, new DataTemplateManager(resources));
        var type = typeof(OscilloscopeView).Assembly.GetType("VUMeter.UI.OscilloscopeViewModel", true)!;
        var model = (TreeItemNode)Activator.CreateInstance(type, variables)!;
        var view = new OscilloscopeView { DataContext = model };
        var details = new OscilloscopeDetails { DataContext = model };
        var host = new StackPanel();
        host.Children.Add(view);
        var state = new EditState();
        var window = new Window { Width = 900, Height = 700, Content = host, DataContext = state, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            var plot = Descendants(view).OfType<OscilloscopePlot>().Single();
            var grip = (Thumb)view.FindName("ResizeGrip");
            Check(Math.Abs(plot.ActualWidth - 500) < 0.1 && Math.Abs(plot.ActualHeight - 320) < 0.1 && grip.IsVisible, "legacy standalone size and edit grip");
            var lockEditor = (CheckBox)((PropertyValueSelector)details.FindName("AspectSelector")).FindName("BooleanEditor");
            Check(lockEditor.IsChecked == true && (bool)type.GetProperty("KeepAspectRatio")!.GetValue(model)!, "new plot defaults to locked aspect ratio");
            var dirty = 0;
            ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
            lockEditor.IsChecked = false;
            var unlocked = ((ITreeItemDocumentData)model).SaveDocumentData();
            lockEditor.IsChecked = true;
            ((ITreeItemDocumentData)model).LoadDocumentData(unlocked);
            Check(lockEditor.IsChecked == false && !(bool)type.GetProperty("KeepAspectRatio")!.GetValue(model)!, "explicitly unlocked setting survives save and load");
            grip.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            grip.RaiseEvent(new DragDeltaEventArgs(100, 40) { RoutedEvent = Thumb.DragDeltaEvent });
            grip.RaiseEvent(new DragCompletedEventArgs(100, 40, false) { RoutedEvent = Thumb.DragCompletedEvent });
            Pump();
            Check(Math.Abs(plot.ActualWidth - 600) < 0.1 && Math.Abs(plot.ActualHeight - 360) < 0.1 && dirty > 0, "standalone drag updates size and document");
            lockEditor.IsChecked = true;
            Pump();
            grip.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            grip.RaiseEvent(new DragDeltaEventArgs(60, 0) { RoutedEvent = Thumb.DragDeltaEvent });
            grip.RaiseEvent(new DragCompletedEventArgs(60, 0, false) { RoutedEvent = Thumb.DragCompletedEvent });
            Pump();
            Check(Math.Abs(plot.ActualWidth - 660) < 0.1 && Math.Abs(plot.ActualHeight - 396) < 0.1, "aspect-locked drag retains ratio");
            var widthEditor = (TextBox)((PropertyValueSelector)details.FindName("WidthSelector")).FindName("LiteralEditor");
            widthEditor.Text = "550";
            widthEditor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Pump();
            Check(Math.Abs((double)type.GetProperty("PlotHeight")!.GetValue(model)! - 330) < 0.001, "width editor preserves locked ratio");
            var heightEditor = (TextBox)((PropertyValueSelector)details.FindName("HeightSelector")).FindName("LiteralEditor");
            heightEditor.Text = "396";
            heightEditor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Pump();
            Check(Math.Abs((double)type.GetProperty("PlotWidth")!.GetValue(model)! - 660) < 0.001, "height editor preserves locked ratio");
            var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "copy retains size settings");
            var old = JsonNode.Parse(saved.GetRawText())!.AsObject();
            old.Remove("PlotWidth"); old.Remove("PlotHeight"); old.Remove("KeepAspectRatio");
            using var legacy = JsonDocument.Parse(old.ToJsonString());
            ((ITreeItemDocumentData)model).LoadDocumentData(legacy.RootElement);
            Check((double)type.GetProperty("PlotWidth")!.GetValue(model)! == 500 && (bool)type.GetProperty("KeepAspectRatio")!.GetValue(model)!, "legacy size defaults");
            ((ITreeItemDocumentData)model).LoadDocumentData(saved);
            var invalid = JsonNode.Parse(saved.GetRawText())!.AsObject();
            invalid["PlotWidth"] = 0;
            using var invalidDocument = JsonDocument.Parse(invalid.ToJsonString());
            var rejected = false;
            try { ((ITreeItemDocumentData)model).LoadDocumentData(invalidDocument.RootElement); }
            catch (System.IO.InvalidDataException) { rejected = true; }
            Check(rejected && ((ITreeItemDocumentData)model).SaveDocumentData().GetRawText() == saved.GetRawText(), "invalid saved size rejected without changing settings");
            widthEditor.Text = "0";
            widthEditor.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(((string)type.GetProperty("WidthStatus")!.GetValue(model)!).Length > 0 && Math.Abs((double)type.GetProperty("PlotWidth")!.GetValue(model)! - 660) < 0.001, "invalid size editor rejected");
            state.IsEditMode = false;
            Pump();
            Check(!grip.IsVisible, "grip hidden outside edit mode");
            host.Children.Remove(view);
            var grid = provider.GetRequiredKeyedService<TreeItemNode>("grid-container");
            grid.GetType().GetProperty("Width")!.SetValue(grid, 400d);
            grid.GetType().GetProperty("Height")!.SetValue(grid, 300d);
            grid.GetType().GetProperty("RowCount")!.SetValue(grid, 1);
            grid.GetType().GetProperty("ColumnCount")!.SetValue(grid, 1);
            grid.GetType().GetProperty("ShowGrabber")!.SetValue(grid, false);
            grid.Children.Add(model);
            var gridView = new GridContainerView { DataContext = grid };
            host.Children.Add(gridView);
            Pump();
            var nested = Descendants(gridView).OfType<OscilloscopeView>().Single();
            var layout = (OscilloscopeLayout)nested.FindName("PlotLayout");
            plot = Descendants(nested).OfType<OscilloscopePlot>().Single();
            Check(layout.FitCell && Math.Abs(plot.ActualWidth / plot.ActualHeight - 660d / 396) < 0.01 && plot.ActualWidth <= layout.ActualWidth + 0.1 && plot.ActualHeight <= layout.ActualHeight + 0.1, "grid plot fits cell preserving ratio");
            grid.GetType().GetProperty("Width")!.SetValue(grid, 200d);
            Pump();
            Check(Math.Abs(plot.ActualWidth / plot.ActualHeight - 660d / 396) < 0.01 && plot.ActualWidth <= layout.ActualWidth + 0.1 && plot.ActualHeight <= layout.ActualHeight + 0.1,
                "aspect ratio remains correct after grid resize");
            type.GetProperty("KeepAspectRatio")!.SetValue(model, false);
            Pump();
            Check(Math.Abs(plot.ActualWidth - layout.ActualWidth) < 0.1 && Math.Abs(plot.ActualHeight - layout.ActualHeight) < 0.1, "unlocked plot fills grid cell");
            var before = plot.ActualWidth;
            grid.GetType().GetProperty("Width")!.SetValue(grid, 600d);
            Pump();
            Check(plot.ActualWidth > before + 100, "plot follows live grid resizing");
            grid.GetType().GetProperty("Width")!.SetValue(grid, 200d);
            Pump();
            Check(plot.ActualWidth < 200 && Math.Abs(plot.ActualWidth - layout.ActualWidth) < 0.1, "plot fits a cell narrower than its former minimum width");
            state.IsEditMode = true;
            Pump();
            Check(!((Thumb)nested.FindName("ResizeGrip")).IsVisible, "grid plot uses grid sizing instead of standalone grip");
            grid.Children.Remove(model);
            host.Children.Remove(gridView);
            host.Children.Add(view);
            Pump();
            Check(!((OscilloscopeLayout)view.FindName("PlotLayout")).FitCell && grip.IsVisible && Math.Abs(Descendants(view).OfType<OscilloscopePlot>().Single().ActualWidth - 660) < 0.1,
                "moving out of grid restores standalone size and grip");
        }
        finally { window.Close(); }
    }
}
