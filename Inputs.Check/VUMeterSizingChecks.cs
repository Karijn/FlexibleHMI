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

internal static class VUMeterSizingChecks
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
        variables.Set("level", 20d);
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
        var type = typeof(VUMeterView).Assembly.GetType("VUMeter.UI.VUMeterViewModel", true)!;
        var model = (TreeItemNode)Activator.CreateInstance(type, variables)!;
        ((IDocumentItemDetached)model).OnDocumentItemReattached();
        var view = new VUMeterView { DataContext = model };
        var details = new VUMeterDetails { DataContext = model };
        var host = new StackPanel();
        host.Children.Add(view);
        var state = new EditState();
        var window = new Window { Width = 1000, Height = 800, Content = host, DataContext = state, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            var border = (Border)view.FindName("MeterBorder");
            var grip = (Thumb)view.FindName("ResizeGrip");
            var lockEditor = (CheckBox)details.FindName("KeepAspectRatioEditor");
            Check(Math.Abs(border.ActualWidth - 500) < 0.1 && Math.Abs(border.ActualHeight - 300) < 0.1 && grip.IsVisible && lockEditor.IsChecked == true, "default standalone size and aspect lock");
            var dirty = 0;
            ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
            grip.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            grip.RaiseEvent(new DragDeltaEventArgs(100, 0) { RoutedEvent = Thumb.DragDeltaEvent });
            grip.RaiseEvent(new DragCompletedEventArgs(100, 0, false) { RoutedEvent = Thumb.DragCompletedEvent });
            Pump();
            Check(Math.Abs(border.ActualWidth - 600) < 0.1 && Math.Abs(border.ActualHeight - 360) < 0.1 && dirty > 0, "locked resize and dirty notification");
            var labels = (Canvas)view.FindName("ScaleLabels");
            var label = labels.Children.OfType<TextBlock>().First();
            var transform = label.TransformToAncestor(view).TransformBounds(new Rect(0, 0, label.ActualWidth, label.ActualHeight));
            Check(Math.Abs(transform.Width - label.ActualWidth) < 0.01 && Math.Abs(transform.Height - label.ActualHeight) < 0.01, "scale text is not scaled");
            lockEditor.IsChecked = false;
            grip.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            grip.RaiseEvent(new DragDeltaEventArgs(50, 20) { RoutedEvent = Thumb.DragDeltaEvent });
            grip.RaiseEvent(new DragCompletedEventArgs(50, 20, false) { RoutedEvent = Thumb.DragCompletedEvent });
            Pump();
            Check(Math.Abs(border.ActualWidth - 650) < 0.1 && Math.Abs(border.ActualHeight - 380) < 0.1, "unlocked resize changes dimensions independently");
            var unlocked = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == unlocked.GetRawText(), "copy retains unlocked size");
            lockEditor.IsChecked = true;
            ((ITreeItemDocumentData)model).LoadDocumentData(unlocked);
            Check(lockEditor.IsChecked == false, "explicit unlocked setting is restored");
            lockEditor.IsChecked = true;
            var widthSelector = (PropertyValueSelector)details.FindName("WidthSelector");
            var width = (TextBox)widthSelector.FindName("LiteralEditor");
            width.Text = "325";
            Check(Math.Abs((double)type.GetProperty("PlotHeight")!.GetValue(model)! - 190) < 0.001, "width editor preserves ratio");
            var heightSelector = (PropertyValueSelector)details.FindName("HeightSelector");
            var height = (TextBox)heightSelector.FindName("LiteralEditor");
            height.Text = "380";
            Check(Math.Abs((double)type.GetProperty("PlotWidth")!.GetValue(model)! - 650) < 0.001, "height editor preserves ratio");
            var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
            var legacyData = JsonNode.Parse(saved.GetRawText())!.AsObject();
            legacyData.Remove("PlotWidth"); legacyData.Remove("PlotHeight"); legacyData.Remove("KeepAspectRatio");
            using var legacy = JsonDocument.Parse(legacyData.ToJsonString());
            ((ITreeItemDocumentData)model).LoadDocumentData(legacy.RootElement);
            Check((double)type.GetProperty("PlotWidth")!.GetValue(model)! == 500 && (double)type.GetProperty("PlotHeight")!.GetValue(model)! == 300 && (bool)type.GetProperty("KeepAspectRatio")!.GetValue(model)!, "legacy size defaults");
            ((ITreeItemDocumentData)model).LoadDocumentData(saved);
            var invalidData = JsonNode.Parse(saved.GetRawText())!.AsObject();
            invalidData["PlotHeight"] = 0;
            using var invalid = JsonDocument.Parse(invalidData.ToJsonString());
            var rejected = false;
            try { ((ITreeItemDocumentData)model).LoadDocumentData(invalid.RootElement); }
            catch (System.IO.InvalidDataException) { rejected = true; }
            Check(rejected && ((ITreeItemDocumentData)model).SaveDocumentData().GetRawText() == saved.GetRawText(), "invalid saved size rejected atomically");
            width.Text = "0";
            Check(((string)type.GetProperty("WidthStatus")!.GetValue(model)!).Length > 0 && Math.Abs((double)type.GetProperty("PlotWidth")!.GetValue(model)! - 650) < 0.001, "invalid editor input rejected");
            width.Text = "650";
            variables.Set("sizes", new PropertyManager.Interfaces.StructValue("Size", new Dictionary<string, object?> { ["width"] = 700d, ["height"] = 250 }));
            host.Children.Add(details);
            Pump();
            var widthSource = (ComboBox)widthSelector.FindName("SourceSelector");
            var heightSource = (ComboBox)heightSelector.FindName("SourceSelector");
            void Select(ComboBox combo, string label) => combo.SelectedItem = combo.Items.Cast<object>().Single(item => (string)item.GetType().GetProperty("DisplayName")!.GetValue(item)! == label);
            Select(widthSource, "Property: sizes.width");
            Select(heightSource, "Property: sizes.height");
            Pump();
            Check(Math.Abs(border.ActualWidth - 700) < 0.1 && Math.Abs(border.ActualHeight - 250) < 0.1 && !grip.IsVisible, "bound dimensions drive layout and disable resize grip");
            var boundSaved = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == boundSaved.GetRawText(), "bound dimensions survive copy");
            Check(((IPropertyUsageProvider)model).GetPropertyReferences().Count(reference => reference.RootPropertyName == "sizes") == 2, "bound size usages include struct root");
            var beforeLive = dirty;
            Task.Run(() => variables.TrySetStructField("sizes", "width", 800d)).GetAwaiter().GetResult();
            Pump();
            Check(Math.Abs(border.ActualWidth - 800) < 0.1 && dirty == beforeLive, "worker property update changes size without dirtying document");
            host.Children.Remove(details);
            Pump();
            variables.TrySetStructField("sizes", "width", 900d);
            Pump();
            Check(Math.Abs(border.ActualWidth - 900) < 0.1, "bound dimension updates while settings are unloaded");
            host.Children.Add(details);
            Pump();
            variables.TrySetStructField("sizes", "width", 0d);
            Pump();
            Check(Math.Abs(border.ActualWidth - 650) < 0.1 && ((string)type.GetProperty("WidthStatus")!.GetValue(model)!).Length > 0, "invalid bound size reports fallback");
            variables.Set("sizes", new PropertyManager.Interfaces.StructValue("Size", new Dictionary<string, object?> { ["width"] = true, ["height"] = 250 }));
            Pump();
            Check(Math.Abs(border.ActualWidth - 650) < 0.1 && ((string)type.GetProperty("WidthStatus")!.GetValue(model)!).Length > 0, "wrong size property type reports fallback");
            variables.Remove("sizes");
            Pump();
            Check(Math.Abs(border.ActualHeight - 380) < 0.1 && ((string)type.GetProperty("HeightStatus")!.GetValue(model)!).Length > 0, "missing bound size reports fallback");
            variables.Set("sizes", new PropertyManager.Interfaces.StructValue("Size", new Dictionary<string, object?> { ["width"] = 700d, ["height"] = 250 }));
            Pump();
            Check(Math.Abs(border.ActualWidth - 700) < 0.1 && Math.Abs(border.ActualHeight - 250) < 0.1, "restored size properties recover");
            widthSource.SelectedIndex = 0;
            width.Text = "640";
            Pump();
            Check(Math.Abs(border.ActualWidth - 640) < 0.1 && Math.Abs(border.ActualHeight - 250) < 0.1 && !grip.IsVisible, "direct dimension remains independent of bound dimension");
            width.Text = "650";
            heightSource.SelectedIndex = 0;
            Pump();
            Check(Math.Abs(border.ActualWidth - 650) < 0.1 && Math.Abs(border.ActualHeight - 380) < 0.1 && grip.IsVisible, "direct dimensions restored and grip reenabled");
            ((ITreeItemDocumentData)model).LoadDocumentData(boundSaved);
            Pump();
            Check(Math.Abs(border.ActualWidth - 700) < 0.1 && Math.Abs(border.ActualHeight - 250) < 0.1, "saved property dimensions restore");
            ((ITreeItemDocumentData)model).LoadDocumentData(saved);
            host.Children.Remove(details);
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
            var nested = Descendants(gridView).OfType<VUMeterView>().Single();
            var layout = (OscilloscopeLayout)nested.FindName("MeterLayout");
            border = (Border)nested.FindName("MeterBorder");
            Check(layout.FitCell && Math.Abs(border.ActualWidth / border.ActualHeight - 650d / 380) < 0.01 && border.ActualWidth <= layout.ActualWidth + 0.1 && border.ActualHeight <= layout.ActualHeight + 0.1, "locked meter fits grid cell");
            grid.GetType().GetProperty("Width")!.SetValue(grid, 200d);
            Pump();
            Check(Math.Abs(border.ActualWidth / border.ActualHeight - 650d / 380) < 0.01 && border.ActualWidth < 200, "locked meter follows narrow cell");
            type.GetProperty("KeepAspectRatio")!.SetValue(model, false);
            Pump();
            Check(Math.Abs(border.ActualWidth - layout.ActualWidth) < 0.1 && Math.Abs(border.ActualHeight - layout.ActualHeight) < 0.1, "unlocked meter fills cell");
            var previous = border.ActualWidth;
            grid.GetType().GetProperty("Width")!.SetValue(grid, 600d);
            Pump();
            Check(border.ActualWidth > previous + 100, "meter follows live grid resizing");
            state.IsEditMode = true;
            Pump();
            Check(!((Thumb)nested.FindName("ResizeGrip")).IsVisible, "grid hides standalone grip");
            grid.Children.Remove(model);
            host.Children.Remove(gridView);
            host.Children.Add(view);
            Pump();
            Check(!((OscilloscopeLayout)view.FindName("MeterLayout")).FitCell && grip.IsVisible && Math.Abs(((Border)view.FindName("MeterBorder")).ActualWidth - 650) < 0.1, "moving outside grid restores standalone size");
        }
        finally { ((IDocumentItemDetached)model).OnDocumentItemDetached(); window.Close(); }
    }
}
