using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Containers.UI;
using FlexibleHMI.Interfaces;
using Inputs.UI;
using Inputs.UI.Slider;
using Microsoft.Extensions.DependencyInjection;
using PropertyManager;

internal static class CheckBoxSizingChecks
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
        variables.Set("switch", false);
        var services = new ServiceCollection();
        services.AddSingleton<PropertyManager.Interfaces.IVariableHandler>(variables);
        var resources = new ResourceDictionary { ["DefaultDetailsTemplate"] = new DataTemplate() };
        services.AddSingleton(resources);
        var inputs = new AddInRegistrator();
        var containers = new Containers.UI.AddinRegistrator();
        inputs.RegisterAddIn(services); containers.RegisterAddIn(services);
        using var provider = services.BuildServiceProvider();
        inputs.InitializeAddIn(provider, new DataTemplateManager(resources));
        containers.InitializeAddIn(provider, new DataTemplateManager(resources));
        var model = provider.GetRequiredKeyedService<TreeItemNode>("input-checkbox");
        var type = model.GetType();
        void Set(string name, object value) => type.GetProperty(name)!.SetValue(model, value);
        object Get(string name) => type.GetProperty(name)!.GetValue(model)!;
        Set("PropertyName", "switch");
        ((IDocumentItemDetached)model).OnDocumentItemReattached();
        var view = new CheckBoxView { DataContext = model };
        var details = new InputDetails { DataContext = model };
        var host = new StackPanel(); host.Children.Add(view);
        var state = new EditState();
        var window = new Window { Width = 900, Height = 750, Content = host, DataContext = state, ShowInTaskbar = false };
        var detailsWindow = new Window { Width = 350, Height = 350, Content = details, ShowInTaskbar = false };
        window.Show(); detailsWindow.Show();
        try
        {
            Pump();
            var input = (CheckBox)view.FindName("InputCheckBox");
            var grip = (Thumb)view.FindName("ResizeGrip");
            var width = Descendants(details).OfType<TextBox>().Single(box => box.Name == "CheckBoxWidthEditor");
            var height = Descendants(details).OfType<TextBox>().Single(box => box.Name == "CheckBoxHeightEditor");
            var lockEditor = Descendants(details).OfType<CheckBox>().Single(box => box.Name == "KeepAspectRatioEditor");
            Check(input.ActualWidth == 120 && input.ActualHeight == 24 && grip.IsVisible && lockEditor.IsChecked == true, "default checkbox size and aspect lock");
            var fontSize = input.FontSize;
            var dirty = 0;
            ((IDocumentDataChangeNotifier)model).DocumentDataChanged += (_, _) => dirty++;
            grip.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            grip.RaiseEvent(new DragDeltaEventArgs(60, 0) { RoutedEvent = Thumb.DragDeltaEvent });
            grip.RaiseEvent(new DragCompletedEventArgs(60, 0, false) { RoutedEvent = Thumb.DragCompletedEvent });
            Pump();
            Check(Math.Abs(input.ActualWidth - 180) < 0.1 && Math.Abs(input.ActualHeight - 36) < 0.1 && dirty > 0, "locked resize and dirty notification");
            width.Text = "240"; width.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(Math.Abs((double)Get("CheckBoxHeight") - 48) < 0.001, "width editor preserves ratio");
            height.Text = "36"; height.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(Math.Abs((double)Get("CheckBoxWidth") - 180) < 0.001, "height editor preserves ratio");
            lockEditor.IsChecked = false;
            grip.RaiseEvent(new DragStartedEventArgs(0, 0) { RoutedEvent = Thumb.DragStartedEvent });
            grip.RaiseEvent(new DragDeltaEventArgs(80, 20) { RoutedEvent = Thumb.DragDeltaEvent });
            grip.RaiseEvent(new DragCompletedEventArgs(80, 20, false) { RoutedEvent = Thumb.DragCompletedEvent });
            Pump();
            Check(Math.Abs(input.ActualWidth - 260) < 0.1 && Math.Abs(input.ActualHeight - 56) < 0.1 && input.FontSize == fontSize && input.LayoutTransform.Value.IsIdentity, "unlocked resize keeps text unscaled");
            var beforeToggle = dirty;
            ((IToggleProvider)new CheckBoxAutomationPeer(input)).Toggle(); Pump();
            Check(variables.TryGet<bool>("switch", out var value) && value && dirty == beforeToggle, "resized checkbox writes property without dirtying settings");
            variables.Set("switch", false); Pump();
            Check(input.IsChecked == false, "resized checkbox follows external changes");
            var saved = ((ITreeItemDocumentData)model).SaveDocumentData();
            Check(((ITreeItemDocumentData)model.Copy()).SaveDocumentData().GetRawText() == saved.GetRawText(), "copy retains size settings");
            var old = JsonNode.Parse(saved.GetRawText())!.AsObject();
            old.Remove("CheckBoxWidth"); old.Remove("CheckBoxHeight"); old.Remove("CheckBoxKeepAspectRatio");
            using var legacy = JsonDocument.Parse(old.ToJsonString());
            ((ITreeItemDocumentData)model).LoadDocumentData(legacy.RootElement);
            Check((double)Get("CheckBoxWidth") == 120 && (double)Get("CheckBoxHeight") == 24 && (bool)Get("KeepAspectRatio"), "legacy size and aspect defaults");
            ((ITreeItemDocumentData)model).LoadDocumentData(saved);
            Check(!(bool)Get("KeepAspectRatio") && (double)Get("CheckBoxWidth") == 260 && (double)Get("CheckBoxHeight") == 56, "saved unlocked settings restore");
            var bad = JsonNode.Parse(saved.GetRawText())!.AsObject(); bad["CheckBoxWidth"] = 0;
            using var invalid = JsonDocument.Parse(bad.ToJsonString());
            var rejected = false;
            try { ((ITreeItemDocumentData)model).LoadDocumentData(invalid.RootElement); }
            catch (System.IO.InvalidDataException) { rejected = true; }
            Check(rejected && ((ITreeItemDocumentData)model).SaveDocumentData().GetRawText() == saved.GetRawText(), "invalid saved size rejected atomically");
            width.Text = "0"; width.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            Check(Validation.GetHasError(width) && (double)Get("CheckBoxWidth") == 260, "invalid editor input rejected");
            state.IsEditMode = false; Pump();
            Check(!grip.IsVisible, "grip hidden outside edit mode");
            host.Children.Remove(view);
            var grid = provider.GetRequiredKeyedService<TreeItemNode>("grid-container");
            grid.GetType().GetProperty("Width")!.SetValue(grid, 400d);
            grid.GetType().GetProperty("Height")!.SetValue(grid, 300d);
            grid.GetType().GetProperty("RowCount")!.SetValue(grid, 1);
            grid.GetType().GetProperty("ColumnCount")!.SetValue(grid, 1);
            grid.GetType().GetProperty("ShowGrabber")!.SetValue(grid, false);
            grid.Children.Add(model);
            var gridView = new GridContainerView { DataContext = grid }; host.Children.Add(gridView);
            Set("KeepAspectRatio", true); Pump();
            var nested = Descendants(gridView).OfType<CheckBoxView>().Single();
            var layout = (SliderLayout)nested.FindName("ControlLayout");
            input = (CheckBox)nested.FindName("InputCheckBox");
            Check(layout.FitCell && Math.Abs(input.ActualWidth / input.ActualHeight - 260d / 56) < 0.01 && input.ActualWidth <= layout.ActualWidth + 0.1 && input.ActualHeight <= layout.ActualHeight + 0.1, "locked checkbox fits cell");
            grid.GetType().GetProperty("Width")!.SetValue(grid, 100d); Pump();
            Check(input.ActualWidth <= 100.1 && input.ActualWidth > 0 && Math.Abs(input.ActualWidth / input.ActualHeight - 260d / 56) < 0.01, "locked checkbox fits narrow cell");
            Set("KeepAspectRatio", false); Pump();
            Check(Math.Abs(input.ActualWidth - layout.ActualWidth) < 0.1 && Math.Abs(input.ActualHeight - layout.ActualHeight) < 0.1, "unlocked checkbox fills cell");
            var previous = input.ActualWidth;
            grid.GetType().GetProperty("Width")!.SetValue(grid, 600d); Pump();
            Check(input.ActualWidth > previous + 100 && input.FontSize == fontSize, "checkbox follows live grid resizing without scaling text");
            state.IsEditMode = true; Pump();
            Check(!((Thumb)nested.FindName("ResizeGrip")).IsVisible, "grid hides standalone grip");
            grid.Children.Remove(model); host.Children.Remove(gridView); host.Children.Add(view); Pump();
            Check(!((SliderLayout)view.FindName("ControlLayout")).FitCell && grip.IsVisible && Math.Abs(((CheckBox)view.FindName("InputCheckBox")).ActualWidth - 260) < 0.1, "moving outside grid restores standalone size");
            foreach (var kind in new[] { "input-combobox", "input-radiobuttonset", "input-onoff" })
            {
                details.DataContext = provider.GetRequiredKeyedService<TreeItemNode>(kind); Pump();
                Check(!Descendants(details).OfType<TextBox>().Any(box => box.Name == "CheckBoxWidthEditor" && box.IsVisible), $"{kind} hides checkbox settings");
            }
        }
        finally { ((IDocumentItemDetached)model).OnDocumentItemDetached(); detailsWindow.Close(); window.Close(); }
    }
}
