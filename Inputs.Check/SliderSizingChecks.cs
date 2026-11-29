using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Containers.UI;
using FlexibleHMI.Interfaces;
using Inputs.UI.Slider;
using Microsoft.Extensions.DependencyInjection;
using PropertyManager;

internal static class SliderSizingChecks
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
        var inputs = new Inputs.UI.AddInRegistrator();
        var containers = new Containers.UI.AddinRegistrator();
        inputs.RegisterAddIn(services);
        containers.RegisterAddIn(services);
        using var provider = services.BuildServiceProvider();
        inputs.InitializeAddIn(provider, new DataTemplateManager(resources));
        containers.InitializeAddIn(provider, new DataTemplateManager(resources));
        var model = provider.GetRequiredKeyedService<TreeItemNode>("input-slider");
        var type = model.GetType();
        void Set(string name, object value) => type.GetProperty(name)!.SetValue(model, value);
        object Get(string name) => type.GetProperty(name)!.GetValue(model)!;
        Set("PropertyName", "level");
        ((IDocumentItemDetached)model).OnDocumentItemReattached();
        var view = new SliderView { DataContext = model };
        var details = new SliderDetails { DataContext = model };
        var host = new StackPanel();
        host.Children.Add(view);
        var state = new EditState();
        var window = new Window { Width = 900, Height = 750, Content = host, DataContext = state, ShowInTaskbar = false };
        window.Show();
        try
        {
            Pump();
            var content = (Grid)view.FindName("SliderContent");
            var layout = (SliderLayout)view.FindName("ControlLayout");
            var control = (System.Windows.Controls.Slider)view.FindName("InputSlider");
            var scale = Descendants(view).OfType<SliderScale>().Single();
            var grip = (Thumb)view.FindName("ResizeGrip");
            var lockEditor = (CheckBox)details.FindName("KeepAspectRatioEditor");
            Check(content.ActualWidth == 240 && content.ActualHeight == 48 && control.ActualWidth == 240 && grip.IsVisible && lockEditor.IsChecked == true, "default horizontal size and locked aspect ratio");
            var dirty = 0;
            ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
            grip.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            grip.RaiseEvent(new DragDeltaEventArgs(60, 0) { RoutedEvent = Thumb.DragDeltaEvent });
            grip.RaiseEvent(new DragCompletedEventArgs(60, 0, false) { RoutedEvent = Thumb.DragCompletedEvent });
            Pump();
            Check(Math.Abs(content.ActualWidth - 300) < 0.1 && Math.Abs(content.ActualHeight - 60) < 0.1 && dirty > 0, "locked resize and dirty notification");
            var width = (TextBox)details.FindName("SliderWidthEditor");
            var height = (TextBox)details.FindName("SliderHeightEditor");
            width.Text = "200"; width.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(Math.Abs((double)Get("SliderHeight") - 40) < 0.001, "width editor preserves ratio");
            height.Text = "60"; height.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(Math.Abs((double)Get("SliderWidth") - 300) < 0.001, "height editor preserves ratio");
            lockEditor.IsChecked = false;
            grip.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            grip.RaiseEvent(new DragDeltaEventArgs(20, 10) { RoutedEvent = Thumb.DragDeltaEvent });
            grip.RaiseEvent(new DragCompletedEventArgs(20, 10, false) { RoutedEvent = Thumb.DragCompletedEvent });
            Pump();
            Check(Math.Abs(content.ActualWidth - 320) < 0.1 && Math.Abs(content.ActualHeight - 70) < 0.1, "unlocked resize");
            Set("ShowScale", true);
            Pump();
            Check(scale.IsVisible && Math.Abs(scale.ActualWidth - control.ActualWidth) < 0.1, "horizontal scale follows track");
            Set("IsVertical", true);
            Pump();
            Check(control.Orientation == Orientation.Vertical && Math.Abs(content.ActualWidth - 70) < 0.1 && Math.Abs(content.ActualHeight - 320) < 0.1 && control.ActualWidth > 0 && Math.Abs(scale.ActualHeight - control.ActualHeight) < 0.1, "vertical orientation swaps dimensions and aligns scale");
            control.SetCurrentValue(RangeBase.ValueProperty, 75d);
            Check(variables.TryGet<double>("level", out var value) && value == 75, "resized slider still writes bound value");
            var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "copy retains settings");
            var legacyData = JsonNode.Parse(saved.GetRawText())!.AsObject();
            legacyData.Remove("SliderLength"); legacyData.Remove("SliderThickness"); legacyData.Remove("SliderKeepAspectRatio");
            using var legacy = JsonDocument.Parse(legacyData.ToJsonString());
            ((ITreeItemDocumentData)model).LoadDocumentData(legacy.RootElement);
            Check((double)Get("SliderWidth") == 48 && (double)Get("SliderHeight") == 240 && (bool)Get("KeepAspectRatio"), "legacy vertical defaults");
            ((ITreeItemDocumentData)model).LoadDocumentData(saved);
            Check(!(bool)Get("KeepAspectRatio") && (double)Get("SliderWidth") == 70, "explicit unlocked settings restore");
            var invalidData = JsonNode.Parse(saved.GetRawText())!.AsObject();
            invalidData["SliderLength"] = 0;
            using var invalid = JsonDocument.Parse(invalidData.ToJsonString());
            var rejected = false;
            try { ((ITreeItemDocumentData)model).LoadDocumentData(invalid.RootElement); }
            catch (System.IO.InvalidDataException) { rejected = true; }
            Check(rejected && ((ITreeItemDocumentData)model).SaveDocumentData().GetRawText() == saved.GetRawText(), "invalid saved size rejected atomically");
            width.Text = "0"; width.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(Validation.GetHasError(width) && (double)Get("SliderWidth") == 70, "invalid editor input rejected");
            state.IsEditMode = false;
            Pump();
            Check(!grip.IsVisible, "grip hidden outside edit mode");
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
            Set("KeepAspectRatio", true);
            Pump();
            var nested = Descendants(gridView).OfType<SliderView>().Single();
            layout = (SliderLayout)nested.FindName("ControlLayout");
            content = (Grid)nested.FindName("SliderContent");
            Check(layout.FitCell && Math.Abs(content.ActualWidth / content.ActualHeight - 70d / 320) < 0.01 && content.ActualWidth <= layout.ActualWidth + 0.1 && content.ActualHeight <= layout.ActualHeight + 0.1, "locked slider fits grid cell");
            Set("IsVertical", false);
            Pump();
            Check(Math.Abs(content.ActualWidth / content.ActualHeight - 320d / 70) < 0.01 && content.ActualWidth <= layout.ActualWidth + 0.1 && content.ActualHeight <= layout.ActualHeight + 0.1, "horizontal slider preserves ratio in grid");
            Set("IsVertical", true);
            Set("KeepAspectRatio", false);
            Pump();
            Check(Math.Abs(content.ActualWidth - layout.ActualWidth) < 0.1 && Math.Abs(content.ActualHeight - layout.ActualHeight) < 0.1, "unlocked slider fills cell");
            var previous = content.ActualWidth;
            grid.GetType().GetProperty("Width")!.SetValue(grid, 200d);
            Pump();
            Check(content.ActualWidth < previous - 100, "slider follows live cell resizing");
            grid.GetType().GetProperty("Width")!.SetValue(grid, 60d);
            Pump();
            Check(content.ActualWidth <= 60 && ((System.Windows.Controls.Slider)nested.FindName("InputSlider")).ActualWidth > 0, "narrow cell retains a usable track");
            state.IsEditMode = true;
            Pump();
            Check(!((Thumb)nested.FindName("ResizeGrip")).IsVisible, "grid hides standalone grip");
            grid.Children.Remove(model);
            host.Children.Remove(gridView);
            host.Children.Add(view);
            Pump();
            Check(!((SliderLayout)view.FindName("ControlLayout")).FitCell && grip.IsVisible && Math.Abs(((Grid)view.FindName("SliderContent")).ActualWidth - 70) < 0.1, "moving outside grid restores standalone size");
            var detailsWindow = new Window { Width = 350, Height = 250, Content = details, ShowInTaskbar = false };
            detailsWindow.Show();
            try
            {
                Pump();
                var scroll = Descendants(details).OfType<ScrollViewer>().First();
                Check(scroll.ScrollableHeight > 0, "details remain scrollable in a small panel");
                scroll.ScrollToBottom();
                Pump();
                Check(scroll.VerticalOffset > 0 && lockEditor.IsVisible, "size settings are accessible when scrolled");
            }
            finally { detailsWindow.Close(); }
        }
        finally { ((IDocumentItemDetached)model).OnDocumentItemDetached(); window.Close(); }
    }
}
