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

internal static class LedBarSizingChecks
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
        variables.Set("level", 50d);
        var services = new ServiceCollection();
        services.AddSingleton<PropertyManager.Interfaces.IVariableHandler>(variables);
        var resources = new ResourceDictionary { ["DefaultDetailsTemplate"] = new DataTemplate() };
        services.AddSingleton(resources);
        var meters = new VUMeter.UI.AddinRegistrator();
        var containers = new Containers.UI.AddinRegistrator();
        meters.RegisterAddIn(services);
        containers.RegisterAddIn(services);
        using var provider = services.BuildServiceProvider();
        meters.InitializeAddIn(provider, new DataTemplateManager(resources));
        containers.InitializeAddIn(provider, new DataTemplateManager(resources));
        var type = typeof(LedBarView).Assembly.GetType("VUMeter.UI.LedBarViewModel", true)!;
        var model = (TreeItemNode)Activator.CreateInstance(type, variables)!;
        ((IDocumentItemDetached)model).OnDocumentItemReattached();
        var view = new LedBarView { DataContext = model };
        var details = new LedBarDetails { DataContext = model };
        var host = new StackPanel();
        host.Children.Add(view);
        var state = new EditState();
        var window = new Window { Width = 900, Height = 750, Content = host, DataContext = state, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            var display = Descendants(view).OfType<LedBarDisplay>().Single();
            var border = (Border)view.FindName("MeterBorder");
            var grip = (Thumb)view.FindName("ResizeGrip");
            var layout = (OscilloscopeLayout)view.FindName("MeterLayout");
            var lockEditor = (CheckBox)((PropertyValueSelector)details.FindName("AspectSelector")).FindName("BooleanEditor");
            Check(Math.Abs(border.ActualWidth - 180) < 0.1 && Math.Abs(border.ActualHeight - 300) < 0.1 && grip.IsVisible && lockEditor.IsChecked == true, "default dimensions and enabled aspect lock");
            var dirty = 0;
            ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
            grip.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            grip.RaiseEvent(new DragDeltaEventArgs(60, 0) { RoutedEvent = Thumb.DragDeltaEvent });
            grip.RaiseEvent(new DragCompletedEventArgs(60, 0, false) { RoutedEvent = Thumb.DragCompletedEvent });
            Pump();
            Check(Math.Abs(border.ActualWidth - 240) < 0.1 && Math.Abs(border.ActualHeight - 400) < 0.1 && dirty > 0, "aspect-locked resize updates size and document");
            var width = (TextBox)((PropertyValueSelector)details.FindName("WidthSelector")).FindName("LiteralEditor");
            width.Text = "150";
            width.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(Math.Abs((double)type.GetProperty("PlotHeight")!.GetValue(model)! - 250) < 0.001, "width editor preserves ratio");
            var height = (TextBox)((PropertyValueSelector)details.FindName("HeightSelector")).FindName("LiteralEditor");
            height.Text = "400";
            height.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(Math.Abs((double)type.GetProperty("PlotWidth")!.GetValue(model)! - 240) < 0.001, "height editor preserves ratio");
            lockEditor.IsChecked = false;
            grip.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            grip.RaiseEvent(new DragDeltaEventArgs(30, 25) { RoutedEvent = Thumb.DragDeltaEvent });
            grip.RaiseEvent(new DragCompletedEventArgs(30, 25, false) { RoutedEvent = Thumb.DragCompletedEvent });
            Pump();
            Check(Math.Abs(border.ActualWidth - 270) < 0.1 && Math.Abs(border.ActualHeight - 425) < 0.1, "unlocked resize changes dimensions independently");
            var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "copy retains size settings");
            var legacyData = JsonNode.Parse(saved.GetRawText())!.AsObject();
            legacyData.Remove("PlotWidth"); legacyData.Remove("PlotHeight"); legacyData.Remove("KeepAspectRatio");
            using var legacy = JsonDocument.Parse(legacyData.ToJsonString());
            ((ITreeItemDocumentData)model).LoadDocumentData(legacy.RootElement);
            Check((double)type.GetProperty("PlotWidth")!.GetValue(model)! == 180 && (double)type.GetProperty("PlotHeight")!.GetValue(model)! == 300 && (bool)type.GetProperty("KeepAspectRatio")!.GetValue(model)!, "legacy size defaults");
            ((ITreeItemDocumentData)model).LoadDocumentData(saved);
            var invalidData = JsonNode.Parse(saved.GetRawText())!.AsObject();
            invalidData["PlotWidth"] = 0;
            using var invalid = JsonDocument.Parse(invalidData.ToJsonString());
            var rejected = false;
            try { ((ITreeItemDocumentData)model).LoadDocumentData(invalid.RootElement); }
            catch (System.IO.InvalidDataException) { rejected = true; }
            Check(rejected && ((ITreeItemDocumentData)model).SaveDocumentData().GetRawText() == saved.GetRawText(), "invalid saved size rejected atomically");
            width.Text = "0";
            width.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(((string)type.GetProperty("WidthSource")!.GetValue(model)!.GetType().GetProperty("Status")!.GetValue(type.GetProperty("WidthSource")!.GetValue(model)!)!).Length > 0 && Math.Abs((double)type.GetProperty("PlotWidth")!.GetValue(model)! - 270) < 0.001, "invalid editor input rejected");
            type.GetProperty("KeepAspectRatio")!.SetValue(model, true);
            state.IsEditMode = false;
            Pump();
            Check(!grip.IsVisible, "standalone grip hidden outside edit mode");
            host.Children.Remove(view);
            var grid = provider.GetRequiredKeyedService<TreeItemNode>("grid-container");
            grid.GetType().GetProperty("Width")!.SetValue(grid, 400d);
            grid.GetType().GetProperty("Height")!.SetValue(grid, 400d);
            grid.GetType().GetProperty("RowCount")!.SetValue(grid, 1);
            grid.GetType().GetProperty("ColumnCount")!.SetValue(grid, 1);
            grid.GetType().GetProperty("ShowGrabber")!.SetValue(grid, false);
            grid.Children.Add(model);
            var gridView = new GridContainerView { DataContext = grid };
            host.Children.Add(gridView);
            Pump();
            var nested = Descendants(gridView).OfType<LedBarView>().Single();
            layout = (OscilloscopeLayout)nested.FindName("MeterLayout");
            border = (Border)nested.FindName("MeterBorder");
            display = Descendants(nested).OfType<LedBarDisplay>().Single();
            Check(layout.FitCell && Math.Abs(border.ActualWidth / border.ActualHeight - 270d / 425) < 0.01 && border.ActualWidth <= layout.ActualWidth + 0.1 && border.ActualHeight <= layout.ActualHeight + 0.1,
                $"aspect-locked display fits grid cell: ratio={border.ActualWidth / border.ActualHeight}, border={border.ActualWidth}x{border.ActualHeight}, layout={layout.ActualWidth}x{layout.ActualHeight}, fit={layout.FitCell}");
            grid.GetType().GetProperty("Width")!.SetValue(grid, 200d);
            Pump();
            Check(Math.Abs(border.ActualWidth / border.ActualHeight - 270d / 425) < 0.01 && border.ActualWidth < 200, "aspect lock maintained in narrow cell");
            type.GetProperty("KeepAspectRatio")!.SetValue(model, false);
            Pump();
            Check(Math.Abs(border.ActualWidth - layout.ActualWidth) < 0.1 && Math.Abs(border.ActualHeight - layout.ActualHeight) < 0.1, "unlocked display fills grid cell");
            var previous = border.ActualWidth;
            grid.GetType().GetProperty("Width")!.SetValue(grid, 600d);
            Pump();
            Check(border.ActualWidth > previous + 100, "display follows live grid resizing");
            state.IsEditMode = true;
            Pump();
            Check(!((Thumb)nested.FindName("ResizeGrip")).IsVisible, "grid hides standalone grip");
            grid.Children.Remove(model);
            host.Children.Remove(gridView);
            host.Children.Add(view);
            Pump();
            layout = (OscilloscopeLayout)view.FindName("MeterLayout");
            border = (Border)view.FindName("MeterBorder");
            Check(!layout.FitCell && grip.IsVisible && Math.Abs(border.ActualWidth - 270) < 0.1, "moving outside grid restores standalone size");
        }
        finally { ((IDocumentItemDetached)model).OnDocumentItemDetached(); window.Close(); }
    }
}
